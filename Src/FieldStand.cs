using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal static partial class FieldControl {
        // Press runs inside the existing direct motor on the authority.
        // Do not grant any placement or aim privileges to a mirrored actor.
        internal static Lease StandDriver(Person p){
            if(!AirNetwork.Authority||p==null||!p.directControlled)return null;
            for(int i=0;i<drivers.Count;i++){
                var d=drivers[i];
                if(d.soldier==p)return d;
            }
            return null;
        }
    }
    internal static partial class AirNetwork {
        internal sealed partial class Peer {
            internal uint standEpoch,standRevision;
            internal List<FieldStand.Sent> sentStands;
        }
    }
    internal static class FieldStand {
        internal const float Span=.72f,Range=120f,Reach=2.3f;
        static readonly V Head=V.up*1.18f;
        static readonly List<Stand> stands=new List<Stand>(4);
        static uint next,revision;
        internal static int Count=>stands.Count;
        sealed class Stand {
            internal int owner;
            internal FieldControl.Lease driver;
            internal FactionHQ side;
            internal uint serial,pose;
            internal GlobalPosition foot;
            internal V normal;
            internal float start,baseYaw,yaw,pitch;
            internal bool remote;
            internal FieldStandModel model;
            V lastFoot;
            uint lastPose;
            bool unfolded;
            internal void Move(float heading,float tilt,bool active){
                yaw=heading;pitch=tilt;
                uint packed=(uint)(Angle(heading)|((RoundToInt(tilt*256)&65535)<<16));
                if(pose!=packed||remote!=active){pose=packed;remote=active;revision++;}
            }
            internal void Show(float age){
                var at=foot.ToLocalPosition();
                if(model==null){
                    model=new FieldStandModel(false);
                    // The legs retain their original direction on late join.
                    model.Show(at,normal,baseYaw,pitch,0,true);
                }else if(unfolded&&lastPose==pose&&lastFoot.Equals(at))return;
                model.Show(at,normal,yaw,pitch,Clamp01(age/Span),true);
                lastFoot=at;lastPose=pose;unfolded=age>=Span;
            }
            internal void Hide(){
                model?.Destroy();model=null;unfolded=false;
            }
        }
        static int Index(Person p){
            if(p!=null)for(int i=0;i<stands.Count;i++)if(stands[i].owner==p.id)return i;
            return -1;
        }
        static Stand Find(Person p){
            int i=Index(p);return i<0?null:stands[i];
        }
        static int Angle(float yaw)=>RoundToInt(Repeat(yaw,360)*65536f/360)&65535;
        static bool ValidAngles(float yaw,float pitch)=>Abs(yaw)<=720f&&Abs(pitch)<=86f;
        internal static float Distance(Person p){
            var s=Find(p);
            return s==null?-1:(s.foot-p.boots).magnitude;
        }
        internal static float Since(Person p){
            var s=Find(p);
            return s==null?99f:Max(0,Time.time-s.start);
        }
        internal static bool IsRemote(Person p)=>Find(p)?.remote==true;
        internal static V Origin(Person p){
            var s=Find(p);
            return s!=null?s.foot.ToLocalPosition()+Head:p!=null?p.DirectEye:V.zero;
        }
        internal static void Lens(Person p,bool hide){
            if(stands.Count!=0)Find(p)?.model?.Lens(hide);
        }
        internal static V Direction(Person p){
            var s=Find(p);
            return s!=null?Q.Euler(s.pitch,s.yaw,0)*V.forward:p!=null?p.direction:V.forward;
        }
        static bool Owned(FieldControl.Lease d){
            if(d==null||!d.who||!d.who.HQ||d.token==0)return false;
            var p=d.soldier;
            return p!=null&&p.directControlled&&FieldControl.Eligible(p,d.who.HQ)&&p.ReadyToDrive&&
                (d.peer==null||d.peer.ready&&d.peer.side==d.who.HQ&&Time.unscaledTime-d.touched<=2);
        }
        static bool Laser(FieldControl.Lease d)=>Owned(d)&&d.motor.item==HandItem.Laser&&
            d.command.item==HandItem.Laser&&!d.soldier.stores.changing&&d.soldier.pull<.03f&&
            !d.soldier.stationKeeping&&!FieldMedical.Busy(d.soldier);

        // Preview is advisory only. Press always samples the current host
        // terrain, the approach from the body, and the three actual leg tips.
        internal static bool Preview(Person p,float yaw,out V foot,out V normal){
            foot=default;normal=V.up;
            if(p==null||!ValidAngles(yaw,0))return false;
            var q=Q.Euler(0,yaw,0);
            V from=p.point,axis=q*V.forward;
            foot=from+axis*1.34f;
            if(Find(p)!=null||!p.directControlled||p.state!=State.Field||p.health<=0||!p.body||
               p.body.disabled||p.on||p.ride||p.van!=null||p.vaulting||p.stationKeeping||
               p.DirectLow>.15f||p.pace>.65f||FieldMedical.Busy(p))return false;
            if(!Transport.Support(foot+V.up*.53f,1.06f,out var floor,out var n))return false;
            foot=floor;normal=n;
            if(n.y<.97f||floor.y<Datum.LocalSeaY+.05f||Abs(floor.y-from.y)>.23f)return false;
            for(int i=0;i<3;i++){
                var tip=floor+Q.Euler(0,yaw+i*120f,0)*(V.forward*.43f);
                if(!Transport.Support(tip+V.up*.31f,.62f,out var at,out var slope)||
                   at.y<Datum.LocalSeaY+.035f||slope.y<.91f||Abs(V.Dot(at-floor,n))>.035f)return false;
            }
            if(FieldMotor.Clearance(p,from+V.up*.45f,from+V.up*1.14f,.15f,axis,1.34f)<1.339f||
               Physics.CheckBox(floor+V.up*.78f,new V(.46f,.61f,.46f),q,Person.ray,QueryTriggerInteraction.Ignore))return false;
            for(int i=0;i<stands.Count;i++)if((stands[i].foot.ToLocalPosition()-floor).sqrMagnitude<.96f*.96f)return false;
            return true;
        }
        internal static bool Press(Person p,float yaw,float pitch){
            var d=FieldControl.StandDriver(p);
            if(!Laser(d)||!ValidAngles(yaw,pitch))return false;
            int i=Index(p);
            if(i>=0){
                var s=stands[i];
                if(s.driver!=d||(s.foot-p.boots).sqrMagnitude>Reach*Reach)return false;
                var to=s.foot.ToLocalPosition()+Head-p.DirectEye;
                if(FieldMotor.Ray(p,p.DirectEye,to.normalized,to.magnitude,out _)<to.magnitude-.015f)return false;
                Remove(i);p.Foley(Noise.Fold,.27f,10);return true;
            }
            if(!Preview(p,yaw,out var foot,out var normal))return false;
            if(++next==0)next++;
            var placed=new Stand{serial=next,owner=p.id,driver=d,side=p.team.faction,
                start=Time.time,foot=foot.ToGlobalPosition(),normal=normal,baseYaw=yaw};
            placed.Move(yaw,pitch,false);
            stands.Add(placed);revision++;
            p.Foley(Noise.Tripod,.30f,14);
            return true;
        }
        static bool Linked(Stand s,Person p)=>s.driver.soldier==p&&Laser(s.driver)&&
            s.driver.command.Has(FieldBits.Aim)&&Time.time-s.start>=Span&&
            (s.foot-p.boots).sqrMagnitude<=Range*Range;
        internal static void Aim(Person p,bool remote,float yaw,float pitch){
            if(!AirNetwork.Authority||stands.Count==0)return;
            var s=Find(p);if(s==null)return;
            if(remote&&ValidAngles(yaw,pitch)&&Linked(s,p))s.Move(yaw,pitch,true);
            else if(s.remote)s.Move(s.yaw,s.pitch,false);
        }
        internal static void Tick(){
            if(stands.Count==0)return;
            float now=Time.time;
            bool authority=AirNetwork.Authority;
            FactionHQ local=null;
            if(AirNetwork.Host)GameManager.GetLocalHQ(out local);
            for(int i=stands.Count-1;i>=0;i--){
                var s=stands[i];
                if(authority){
                    if(!Owned(s.driver)||s.driver.who.HQ!=s.side){Remove(i);continue;}
                    if(s.remote&&!Linked(s,s.driver.soldier))s.Move(s.yaw,s.pitch,false);
                    if(AirNetwork.Host&&local!=s.side){s.Hide();continue;}
                }
                s.Show(now-s.start);
            }
        }
        static void Remove(int i){
            stands[i].Hide();stands.RemoveAt(i);revision++;
        }
        internal static void Release(Person p){
            int i=Index(p);if(i>=0)Remove(i);
        }
        internal static void Reset(){
            for(int i=stands.Count-1;i>=0;i--)Remove(i);
            FieldStandModel.Release();
        }

        // Only allies receive tripod geometry. The ordered, reliable channel
        // sends immutable base data once per placement or fresh peer epoch.
        // A head movement costs a packed angle pair and a flag, no repeated
        // world position, equipment data, or frame traffic while stationary.
        const int Add=1,Turn=2,Drop=3;
        internal struct Sent {
            internal uint serial,pose;
            internal bool remote;
        }
        static void Forget(AirNetwork.Peer g,List<Sent> sent,int i){
            var m=g.reply.Begin(g.epoch);
            m.B(Drop);m.U(sent[i].serial);
            m.Post(g.connection,AirNetwork.Kind.Stand);
            sent.RemoveAt(i);
        }
        internal static void Frame(AirNetwork.Peer g){
            if(g.standEpoch==g.epoch&&g.standRevision==revision)return;
            if(g.standEpoch!=g.epoch){
                g.standEpoch=g.epoch;g.sentStands?.Clear();
            }
            g.standRevision=revision;
            var sent=g.sentStands;
            int at=0;
            foreach(var s in stands){
                if(s.side!=g.side)continue;
                if(sent==null)sent=g.sentStands=new List<Sent>(4);
                // Stands are appended in creation order. Only removals can
                // cause an existing entry to move toward the front.
                while(at<sent.Count&&sent[at].serial!=s.serial)Forget(g,sent,at);
                bool add=at==sent.Count;
                if(!add&&sent[at].pose==s.pose&&sent[at].remote==s.remote){at++;continue;}
                var m=g.reply.Begin(g.epoch);
                m.B(add?Add:Turn);m.U(s.serial);
                if(add){
                    m.U((uint)s.owner);m.At(s.foot.AsVector3());m.Small(s.normal);
                    m.H(Angle(s.baseYaw));m.F(Max(0,Time.time-s.start));
                }
                m.U(s.pose);m.B(s.remote?1:0);
                m.Post(g.connection,AirNetwork.Kind.Stand);
                var state=new Sent{serial=s.serial,pose=s.pose,remote=s.remote};
                if(add)sent.Add(state);else sent[at]=state;
                at++;
            }
            if(sent!=null)while(sent.Count>at)Forget(g,sent,sent.Count-1);
        }
        internal static void Receive(ref AirNetwork.Input p){
            if(!AirNetwork.Client||!AirNetwork.CanSend)return;
            int kind=p.B();uint serial=p.U();
            if(!p.ok||serial==0||kind<Add||kind>Drop)return;
            int i=0;while(i<stands.Count&&stands[i].serial!=serial)i++;
            if(kind==Drop){
                if(i<stands.Count&&p.Done)Remove(i);
                return;
            }
            Stand s;
            if(kind==Add){
                if(i!=stands.Count||p.Left!=30)return;
                int owner=(int)p.U();var at=p.At();var normal=p.Small();
                float heading=p.H()*(360f/65536f),age=p.F();
                if(!p.ok||owner<=0||age<0||normal.y<.96f||Abs(normal.sqrMagnitude-1)>.035f)return;
                foreach(var old in stands)if(old.owner==owner)return;
                s=new Stand{owner=owner,serial=serial,foot=new GlobalPosition(at),normal=normal.normalized,
                    start=Time.time-age,baseYaw=heading};
            }else{
                if(i==stands.Count||p.Left!=5)return;
                s=stands[i];
            }
            uint pose=p.U();int remote=p.B();
            float yaw=(pose&65535u)*(360f/65536f),pitch=(short)(pose>>16)/256f;
            if(!p.Done||remote>1||!ValidAngles(yaw,pitch))return;
            if(kind==Add)stands.Add(s);
            if(remote==1)s.start=Min(s.start,Time.time-Span);
            s.Move(yaw,pitch,remote==1);
        }
    }
}
