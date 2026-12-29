using NuclearOption.Networking;
using UnityEngine;
using Q=UnityEngine.Quaternion;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;
namespace AH16N.Airborne {
    internal static partial class AirNetwork {
        internal sealed partial class Peer {internal float owlAfter;}
        internal static void SendSeat(Packet p){if(CanSend)p.Post(network.Client.Player,Kind.OwlSeat);}
        internal static void Seats(OwlSeat b,bool reliable){
            foreach(var g in peers)if(g.ready&&g.side==b.Plane.NetworkHQ)b.Notify(g,reliable);
        }
    }
    internal sealed partial class OwlSeat {
        enum Op:byte {Open=1,Shut,Join,Leave}
        static readonly AirNetwork.Packet wire=new AirNetwork.Packet();
        static OwlSeat mine;
        static float yaw,pitch,blockedUntil,reportEnd;
        static string message;
        ushort sent,last;
        internal static bool Active=>mine!=null;
        internal static string Report=>Time.unscaledTime<reportEnd?message:null;
        static void ReportFor(string text){message=text;reportEnd=Time.unscaledTime+2.8f;}
        static void Ask(Op op,uint id){
            if(id==0||Time.unscaledTime<blockedUntil&&op!=Op.Leave)return;
            var local=FieldControl.Local;
            if(!local)return;
            blockedUntil=Time.unscaledTime+.23f;
            if(AirNetwork.Client){
                if(!AirNetwork.CanSend)return;
                var m=wire.Begin(AirNetwork.Version);m.B((int)op);m.U(id);AirNetwork.SendSeat(m);
            }else if(AirNetwork.Authority&&!Handle(local,op,id))ReportFor("Owl seat unavailable");
        }
        internal static void Toggle(){
            var player=FieldControl.Local;
            var b=player?For(player.Aircraft):null;
            if(b!=null)Ask(b.open?Op.Shut:Op.Open,b.Plane.NetId);
        }
        internal static void Join(uint id)=>Ask(Op.Join,id);
        static bool Handle(Player actor,Op op,uint id){
            if(!actor||!actor.HQ||!AirNetwork.Authority)return false;
            foreach(var b in bays){
                var a=b.Plane;
                if(!a||a.NetId!=id||b.released||!b.Valid||a.NetworkHQ!=actor.HQ||!a.IsServer)continue;
                if(b.rolling||b.pending)return false;
                if(op==Op.Open||op==Op.Shut){
                    if(a.Player!=actor||actor.Aircraft!=a||a.HasEjected()||!AirNetwork.OwlOwner(actor))return false;
                    if(op==Op.Shut){b.Close();return true;}
                    b.pilot=actor;b.open=true;
                }else if(op==Op.Join){
                    if(!b.open||b.occupant!=0||!b.Connected||Owns(actor)||Id(actor)==0||
                       !OwlArrival.CanLaunch(actor,a,out _))return false;
                    b.guest=actor;b.occupant=Id(actor);
                    if(actor==FieldControl.Local&&!b.Enter()){b.occupant=0;b.guest=null;return false;}
                    b.deck.Notify("Owl · pilot aboard");
                }else if(op==Op.Leave&&actor==b.guest){
                    b.occupant=0;b.guest=null;if(mine==b)LeaveView(false);
                }else return false;
                b.Publish();return true;
            }
            return false;
        }
        internal static void Input(AirNetwork.Peer peer,Player actor,ref AirNetwork.Input p){
            var op=(Op)p.B();uint id=p.U();
            if(!p.Done||!actor||!peer.ready||actor.HQ!=peer.side||Time.unscaledTime<peer.owlAfter)return;
            peer.owlAfter=Time.unscaledTime+.12f;
            if(!Handle(actor,op,id)){
                var m=wire.Begin(peer.epoch);m.U(0);m.Post(peer.connection,AirNetwork.Kind.OwlSeat);
            }
        }
        void Publish(bool reliable=true){
            if(!AirNetwork.Host||AirNetwork.Guests==0)return;
            ++sent;AirNetwork.Seats(this,reliable);
        }
        internal void Notify(AirNetwork.Peer g,bool reliable){
            var m=wire.Begin(g.epoch);m.Id(Plane);m.H(sent);
            m.B((open?1:0)|(pending?2:0)|(rolling?4:0)|(returning?8:0)|(released?16:0));
            m.U(occupant);m.F(elapsed);m.F(grade);m.F(edge);
            m.Post(g.connection,AirNetwork.Kind.OwlSeat,reliable);
        }
        internal static void Receive(ref AirNetwork.Input p){
            uint carrier=p.U();
            if(carrier==0){if(p.Done)ReportFor("Owl seat unavailable");return;}
            ushort sequence=(ushort)p.H();int state=p.B();uint who=p.U();
            float time=p.F(),angle=p.F(),end=p.F();
            var b=For(AirNetwork.Entity<Aircraft>(carrier));var player=FieldControl.Local;
            if(!p.Done||b==null||!player||player.HQ!=b.Plane.NetworkHQ||!b.Valid||
                b.last!=0&&(short)(sequence-b.last)<=0)return;
            b.last=sequence;
            if((state&16)!=0){b.Arrived();return;}
            bool moving=b.rolling;
            b.open=(state&1)!=0;b.pending=(state&2)!=0;b.rolling=(state&4)!=0;b.returning=(state&8)!=0;
            b.occupant=who;b.grade=angle;b.edge=end;
            if(!b.rolling||!moving||Abs(time-b.elapsed)>.32f)b.elapsed=Clamp(time,0,Duration);
            else b.elapsed+=Clamp(time-b.elapsed,-.012f,.012f);
            if(!b.rolling&&moving)b.Place(0);
            if(who!=0&&Id(player)==who){
                if(mine==null&&!b.Enter())Ask(Op.Leave,carrier);
            }else if(mine==b)LeaveView(false);
        }
        bool Enter(){
            if(Active||!Valid||!FieldView.Claim())return false;
            FlightDeck.DropSeat();OwlInterlock.Arm();mine=this;pitch=yaw=0;pallet.Cockpit(true);
            return true;
        }
        static void LeaveView(bool launch){
            if(mine==null)return;
            var b=mine;mine=null;
            if(b.pallet!=null&&b.pallet.Root)b.pallet.Cockpit(false);
            if(launch){if(!OwlInterlock.Mounting)FieldView.IntoAircraft();}else {FlightDeck.DropSeat();OwlInterlock.Reset();FieldView.Release();}
        }
        // The reliable aircraft spawn carries the pose from the server tick.
        // The staged eye has already travelled during packet transit. On
        // the owner only, advance by that measured transit along the given
        // velocity before native joints are built. No live flight corrections.
        internal static void MatchExit(Aircraft a){
            var b=mine;
            if(!AirNetwork.Client||b==null||!b.Valid||!b.rolling||b.progress<.93f||
               a.Player!=FieldControl.Local||!a.rb)return;
            V v=a.startingVelocity;
            float speed=v.sqrMagnitude;
            if(speed<32*32||speed>112*112)return;
            V at=a.transform.position;
            V delta=b.pallet.Root.position-at;
            float dt=V.Dot(delta,v)/speed;
            if(dt<=0||dt>.15f||(delta-dt*v).sqrMagnitude>2.25f)return;
            V p=at+v*Min(.10f,dt);
            a.transform.position=p;
            a.rb.position=p;
        }
        internal static void Late(){
            OwlInterlock.Advance();
            var b=mine;
            if(b==null)return;
            var p=FieldControl.Local;
            if(p&&p.Aircraft&&LittleOwl.IsBird(p.Aircraft)){
                LeaveView(true);
                if(AirNetwork.Client&&b.rolling)b.Complete();
                return;
            }
            if(!p||!b.Valid||!FieldView.Active||b.Plane.NetworkHQ!=p.HQ||AirNetwork.Client&&!AirNetwork.CanSend){
                if(b.Plane&&!b.rolling)Ask(Op.Leave,b.Plane.NetId);
                LeaveView(false);return;
            }
            FlightDeck.StageSeat(b.pallet.faces,Max(0,b.elapsed-Duration+.78f));
            if(!FieldView.Blocked){
                if(!b.pending&&!b.rolling&&FieldKeys.Down(FieldKey.Exit)){Ask(Op.Leave,b.Plane.NetId);return;}
                var delta=FieldView.LookDelta(Time.unscaledDeltaTime,1);
                yaw=Clamp(yaw+delta.x,-103,103);pitch=Clamp(pitch+delta.y,-56,58);
            }
            float still=1-SmoothStep(0,1,InverseLerp(.75f,1,b.progress));
            var eye=b.pallet.Eye;
            Q look=Q.Euler(pitch*still,yaw*still,0);
            V offset=V.zero;
            if(PlayerSettings.useTrackIR){
                var tracked=HeadTrackerManager.GetOffset(V.zero,look);
                look=tracked.rotation;
                float az=DeltaAngle(0,look.eulerAngles.y);
                float side=Clamp01(Abs(az*.015f)-.5f)*.2f*Sign(az);
                var pos=tracked.position;
                offset=new V(Clamp(pos.x+side,-.25f,.25f),Clamp(pos.y,-.15f,.15f),Clamp(pos.z,-.15f,.15f));
            }
            FieldView.Pose(eye.TransformPoint(offset),eye.rotation*look,PlayerSettings.defaultFoV);
        }
        internal static void Reset(){LeaveView(false);FlightDeck.DropSeat();OwlInterlock.CancelMount();OwlInterlock.Reset();reportEnd=blockedUntil=0;}
    }
}