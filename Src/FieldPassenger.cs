using System;
using System.Collections.Generic;
using UnityEngine;
using NuclearOption.Networking;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using K=AH16N.Airborne.FieldKey;
namespace AH16N.Airborne {
    internal static partial class AirNetwork {
        internal static void PassengerSend(Packet p,bool reliable){
            if(CanSend)p.Post(network.Client.Player,Kind.Passenger,reliable);
        }
    }
    internal static partial class FieldControl {
        internal static bool ClaimingFoot(Person p)=>pending==p;
        internal static Lease BoardingLease(Player who,AirNetwork.Peer peer,uint token){
            var d=Find(who);
            return d!=null&&d.token==token&&d.peer==peer&&EligiblePlayer(who)&&d.soldier.directControlled&&
                !d.command.Has(FieldBits.Fire|FieldBits.Drag)&&!FieldMedical.Busy(d.soldier)?d:null;
        }
        internal static void Handoff(Lease d)=>End(d,false,true);
        internal static void WatchPassenger(){if(Active)EndLocal();}
    }
    // A passenger follows the existing person's physical seat. Never keep a
    // walking motor on a retiring cargo body or send pose data from the client.
    internal static partial class FieldPassenger {
        sealed class Ride {
            internal Person person;
            internal Player who;
            internal AirNetwork.Peer peer;
            internal Unit transport;
            internal uint token;
            internal float pulse,echo,toggle,hatch;
            internal byte door;
            internal Bench bench;
            internal int serial;
            internal float exitSince=-1,exitSeen=-1;
            internal bool exitNow,jumped;
        }
        enum Action:byte {Board=1,Exit,Leave,Gun,Pulse,Accept,Denied,Off,Return,Bench}
        static readonly List<Ride> riders=new List<Ride>(4);
        static readonly AirNetwork.Packet output=new AirNetwork.Packet();
        static float scan,replyBy,beat,nextKey,lastServer,returnUntil;
        static Person ask,restore;
        static uint pass,request;
        static Unit askUnit;
        static HatchDock localHatch;
        static bool mirrorHatch,opening;
        static float lip,remoteExit,remoteHover;
        static Ride OwnerOf(Person p){
            for(int i=0;i<riders.Count;i++)if(riders[i].person==p)return riders[i];
            return null;
        }
        // A parked group unload gives its passenger the first departure.
        // Never restart the timer while a door or a lane is still being cleared.
        internal static bool WaitForExit(Person p){
            var r=OwnerOf(p);
            if(r==null||AtGun(p))return false;
            float now=Time.time;
            if(now-r.exitSeen>.65f){r.exitSince=now;r.exitNow=false;r.echo=0;}
            r.exitSeen=now;
            return Notice(r);
        }
        static bool Notice(Ride r)=>r!=null&&r.exitSeen>=0&&!r.exitNow&&Time.time-r.exitSeen<.65f&&Time.time-r.exitSince<2.25f;
        static bool ExitFirst=>Active&&Seated&&(AirNetwork.Client?remoteExit>Time.time:Notice(OwnerOf(Local)));
        internal static Person Local{get;private set;}
        internal static Unit Carrier{get;private set;}
        internal static Unit Offer{get;private set;}
        internal static bool Active=>Local!=null;
        internal static bool Seated=>Active&&(Local.state==State.Road||Local.state==State.Seated);
        static Ride Of(Player who){
            for(int i=0;i<riders.Count;i++)if(riders[i].who==who)return riders[i];
            return null;
        }
        internal static bool Owns(Player who)=>Of(who)!=null;
        internal static Person Viewer(Player who)=>Of(who)?.person;
        internal static bool Viewing(Person p){
            if(p==null)return false;
            for(int i=0;i<riders.Count;i++)if(riders[i].person==p)return true;
            return p==Local;
        }
        internal static bool AtGun(Person p){
            for(int i=0;i<riders.Count;i++)if(riders[i].person==p)return FieldGunner.Owns(riders[i].who);
            return false;
        }
        internal static bool CanGun(Player who,Aircraft a){
            var r=Of(who);var p=r?.person;
            return a&&who&&p!=null&&r.transport==a&&p.on&&p.on.plane==a&&p.state==State.Seated&&
                (FieldGunner.Owns(who)||!(!p.on.walkOut&&(p.on.queued>0||p.on.inTransit>0)))&&p.team.faction==who.HQ&&a.NetworkHQ==who.HQ&&!a.disabled&&!FieldMedical.Wounded(p);
        }
        // Door offsets are in the carrier frame, including the extra length
        // of a fully lowered ramp. A nearby nose is not an entry point.
        internal static bool Near(Person p,Unit u,float reach){
            if(p==null||!u||!u.rb||!u.definition||u.disabled||p.team==null||p.team.faction!=u.NetworkHQ)return false;
            var space=u.transform;
            V v=space.InverseTransformPoint(p.point);
            float bound=reach+(u is Aircraft?22:15);
            if(v.sqrMagnitude>bound*bound)return false;
            if(u is Aircraft a){
                var c=Cabin.Find(a);
                if(c!=null){
                    v.z-=c.sill-c.run*.9f;v.y-=c.deck-1;
                }else if(c==null&&LittleOwl.IsBird(a)&&AirCargo.PassengerAircraft(a)){
                    v.x=Abs(v.x)-1.25f;v.y+=1.2f;
                }else return false;
            }else if(u is GroundVehicle g){
                var m=MotorLayout.Match(g.definition.jsonKey);if(m==null)return false;
                if(m.entry==MotorLayout.Entry.Tray||m.entry==MotorLayout.Entry.Rail){
                    v.x=Abs(v.x)-1.5f;v.z+=1.8f;
                }else v-=m.sill;
            }else return false;
            return Abs(v.y)<3.65f&&v.x*v.x+v.z*v.z<=reach*reach;
        }
        static Unit FindOffer(Person p){
            float best=float.PositiveInfinity;
            Unit result=null;
            var side=p.team.faction;if(!side)return null;
            var ids=side.factionUnits;
            for(int i=0;i<ids.Count;i++){
                if(!UnitRegistry.TryGetUnit(ids[i],out var u)||!(u is Aircraft||u is GroundVehicle)||!Near(p,u,4.5f))continue;
                if(u is Aircraft a){
                    if(!PassengerSeats.AirOffer(p,a))continue;
                }else if(u is GroundVehicle g){
                    if(!Truck.Still(g)||Truck.OpenSeats(g)<=0)continue;
                }
                var delta=u.transform.position-p.point;
                float score=delta.sqrMagnitude*(1.08f-V.Dot(delta.normalized,p.facing*V.forward));
                if(score>=best)continue;
                best=score;result=u;
            }
            return result;
        }
        static bool Join(FieldControl.Lease d,Unit u){
            if(d==null||!u||Owns(d.who)||!PassengerSeats.Book(d.soldier,u))return false;
            var r=new Ride{who=d.who,peer=d.peer,person=d.soldier,token=d.token,transport=u,pulse=Time.unscaledTime};
            if(u is Aircraft plane&&LittleOwl.IsBird(plane)&&d.soldier.launcher==TubeRole.Stinger)r.bench=new Bench();
            if(d.peer==null)RememberView();
            FieldControl.Handoff(d);
            riders.Add(r);
            if(d.peer!=null)Tell(r,Action.Accept);
            else if(!Start(r.person,u,r.token)){Finish(r,false);return false;}
            return true;
        }
        static bool Start(Person p,Unit u,uint token){
            ask=null;Offer=null;request=0;
            ResetBench();remoteExit=remoteHover=0;Local=p;Carrier=u;pass=token;
            beat=0;lastServer=Time.unscaledTime;nextKey=lastServer+.28f;
            if(BeginView(p,u)){
                if(u is GroundVehicle g&&MotorLayout.Match(g.definition.jsonKey)?.Inside==true){
                    mirrorHatch=AirNetwork.Client;
                    localHatch=mirrorHatch?new HatchDock(g):p.van?.door;
                    opening=true;lip=.52f;
                }
                return true;
            }
            Stop(false);return false;
        }
        static void Stop(bool resume){
            var p=Local;
            if(viewer!=null&&(!resume||!WaitAtLanding(p)))EndView();
            if(localHatch!=null){
                if(mirrorHatch)localHatch.Release();else localHatch.PassengerGone();
                localHatch=null;mirrorHatch=false;
            }
            Local=null;Carrier=null;pass=0;Offer=null;ask=null;request=0;scan=0;
            if(resume&&p!=null){restore=p;returnUntil=Time.unscaledTime+3;}
        }
        static void Finish(Ride r,bool resume,bool notify=true){
            PassengerSeats.CancelSeat(r.person);
            FieldGunner.EndPassenger(r.who);
            riders.Remove(r);
            if(r.peer==null)Stop(resume);
            else if(notify&&r.peer.ready)Tell(r,resume?Action.Return:Action.Off);
        }
        static bool Live(Ride r,float now){
            var p=r.person;var who=r.who;var u=r.transport;
            if(InJump(p))r.jumped=true;
            if(!who||!who.HQ||who.PilotDismounted||who.AircraftSpawnPending||
                (!r.jumped&&(!u||u.disabled||u.NetworkHQ!=who.HQ))||
                p?.team==null||p.team.faction!=who.HQ||p.state==State.Gone||p.health<=0||!p.rig.Exists||FieldMedical.Wounded(p))return false;
            if(r.peer!=null&&(!r.peer.ready||r.peer.side!=who.HQ||now-r.pulse>3))return false;
            if(who.Aircraft&&(!who.Aircraft.rb||who.Aircraft.disabled||!who.Aircraft.IsLanded()||who.Aircraft.rb.linearVelocity.sqrMagnitude>1.44f))return false;
            if(p.on&&p.on.plane!=u||p.van!=null&&p.van.mount!=u||p.ride&&p.ride.plane!=u)return false;
            return true;
        }
        static bool OnFoot(Person p)=>p.state==State.Field&&p.ReadyToDrive&&p.body&&!p.body.disabled;
        static void StepServer(float now){
            for(int i=riders.Count-1;i>=0;i--){
                var r=riders[i];var p=r.person;
                if(!Live(r,now)){Finish(r,false);continue;}
                if(OnFoot(p)&&!PassengerSeats.AwaitSeat(p,r.transport)){Finish(r,true);continue;}
                if(r.peer!=null){
                    byte next=(byte)RoundToInt(255*(p.van?.door?.opened??0));
                    if(now>=r.echo||r.door!=next&&now>=r.hatch){
                        r.door=next;r.hatch=now+.078f;r.echo=now+(r.bench?.Up==true?.1f:.52f);Tell(r,Action.Pulse);
                    }
                }
            }
        }
        static bool Do(Ride r,Action key){
            if(key==Action.Leave){Finish(r,false);return true;}
            if(key==Action.Pulse)return true;
            if(r.jumped||InJump(r.person))return false;
            float now=Time.unscaledTime;
            if(now<r.toggle||!Live(r,now))return false;
            r.toggle=now+.26f;
            if(key==Action.Gun&&r.transport is Aircraft a&&CanGun(r.who,a))
                return FieldGunner.FromPassenger(r.who,r.peer,a);
            if(key!=Action.Exit||FieldGunner.Owns(r.who))return false;
            if(Notice(r)){r.exitNow=true;r.echo=0;return true;}
            if(r.transport is Aircraft craft&&!craft.IsLanded())return PassengerRope.Request(r.person);
            return PassengerSeats.Unload(r.person);
        }
        internal static void Tick(float now,float dt){
            float wall=Time.unscaledTime;
            if(riders.Count!=0)StepServer(wall);
            if(restore!=null){
                if(FieldControl.Active||wall>=returnUntil||restore.state==State.Gone)restore=null;
                else if(OnFoot(restore)&&!restore.remoteOccupied&&!FieldControl.Waiting){
                    var p=restore;restore=null;FieldControl.Choose(p);
                }
            }
            if(ask!=null&&(wall>replyBy||FieldControl.local!=ask&&FieldControl.Active)){
                ask=null;request=0;Message("NO REPLY");
            }
            if(Active){
                if((!underChute&&!InJump(Local)&&(!Carrier||Carrier.disabled))||Local.state==State.Gone||!FieldView.Active||
                   AirNetwork.Client&&(!AirNetwork.CanSend||wall-lastServer>3)){
                    if(AirNetwork.Client){Send(Action.Leave,pass);Stop(false);}
                    else {var r=Of(FieldControl.Local);if(r!=null)Finish(r,false);else Stop(false);}
                    return;
                }
                if(AirNetwork.Client&&wall>=beat){beat=wall+.41f;Send(Action.Pulse,pass);}
                if(!FieldGunner.Active)ReadLook(dt);
                BenchKeys(wall);
                if(wall>=nextKey&&!FieldView.Blocked&&!FieldGunner.LeftWindowThisFrame){
                    Action key=FieldKeys.Down(K.Exit)?Action.Leave:FieldKeys.Down(K.Gunner)?Action.Gun:
                        !FieldGunner.Active&&FieldKeys.Down(K.Board)?Action.Exit:0;
                    if(key!=0&&(key==Action.Leave||!underChute&&!InJump(Local))){
                        nextKey=wall+.32f;
                        if(AirNetwork.Client){Send(key,pass);if(key==Action.Leave)Stop(false);}
                        else {
                            var r=Of(FieldControl.Local);
                            if(r!=null&&!Do(r,key))Message(key==Action.Gun?"NO OPEN GUN":r.transport is Aircraft craft&&!craft.IsLanded()?PassengerRope.Reason(r.person)??"WAIT FOR HOVER":PassengerSeats.Failure??"WAIT FOR A SAFE STOP");
                        }
                    }
                }
                return;
            }
            var foot=FieldControl.local;
            if(foot==null||FieldControl.Waiting||FieldView.Blocked||QuickWheel.Busy){Offer=null;scan=0;return;}
            if(wall>=scan){
                scan=wall+.17f;
                Offer=foot.ReadyToDrive?FindOffer(foot):null;
            }
            if(!Offer||ask!=null||!FieldKeys.Down(K.Board))return;
            if(AirNetwork.Client){
                ask=foot;askUnit=Offer;request=FieldControl.OrderToken;replyBy=wall+2;
                Send(Action.Board,request,Offer);
            }else if(!Join(FieldControl.BoardingLease(FieldControl.Local,null,FieldControl.OrderToken),Offer))
                Message(PassengerSeats.Failure??"CANNOT BOARD");
        }
        internal static void Late(){
            if(mirrorHatch&&localHatch!=null)
                localHatch.Tick(opening,lip,Time.deltaTime);
            if(Active&&!FieldGunner.Active)ShowView(Time.unscaledDeltaTime);
            else if(landingUntil>0)AwaitFootView();
            DrawPrompt();
        }
        internal static void Disconnect(AirNetwork.Peer g){
            for(int i=riders.Count-1;i>=0;i--)if(riders[i].peer==g)Finish(riders[i],false,false);
        }
        internal static void Reset(){
            Stop(false);riders.Clear();restore=null;askUnit=null;
            PassengerSeats.Reset();ClearPrompt();
        }
    }
}
