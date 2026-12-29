using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using K=AH16N.Airborne.FieldKey;

namespace AH16N.Airborne {
    // Only intent and a carrier-relative unit vector go up the passenger
    // channel. The host owns the seat, weapon inventory, lock and round.
    internal static partial class FieldPassenger {
        internal sealed class Bench {
            internal byte input;
            internal int sequence;
            internal V look;
            internal float expiry,nextScan,settle,checkedAt,seen,readyAt;
            internal bool clear,locked,tracking,spent;
            internal int ammo;
            internal Unit target;
            internal bool Ready=>Time.unscaledTime<seen;
            internal bool Up=>Ready&&input!=0&&Time.unscaledTime<expiry;
            internal void ResetLock(){target=null;checkedAt=settle=0;clear=locked=tracking=false;}
            internal void Read(int bits,V ray,float now){
                if((bits&4)==0)spent=false;
                if((bits&2)==0)ResetLock();
                input=(byte)bits;look=ray;expiry=now+.3f;
            }
        }
        static readonly Bench remoteBench=new Bench();
        static float sendAfter;
        static int lastIntent,sequence;
        static Bench LocalBench=>!Active?null:AirNetwork.Client?remoteBench:Of(FieldControl.Local)?.bench;
        internal static bool AirReady=>LocalBench?.Ready==true;
        internal static bool AirRaised=>LocalBench?.Up==true;
        internal static bool AirAim=>AirRaised&&(LocalBench.input&2)!=0;
        internal static bool AirLocked=>AirAim&&LocalBench.locked;
        internal static bool AirSeeking=>AirAim&&LocalBench.tracking;
        internal static float AirReload=>Max(0,(LocalBench?.readyAt??0)-Time.time);
        internal static int AirAmmo=>LocalBench?.ammo??0;
        internal static Bench Operator(Person member,Aircraft plane){
            if(member==null||member.launcher!=TubeRole.Stinger||member.state!=State.Seated)return null;
            for(int i=0;i<riders.Count;i++){
                var r=riders[i];
                if(r.person==member&&r.transport==plane)return r.bench;
            }
            return null;
        }
        static void ResetBench(){
            remoteBench.ResetLock();remoteBench.seen=remoteBench.readyAt=remoteBench.expiry=0;
            remoteBench.ammo=remoteBench.input=0;
            sendAfter=0;lastIntent=sequence=0;
        }
        static void BenchKeys(float now){
            if(!Seated||Local.launcher!=TubeRole.Stinger||!(Carrier is Aircraft))return;
            var b=LocalBench;
            if(b==null||!b.Ready)return;
            int bits=0;
            if(!FieldView.Blocked&&!FieldGunner.Active&&FieldView.Lens&&!PassengerRope.Descending(Local)&&!ExitFirst){
                if((b.Up||FieldKeys.Down(K.Launcher))&&!FieldKeys.Down(K.Rifle)){
                    bits=1;
                    if(FieldKeys.Held(K.Aim)){
                        bits|=2;
                        if(FieldKeys.Held(K.Fire))bits|=4;
                    }
                }
            }
            V ray=bits==0?V.zero:Carrier.transform.InverseTransformDirection(FieldView.Lens.transform.forward);
            b.Read(bits,ray,now);
            if(!AirNetwork.Client||bits==lastIntent&&(bits==0||now<sendAfter))return;
            var wire=output.Begin(AirNetwork.Version);
            wire.B((int)Action.Bench);wire.U(pass);wire.H(++sequence);wire.B(bits);wire.Short(ray,30000);
            AirNetwork.PassengerSend(wire,false);sendAfter=now+.06f;lastIntent=bits;
        }
        static void BenchInput(Ride r,ref AirNetwork.Input data,float now){
            int seq=data.H(),bits=data.B();
            V ray=data.Short(30000);
            if(!data.Done||r.bench==null||!r.bench.Ready||r.person.state!=State.Seated||
               (short)(seq-r.bench.sequence)<=0||bits!=0&&bits!=1&&bits!=3&&bits!=7||
               bits!=0&&Abs(ray.sqrMagnitude-1)>.005f)return;
            r.bench.sequence=seq;r.bench.Read(bits,ray.normalized,now);
        }
        static void WriteBench(Bench b,AirNetwork.Packet wire){
            if(b==null||!b.Ready){wire.B(0);return;}
            wire.B(1|(b.tracking?2:0)|(b.locked?4:0));wire.B(b.ammo);
            wire.H(Clamp(RoundToInt((b.readyAt-Time.time)*1000),0,65535));
        }
        static void ReadBench(int state,int left,int ms){
            var b=remoteBench;
            b.seen=state==0?0:Time.unscaledTime+1.2f;b.ammo=left;
            b.readyAt=Time.time+ms*.001f;
            b.tracking=(state&2)!=0;b.locked=(state&4)!=0;
        }
    }
}

