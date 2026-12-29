using System;
using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal sealed partial class Person {
        // No inventory objects for the idle population. Stock stays on the
        // person through a split, a vehicle change and a controller change.
        internal FieldSignals.Kit signals;
        internal bool CanSignal=>!directControlled&&GestureFree&&focus==null&&crew==null&&
            !advancing&&pace<.42f&&prone<.12f&&knee<.52f&&!Shifting(Time.time);
    }

    internal static partial class FieldSignals {
        internal const byte Laser=1,Smoke=2,Infrared=3,Chem=4,Medic=6,Guide=7,Lower=8;
        internal enum Response:byte { Idle,Scan,Range,Paint,Masked,Lost,Empty,Unsafe,Thrown }
        const int MaxActive=48;
        internal sealed class Kit {
            internal readonly Person owner;
            internal byte tool,lastTool,colour,code=1,smoke=2,strobe=1,sticks=4;
            internal Transform hand,tinted;
            internal byte shownProp;
            internal int tint,handColour;
            internal Marker pending;
            internal Response state;
            internal bool held,auto;
            internal float deadline,recheck,release,nextThrow,rest,started;
            internal float blend,yaw,pitch;
            internal V direction;
            internal int distance,receivers;
            internal Unit spot;
            // Allocated only while a human operates a designator.
            internal Tracks tracks;
            internal Unit Mark(int index)=>index==0?spot:tracks==null?null:tracks.points[index].unit;
            internal int Marks=>!spot?0:Mark(2)?3:Mark(1)?2:1;
            internal FactionHQ side;
            internal Contact seen;
            internal string status;
            internal uint targetId;
            internal int serial;
            internal Kit(Person p){owner=p;}
            internal int Count(byte key)=>key==Smoke?smoke:key==Infrared?strobe:key==Chem?sticks:0;
            internal void Consume(byte key){
                if(key==Smoke)smoke--;else if(key==Infrared)strobe--;else if(key==Chem)sticks--;
            }
            internal int Colour=>colour!=0?colour:Rider.IsPala(owner.body)?2:1;
        }
        static readonly List<Kit> active=new List<Kit>(12);
        static readonly string[] dyes={"","ORANGE","VIOLET","GREEN","WHITE"};
        static int revision;
        static Kit Equip(Person p)=>p.signals??(p.signals=new Kit(p));
        static bool FieldReady(Person p)=>p!=null&&p.team!=null&&p.team.faction&&p.state==State.Field&&
            p.health>0&&p.body&&!p.body.disabled&&!p.on&&!p.ride&&p.van==null&&!p.vaulting&&
            p.collect==null&&!p.stationKeeping&&!FieldMedical.Busy(p)&&!FieldMedical.Wounded(p)&&p.rig.Exists;
        internal static bool Busy(Person p)=>p?.signals!=null&&p.signals.tool!=0;
        internal static bool InHand(Person p,byte tool){
            var k=p?.signals;
            if(k==null||tool<Smoke||tool>Chem||k.tool!=tool)return true;
            float t=Time.time-k.release;
            return t<0||t>.38f&&k.Count(tool)>0;
        }
        internal static void SetColour(Person p,byte index){
            if(p==null||index>4||!AirNetwork.Authority||!p.directControlled)return;
            var k=Equip(p);
            if(k.colour==index)return;
            k.colour=index;
            if(k.tool==Smoke)Change(k);
        }
        internal static string Status(Person p){
            var k=p?.signals;
            if(k==null||k.tool==0)return string.Empty;
            if(k.status!=null)return k.status;
            if(k.tool>=Smoke&&k.tool<=Chem){
                string label=k.tool==Smoke?dyes[k.Colour]+" SMOKE":k.tool==Infrared?"IR STROBE":"CHEM LIGHT";
                return k.status=label+"  "+k.Count(k.tool)+(k.state==Response.Unsafe?"   NO CLEAR THROW":k.state==Response.Empty?"   EMPTY":"");
            }
            if(k.tool!=Laser)return string.Empty;
            if(k.state==Response.Paint){
                if(!k.spot)return k.status="LASER   TRACK PENDING";
                string type=k.spot.definition?k.spot.definition.code:"TRACK";
                if(k.spot.NetId!=k.targetId)return k.status="LASER ON   "+type;
                return k.status="LASER ON   "+type+"   "+k.distance+" m   "+k.receivers+" AIR";
            }
            return k.status=k.state==Response.Lost?"LASER LOST":k.state==Response.Masked?"LINE OF SIGHT LOST":
                k.state==Response.Range?"RANGE   "+k.distance+" m   NO TRACK":k.state==Response.Scan?"NO RETURN":"LASER OFF";
        }
        static void Change(Kit k){
            k.serial=++revision;
            k.status=null;
        }
        static void Handle(Person p,byte tool){
            if(tool>=Guide)return;
            p.Foley(tool==Laser?Noise.Handle:tool==Medic?Noise.Stitch:Noise.Tug,.18f,12);
        }
        static void Prime(Person p,byte tool){
            p.Foley(tool==Smoke?Noise.Pin:tool==Chem?Noise.Buckle1:Noise.Lock,tool==Smoke?.31f:.225f,13);
        }
        static bool Begin(Kit k,byte tool,bool auto,float now){
            if(k.tool==tool&&k.auto==auto)return true;
            if(k.tool!=0)Finish(k);
            if(active.Count>=MaxActive)return false;
            if(auto&&tool==Laser)k.code=1;
            k.tool=tool;k.auto=auto;k.held=false;k.state=Response.Idle;k.recheck=0;
            k.started=now;k.release=-10;k.side=k.owner.team.faction;
            k.yaw=k.pitch=k.distance=k.receivers=0;
            active.Add(k);
            Handle(k.owner,tool);
            Change(k);
            return true;
        }
        static void Finish(Kit k){
            if(k==null||k.tool==0)return;
            if(k.pending!=null)ReleaseThrow(k,false);
            SetSpot(k,null);
            k.lastTool=k.tool;k.tool=0;k.held=k.auto=false;k.seen=null;k.side=null;k.targetId=0;
            k.status=null;
            HideHand(k);
            active.Remove(k);
            revision++;
        }

        // The caller validates ownership. A packet supplies intent and aim
        // only. Origin, trajectory, hit, stock and timing all belong here.
        internal static bool Act(Person p,byte tool,V dir,bool held,out string note){
            note=null;
            if(!AirNetwork.Authority||p==null)return false;
            if(tool==0){
                if(p.signals!=null&&!p.signals.auto)Finish(p.signals);
                return true;
            }
            float sq=dir.sqrMagnitude;
            if(tool==5||tool>Medic||!(sq>.6f&&sq<1.51f)||!p.directControlled||!FieldReady(p)){
                if(p.signals!=null&&!p.signals.auto)Finish(p.signals);
                return false;
            }
            float now=Time.time;
            var k=Equip(p);
            if(!Begin(k,tool,false,now))return false;
            k.deadline=now+.55f;
            bool press=held&&!k.held;
            k.held=held;
            k.direction=dir.normalized;
            if(tool==Laser){
                if(held&&FieldStand.Distance(p)>=0&&!FieldStand.IsRemote(p))k.held=held=false;
                if(held){
                    if(press)p.Foley(Noise.Lock,.146f,6);
                    if(press||now>=k.recheck)Trace(k,now);
                }else if(k.state!=Response.Idle){
                    ClearSight(k,Response.Idle);
                    note="Laser off";
                }
            }else if(press&&tool<=Chem){
                if(now<k.nextThrow)return false;
                if(k.Count(tool)==0){note="No markers left";k.state=Response.Empty;Change(k);return false;}
                k.nextThrow=now+.65f;
                if(!Cast(k,tool,now,null,default,0,0)){
                    k.state=Response.Unsafe;Change(k);
                    note="No clear throw";return false;
                }
                note=tool==Smoke?"Smoke out":tool==Infrared?"IR strobe on":"Chem light out";
            }
            return true;
        }
        static void UpdateCrew(Kit k,float now){
            var p=k.owner;
            if(!FieldReady(p)||p.team.faction!=k.side||now>k.deadline||p.directControlled==k.auto){
                Finish(k);return;
            }
            // A sighting on the last wind-up frame still cancels the AI
            // throw and refunds stock. Manual throws use player intent.
            if(k.auto&&(!p.CanSignal||Danger(p.team,now))){Finish(k);return;}
            if(k.pending!=null&&now>=k.release)ReleaseThrow(k,true);
            if(k.auto&&k.tool==Laser&&now>=k.recheck)HoldLaser(k,now);
        }
        internal static void Tick(Flight f,float now,float dt){
            if(!f)return;
            if(dt<=0){
                if(hissing!=0)for(int i=0;i<markers.Count;i++)markers[i].view?.Silence();
                return;
            }
            if(AirNetwork.Authority){
                for(int i=active.Count-1;i>=0;i--)UpdateCrew(active[i],now);
                if(f.activeGround){
                    if(now>=checkAir)CollectAircraft(now);
                    if(receivers.Count>0)Recon(f,now,dt);
                    if(f.liftOrders.Count>0&&now>=checkPickup)Approaches(f,now);
                }
            }else if(AirNetwork.Client)Resolve(now);
            if(markers.Count>0)Render(f,now,dt);
            if(waiting.Count>0)AdmitMarkers(now);
        }
        internal static void Reset(){
            while(active.Count!=0)Finish(active[active.Count-1]);
            receivers.Clear();
            revision=cursor=0;
            checkAir=credit=checkPickup=nextRadio=0;
            ReleaseBeams();
            ForgetNetwork();
            ClearMarkers();
            ReleaseArt();
        }
    }
}
