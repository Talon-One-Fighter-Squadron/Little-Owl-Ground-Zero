using System;
using System.Collections.Generic;
using UnityEngine;
using NuclearOption.Networking;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal static partial class AirNetwork {
        internal static void SendField(Packet p,bool reliable){
            if(CanSend)p.Post(network.Client.Player,Kind.Control,reliable);
        }
        internal sealed partial class Peer {internal float nextClaim;}
    }
    internal sealed partial class Person {
        internal bool directControlled,remoteOccupied;
        internal V DirectEye=>FieldMotor.Eye(point,facing*V.right,FieldMotor.Height(knee,prone),lean);
    }
    internal enum HandItem:byte { Weapon, Laser, Smoke, IR, Chem, HandsFree, Aid, Tube, Cover }
    [Flags] internal enum FieldBits:ushort {
        Fire=1,Aim=2,Sprint=4,Kneel=8,Prone=16,Left=32,Right=64,Reload=128,Use=256,Drag=512,Deploy=1024,Walk=2048
    }
    // No client positions, ammunition, target IDs, hit results, flight control or raw input events.
    internal struct FootIntent {
        internal V axis;
        internal float yaw,pitch;
        internal FieldBits keys;
        internal HandItem item;
        internal byte color;
        internal bool Has(FieldBits mask)=>(keys&mask)!=0;
        internal Q Turn=>Q.Euler(pitch,yaw,0);
        internal void Encode(AirNetwork.Packet p){
            p.Delta(axis.x,127);p.Delta(axis.z,127);
            p.H(RoundToInt(Repeat(yaw,360)*65536f/360f));p.H(RoundToInt(pitch*256));
            p.H((int)keys);p.B((int)item);p.B(color);
        }
        internal bool Decode(ref AirNetwork.Input p){
            axis=V.ClampMagnitude(new V(p.Delta(127),0,p.Delta(127)),1);
            yaw=p.H()*(360f/65536);pitch=(short)p.H()/256f;
            keys=(FieldBits)p.H();item=(HandItem)p.B();color=(byte)p.B();
            return p.Done&&Abs(pitch)<=86&&item!=HandItem.HandsFree&&item<=HandItem.Cover&&color<=4&&(int)keys<4096;
        }
    }
    internal static partial class FieldControl {
        internal enum Code:byte { Take=1, Release, Input, Grant, End, Deny, Sample, Edge, Fell }
        internal enum Msg:byte { None,Unavailable,Occupied,Park,Lost,Empty,Cover,Floor,Locks,Cooling,Partner,Raise,Dragged,Working,Carry,Supply,Hit,Stabilize,NoKit,NoLauncher,ReleaseTrigger,Still,TooClose,TooFar,Front,Back,Obscured,SupportOnly,PanelUsed,NearPanel }
        static readonly string[] notices={"","Soldier unavailable","Another player has control","Park aircraft before taking control",
            "Control released","No ammunition","Weapon obstructed","Need clear, level ground","Acquire a visible contact","Barrel cooling",
            "Crew needed at position","Stand to shoulder launcher","Dragging","Providing aid","Deploy with your crew","Out of supplies","Hit","Hold to treat","Select a soldier marked + MED","No launcher equipped","Release Fire to resume","Stop to acquire","Too close","Out of range","Launch path obstructed","Check clearance behind","Sight obstructed","Automatic rifleman only","Cover already in use","Move closer to your cover"};
        internal static string Notice(Msg m)=>(int)m<notices.Length?notices[(int)m]:"";
        internal sealed class Lease {
            internal Player who;
            internal AirNetwork.Peer peer;
            internal Person soldier;
            internal uint token;
            internal ushort input,sample;
            byte epoch;
            FootIntent latest;
            // Keep each trigger transition paired with the tool and aim the
            // player used. Never replay an unbounded backlog after a stall.
            FootIntent[] queue;
            int head,count;
            bool requireRelease,stalled;
            internal bool triggerBlocked;
            internal void Receive(ushort seq,byte group,bool edge,in FootIntent received,float now){
                int advance=unchecked((ushort)(seq-input));
                if(advance==0||advance>32767)return;
                int jump=unchecked((byte)(group-epoch));
                if(jump!=(edge?1:0)){
                    // A reliable edge can still be dropped by the server's
                    // rate limit. Only skip forward within this lease and
                    // never let a reordered heartbeat preempt a live edge.
                    if(jump==0||jump>32||jump>advance||!edge&&!stalled)return;
                    Idle(true);
                }
                stalled=false;epoch=group;
                touched=now;input=seq;
                if(requireRelease&&!received.Has(FieldBits.Fire))requireRelease=false;
                triggerBlocked=requireRelease&&received.Has(FieldBits.Fire);
                latest=received;
                if(requireRelease)latest.keys&=~FieldBits.Fire;
                if(!edge)return;
                if(queue==null)queue=new FootIntent[8];
                if(count==queue.Length){Idle();return;}
                queue[(head+count++)&7]=latest;
            }
            internal void Consume(){
                if(peer==null)return;
                var current=latest;
                if(count>0){
                    current=queue[head];head=(head+1)&7;count--;
                }
                Apply(current,touched);
            }
            internal void Idle(bool timeout=false){
                stalled=timeout;
                if(timeout||command.Has(FieldBits.Fire)||latest.Has(FieldBits.Fire))requireRelease=true;
                count=head=0;motor.pressed=0;motor.tubeFire=0;
                command.keys=0;command.axis=V.zero;latest=command;
            }
            internal float touched;
            internal FootIntent command;
            internal readonly FieldMotor motor=new FieldMotor();
            internal void Apply(FootIntent intent,float now){
                // Preserve short presses until at least one simulation tick consumes them.
                motor.pressed|=intent.keys&~command.keys;
                command=intent;touched=now;
            }
        }
        static readonly List<Lease> drivers=new List<Lease>(4);
        static readonly AirNetwork.Packet wire=new AirNetwork.Packet();
        static uint serial;
        internal static Person local;
        internal static bool Active=>local!=null;
        internal static int DriverCount=>drivers.Count;
        internal static Person DriverAt(int i)=>drivers[i].soldier;
        internal static bool NeedsTick=>Active||Waiting||drivers.Count!=0;
        internal static bool Waiting=>pending!=null;
        static Person pending;
        static uint ticket;
        static float requested;
        internal static Player Local=>GameManager.GetLocalPlayer<Player>(out var player)?player:null;
        static Lease Find(Player player){
            for(int i=0;i<drivers.Count;i++)if(drivers[i].who==player)return drivers[i];
            return null;
        }
        internal static Person Viewer(Player p)=>Find(p)?.soldier;
        internal static bool Owns(Player p)=>Find(p)!=null;
        static bool EligiblePlayer(Player p){
            if(!p||!p.HQ||p.PilotDismounted||p.AircraftSpawnPending||OwlSeat.Owns(p)||FieldGunner.Owns(p)||FieldGunner.Piloting(p))return false;
            var a=p.Aircraft;
            return !a||a.Player==p&&a.rb&&!a.disabled&&!a.HasEjected()&&a.IsLanded()&&a.radarAlt<1.5f&&a.rb.linearVelocity.sqrMagnitude<1.44f;
        }
        internal static bool Eligible(Person p,FactionHQ side){
            return p!=null&&side&&p.team!=null&&p.team.faction==side&&p.health>0&&p.rig.Exists&&
                p.state==State.Field&&!p.on&&p.body&&!p.body.disabled&&!FieldMedical.Wounded(p);
        }
        internal static Msg Check(Person p,Player player){
            if(FieldPassenger.Owns(player)||FieldPassenger.Active&&player==Local||!EligiblePlayer(player))return Msg.Park;
            if(!Eligible(p,player.HQ)||!p.ReadyToDrive)return Msg.Unavailable;
            if(FieldPassenger.Viewing(p)||p.remoteOccupied&&p!=local||p.directControlled&&Viewer(player)!=p)return Msg.Occupied;
            return Msg.None;
        }
        internal static bool Choose(Person p){
            if(!AirNetwork.Playing||Falling||Waiting||FieldGunner.Active||p==local)return false;
            var player=Local;
            var status=Check(p,player);
            if(status!=Msg.None){Show(status);return false;}
            if(AirNetwork.Client){
                if(!AirNetwork.CanSend)return false;
                pending=p;requested=Time.unscaledTime;
                var m=wire.Begin(AirNetwork.Version);m.B((byte)Code.Take);m.U((uint)p.id);m.Id(p.body);
                AirNetwork.SendField(m,true);return true;
            }
            return Take(player,null,p)==Msg.None;
        }
        static Msg Take(Player player,AirNetwork.Peer g,Person person){
            if(!AirNetwork.Authority)return Msg.Unavailable;
            var code=Check(person,player);if(code!=Msg.None)return code;
            var old=Find(player);
            if(old!=null&&old.soldier==person)return Msg.Occupied;
            if(old!=null)End(old,false,false);
            var d=new Lease{who=player,peer=g,soldier=person,token=++serial,touched=Time.unscaledTime};
            if(d.token==0)d.token=++serial;
            d.command.yaw=person.facing.eulerAngles.y;d.Idle();
            drivers.Add(d);
            person.AcquireDirect(d.motor);
            if(g==null){if(!BeginLocal(person,d.token)){End(d,false,true);return Msg.Unavailable;}}
            else {
                var w=wire.Begin(g.epoch);w.B((byte)Code.Grant);w.U(d.token);w.U((uint)person.id);w.Id(person.body);
                w.Post(g.connection,AirNetwork.Kind.Control);
            }
            return Msg.None;
        }
        static void End(Lease d,bool notify,bool restore){
            if(d==null)return;
            drivers.Remove(d);
            bool fell=notify&&Downed(d.soldier);
            d.soldier.ReleaseDirect();
            if(d.peer==null){if(restore)EndLocal(fell);return;}
            if(notify){
                var w=wire.Begin(d.peer.epoch);w.B((int)(fell?Code.Fell:Code.End));w.U(d.token);
                w.Post(d.peer.connection,AirNetwork.Kind.Control);
            }
        }
        internal static void Disconnect(AirNetwork.Peer g){
            FieldPassenger.Disconnect(g);
            for(int i=drivers.Count-1;i>=0;i--)if(drivers[i].peer==g)End(drivers[i],false,true);
        }
        internal static void Reset(){
            for(int i=drivers.Count-1;i>=0;i--)End(drivers[i],false,true);
            EndLocal();FinishFall();pending=null;
        }
        static bool BeginLocal(Person p,uint id){
            FieldArms landing=null;
            if(!Active&&!FieldPassenger.TakeLandingView(p,out landing)&&!FieldView.Claim())return false;
            if(local!=null&&local!=p&&AirNetwork.Client)local.directControlled=false;
            local=p;local.directControlled=true;ticket=id;pending=null;
            try{StartView(p,landing);FieldPassenger.ResumeView(p);return true;}
            catch(Exception e){
                LittleOwl.Log.LogWarning("Infantry view unavailable: "+e.Message);
                EndLocal();return false;
            }
        }
        static void EndLocal(bool fell=false){
            CancelStand();
            pending=null;
            if(local==null)return;
            var last=local;FieldStand.Lens(last,false);
            if(AirNetwork.Client)local.directControlled=false;
            local=null;ticket=0;
            try{
                if(fell&&BeginFall(last))return;
            }finally{
                if(!Falling){try{StopView();}finally{FieldView.Release(last);}}
            }
        }
        static void Show(Msg code){
            if(Active){Warn(code);return;}
            if(Flight.action)Flight.action.page?.Show(Notice(code),true);
        }
        static void ReturnTicket(uint t){
            if(!AirNetwork.CanSend||t==0)return;
            var p=wire.Begin(AirNetwork.Version);p.B((int)Code.Release);p.U(t);AirNetwork.SendField(p,true);
        }
        internal static void Leave(){
            if(!Active){pending=null;FinishFall();return;}
            if(AirNetwork.Client)ReturnTicket(ticket);else End(Find(Local),false,false);
            EndLocal();
        }
        internal static void Input(AirNetwork.Peer g,Player player,ref AirNetwork.Input p){
            var k=(Code)p.B();uint v=p.U();
            if(!p.ok)return;
            var now=Time.unscaledTime;
            if(k==Code.Take){
                uint body=p.U();if(!p.Done||body==0||!Flight.action)return;
                if(now<g.nextClaim){
                    var denial=wire.Begin(g.epoch);denial.B((int)Code.Deny);denial.U(v);denial.B((byte)Msg.Unavailable);
                    denial.Post(g.connection,AirNetwork.Kind.Control);return;
                }
                g.nextClaim=now+.16f;
                Msg status=Msg.Unavailable;
                foreach(var m in Flight.action.people){
                    if(m.id!=(int)v||m.team.faction!=player.HQ||!m.body||m.body.NetId!=body)continue;
                    status=Take(player,g,m);break;
                }
                if(status!=Msg.None){
                    var w=wire.Begin(g.epoch);w.B((int)Code.Deny);w.U(v);w.B((byte)status);
                    w.Post(g.connection,AirNetwork.Kind.Control);
                }
                return;
            }
            var d=Find(player);
            if(d==null||d.token!=v||d.peer!=g)return;
            if(k==Code.Release&&p.Done){End(d,true,true);return;}
            if(k!=Code.Input&&k!=Code.Edge)return;
            if(now-d.touched>2)return;
            ushort next=(ushort)p.H();byte group=(byte)p.B();var f=new FootIntent();
            if(f.Decode(ref p)){
                if(now-d.touched>.28f)d.Idle(true);
                d.Receive(next,group,k==Code.Edge,in f,now);
            }
        }
        internal static void Frame(AirNetwork.Peer g,Player player,float now){
            var d=Find(player);
            if(d==null||d.peer!=g||d.soldier.team.faction!=player.HQ)return;
            var w=wire.Begin(g.epoch);w.B((int)Code.Sample);w.U(d.token);w.H(unchecked(++d.sample));
            d.motor.Write(d.soldier,w,d.triggerBlocked);
            w.Post(g.connection,AirNetwork.Kind.Control,false);
        }
        internal static void Receive(ref AirNetwork.Input p){
            var k=(Code)p.B();uint t=p.U();
            if(!p.ok)return;
            if(k==Code.Grant){
                var id=p.U();var b=p.U();
                if(!p.Done)return;
                var player=Local;
                if(!player||pending==null||id!=pending.id||!Eligible(pending,player.HQ)||pending.body.NetId!=b||!BeginLocal(pending,t)){
                    ReturnTicket(t);pending=null;
                }
            }else if(k==Code.Deny){
                var code=(Msg)p.B();if(!p.Done||pending==null||pending.id!=t)return;
                pending=null;Show(code);
            }else if(Active&&t==ticket){
                if((k==Code.End||k==Code.Fell)&&p.Done)EndLocal(k==Code.Fell||Downed(local));
                else if(k==Code.Sample)ReadView(ref p);
            }
        }
        internal static void Tick(Flight f,float now,float dt){
            float clock=Time.unscaledTime;
            for(int i=drivers.Count-1;i>=0;i--){
                var d=drivers[i];var p=d.soldier;
                if(!EligiblePlayer(d.who)||!Eligible(p,d.who.HQ)||!p.ReadyToDrive||
                   d.peer!=null&&(!d.peer.ready||d.peer.side!=d.who.HQ||clock-d.touched>2)){
                    End(d,true,true);continue;
                }
                if(d.peer!=null&&clock-d.touched>.28f){
                    d.Idle(true);
                }
            }
            if(Waiting&&clock-requested>3){pending=null;Show(Msg.Lost);}
            if(!Active)return;
            var who=Local;
            if(!who||!FieldView.Active||!Eligible(local,who.HQ)||AirNetwork.Client&&(!AirNetwork.CanSend||clock-lastSample>2.2f)){
                if(AirNetwork.Client&&who&&AirNetwork.CanSend&&Downed(local)){
                    ReturnTicket(ticket);EndLocal(true);
                }else Leave();
                return;
            }
            Poll(now,dt,clock);
        }
        internal static bool Drive(Person p,float now,float dt){
            for(int i=0;i<drivers.Count;i++){
                var d=drivers[i];if(d.soldier!=p)continue;
                d.Consume();p.RunDirect(d.motor,d.command,now,dt);return true;
            }
            return false;
        }
    }
}