namespace AH16N {
    internal sealed partial class Transport {
        Unit PickBenchTarget(Passenger p,V ray){
            if(!AirArc.Side(p.seat,ray))return null;
            V eye=transform.TransformPoint(Rider.Seat(p.seat)+V.up*.64f);
            V look=transform.TransformDirection(ray);
            air.NetworkHQ.GetTargetsWithinRange(sky,transform,AirArc.PlayerRadius,false);
            float best=.99863f;
            Unit pick=null;
            foreach(var t in sky){
                if(t==null||!t.TryGetUnit(out Unit u)||!(u is Aircraft)||!u||u==air)continue;
                V point=AirWatch.Centre(u);
                float score=V.Dot(look,(point-eye).normalized);
                if(score<=best||!InArc(p.seat,point-transform.position,direct:true)||!AirWatch.Hostile(air,u)||!AirWatch.Clear(eye,point))continue;
                pick=u;best=score;
            }
            return pick;
        }
        bool ManualSeat(Passenger p,Rider person,Airborne.FieldPassenger.Bench b){
            float now=Time.time,dt=Min(.08f,Time.deltaTime);
            bool station=!active&&!stowing&&!PickingUp&&p.seatTime<=0&&person.HasTube&&BenchOK(p.seat==2?0:1)&&
                air.IsServer&&!air.disabled&&air.rb&&air.NetworkHQ&&!Airborne.FieldMedical.Wounded(p.member);
            b.seen=station?Time.unscaledTime+.25f:0;b.ammo=p.rounds;b.readyAt=p.reloadAt;
            bool up=b.Up;
            bool aim=up&&(b.input&2)!=0&&AirArc.Side(p.seat,b.look)&&AirWatch.Airborne(air)&&
                ((air.LocalSim&&!air.simplePhysics)||RemoteAirframe)&&Ready(p,now);
            if(!aim)b.ResetLock();
            else if(now>=b.nextScan){
                b.nextScan=now+.10f;
                var next=PickBenchTarget(p,b.look);
                if(next!=b.target){b.ResetLock();b.target=next;}
            }
            var target=b.target;
            if(target){
                V delta=AirWatch.Centre(target)-transform.position;
                if(!InArc(p.seat,delta,direct:true)||!AirWatch.Airborne(target)||
                   V.Dot(transform.TransformDirection(b.look),delta.normalized)<.998f){
                    b.ResetLock();target=null;
                }
            }
            V desired=target?transform.InverseTransformDirection(AirWatch.Centre(target)-transform.position).normalized:
                up&&AirArc.Side(p.seat,b.look)?b.look:(p.seat==2?V.left:V.right);
            p.airAim=p.airDraw<=0?desired:V.RotateTowards(p.airAim,desired,dt*3.5f,0);
            bool lift=up&&(p.rounds>0&&now>=p.reloadAt||now<p.airHeld);
            p.airDraw=MoveTowards(p.airDraw,lift?1:0,dt/(lift?.48f:.36f));
            p.airShock=MoveTowards(p.airShock,0,dt*4.52f);
            if(p.airDraw<=0)return false;
            person.SitArmed(p.seat,transform,now,transform.TransformDirection(p.airAim),p.airDraw,p.airShock);
            if(!target||p.airDraw<1){b.settle=0;b.locked=b.tracking=false;return true;}
            bool trigger=(b.input&4)!=0&&!b.spent;
            if(now>=b.checkedAt){
                b.checkedAt=now+.075f;
                b.clear=BenchClear(p,person,target);
            }
            if(!b.clear){b.settle=0;b.locked=b.tracking=false;return true;}
            b.settle+=dt;b.tracking=true;b.locked=b.settle>=.68f;
            if(!b.locked||!trigger||dt<=0||!BenchClear(p,person,target))return true;
            b.spent=true;b.ResetLock();
            LaunchBench(p,person,target,now);
            b.ammo=p.rounds;b.readyAt=p.reloadAt;
            return true;
        }
        bool BenchClear(Passenger p,Rider person,Unit target){
            V ray=person.TubeLook*V.forward;
            V local=transform.InverseTransformDirection(ray);
            if(!AirArc.Side(p.seat,local)||!AirArc.ClearsRotor(transform.InverseTransformPoint(person.TubeEnd),local))return false;
            V cap=person.TubeRear,back=ray*-.55f;
            foreach(var mate in riders)if(mate!=null&&mate!=person&&mate.InRearPath(cap,back,.075f))return false;
            return AirWatch.SafeLock(person,air,target);
        }
    }
}
