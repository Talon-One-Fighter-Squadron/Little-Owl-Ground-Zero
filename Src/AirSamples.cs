using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N {
    internal sealed partial class Rider {
        // A network spectator must never trigger an expensive off-camera solve
        // by reading Root. The LOD path already has the intended world transform.
        internal Posture broadcast;
        internal bool MovingOnBench=>seated<0||lastPose.draw>0;
        internal void ReadTransform(out V v,out Q q){
            if(shelved){v=visualCenter;q=visualHeading;}
            else {v=actorRoot.position;q=actorRoot.rotation;}
        }
    }
}
namespace AH16N.Airborne {
    internal static partial class AirNetwork {
        internal struct Sample {
            internal float clock;
            internal V root;
            internal V rise;
            internal Q turn;
            internal uint frame;
            internal Posture pose;
            internal float cord,bloom;
            internal Q canopy;
            internal bool silk,seat,owl,bench;
            internal float benchScale;
            internal SupportPose support;
        }
        static float WriteSample(Packet m,Sent mem,Person s,V camera,bool view,float now){
            var r=s.rig;var d=s.on;
            r.ReadTransform(out V world,out Q turn);
            Transform frame=null;
            if(d&&d.plane)frame=d.plane.transform;
            else if(d&&d.shore&&d.shore.ship)frame=d.shore.ship.transform;
            else if(s.injury!=null&&s.injury.basket)frame=s.injury.basket.MedicalFrame;
            else if(s.van!=null&&s.van.mount&&(s.state==State.Mount||s.state==State.Road||s.state==State.Alight))
                frame=s.van.mount.transform;
            V coord=frame?frame.InverseTransformPoint(world):world.ToGlobalPosition().AsVector3();
            bool seat=d&&s.state==State.Seated&&d.plane;
            bool silk=s.chute!=null;
            bool owl=seat&&d.owl;
            bool foot=!frame&&(s.state==State.Field||s.state==State.Approaching);
            var position=foot?s.boots.AsVector3():coord;
            float moved=(position-mem.last).sqrMagnitude;
            mem.last=position;
            bool bench=owl&&r.MovingOnBench;
            int bits=(frame?1:0)|(seat?2:0)|(silk?4:0)|(owl?8:0)|(foot?16:0)|(bench?32:0);
            var pair=s.crew;
            if(foot&&pair!=null&&pair.stand!=null&&pair.stand.head&&pair.stand.head.gameObject.activeSelf){
                if(s==pair.gun)bits|=64;
                if(s==pair.hand&&r.kit.stand&&!r.kit.stand.gameObject.activeSelf)bits|=128;
            }
            m.U((uint)s.id);m.H(mem.revision);m.B(bits);
            if(foot){
                // Dormant renderers need not have been moved on the last
                // floating-origin shift. Simulated feet are always global.
                V root=s.boots.AsVector3(),lift=coord-root;
                if(lift.sqrMagnitude>3.24f||lift.y<.04f){lift=V.up*.797f;turn=s.facing;}
                m.At(root);m.Small(lift,96);
            }else if(frame)m.Short(coord,500);else m.At(coord);
            m.Turn(frame?Q.Inverse(frame.rotation)*turn:turn);
            if(silk){m.Unit(s.cord);m.Unit(s.bloom);m.Turn(s.canopy);}
            if(bench){
                PutBench(m,in r.lastPose,r.Root.localScale.x);
                return .046f;
            }
            if(seat)return owl?.095f:.82f;
            PutPose(m,r.broadcast);
            if((bits&64)!=0){
                SupportPose.Send(m,pair);
                if(pair.mode!=CrewMode.Set)return .046f;
            }
            float range2=view?(world-camera).sqrMagnitude:0;
            if(range2>1800*1800)return moved<.0001f?.74f:.28f;
            if(range2>550*550)return moved<.0001f?.46f:.15f;
            if(s.state==State.Field&&moved<.00002f&&s.pace<.02f&&r.broadcast.launch.draw<=0&&r.broadcast.shoulder<=0)return .21f;
            if(s.state==State.Road)return .28f;
            return .046f;
        }
        static void ReadSample(ref Input p,float stamp){
            int id=(int)p.U(),serial=p.H(),bits=p.B();
            var s=new Sample{clock=stamp,seat=(bits&2)!=0,silk=(bits&4)!=0,owl=(bits&8)!=0};
            s.root=(bits&1)!=0?p.Short(500):p.At();
            if((bits&16)!=0){s.rise=p.Small(96);s.root+=s.rise;}else s.rise=V.up*.797f;
            s.turn=p.Turn();
            if(s.silk){s.cord=p.Unit();s.bloom=p.Unit();s.canopy=p.Turn();}
            if((bits&32)!=0){s.bench=true;GetBench(ref p,ref s.pose.launch,out s.benchScale);}
            else if(!s.seat)GetPose(ref p,ref s.pose);
            if((bits&64)!=0)s.support.Get(ref p);
            s.support.backpack=(bits&128)!=0;
            if(!p.ok||!copies.TryGetValue(id,out var actor)||actor.serial!=serial)return;
            if((bits&1)!=0)s.frame=actor.info.carrier!=0?actor.info.carrier:actor.info.ride;
            actor.Accept(s);
        }
        // Pose inputs, never bone matrices. Idle seats are reconstructed locally.
        static void PutPose(Packet m,in Posture x){
            int bits=(x.line>0||x.handheld>0||x.shoulder>0?1:0)|
                (x.brace>0||x.release>0||x.openLeft>0||x.openRight>0||x.secure>0||x.onCord>0?2:0)|
                (x.launch.draw>0?4:0)|(x.observe>0||x.slingOut>0?8:0)|(x.cabinSeat?16:0)|
                (x.guard>0||x.lift>0||x.narrow>0||x.straps>0?32:0)|(x.fromHelper!=V.zero?64:0)|
                (x.casualty>0?128:0);
            m.B(bits);m.Delta(x.pitch);m.Delta(x.twist);m.Delta(x.lean);m.Delta(x.look);m.Delta(x.nod);
            m.Delta(x.stride,100);m.Unit(x.motion);m.Unit(x.seat);m.Unit(x.trail);m.Unit(x.plantedKnee);
            m.Unit(x.flat);m.Delta(x.waist,2);m.Unit(x.advance);
            m.Small(x.footL);m.Small(x.footR);m.Turn(x.rotL);m.Turn(x.rotR);
            if((bits&1)!=0){
                m.Unit(x.shoulder);m.Unit(x.line);m.Unit(x.handheld);m.Unit(x.seating);
                m.Delta(x.kickBack,1000);m.Small(x.inHand,170);m.Small(x.cheek,720);
                m.Turn(x.aim);m.Turn(x.eyeFrame);m.Turn(x.restBore);
            }
            if((bits&2)!=0){
                m.Unit(x.openLeft);m.Unit(x.openRight);m.Unit(x.brace);m.Unit(x.release);
                m.Unit(x.secure);m.Unit(x.onCord);
                m.Small(x.leftGoal,83);m.Small(x.rightGoal,83);m.Turn(x.leftFacing);m.Turn(x.rightFacing);
            }
            if((bits&4)!=0){
                m.Unit(x.launch.draw);m.Unit(x.launch.shock);m.Unit(x.launch.kneel);
                m.Small(x.launch.sight,126);m.B(x.launch.idx);m.Delta(x.launch.walk,50);
            }
            if((bits&8)!=0){m.Unit(x.observe);m.Unit(x.slingOut);}
            if((bits&32)!=0){m.Unit(x.guard);m.Unit(x.lift);m.Unit(x.narrow);m.Unit(x.straps);}
            if((bits&64)!=0)m.Small(x.fromHelper,80);
            if((bits&128)!=0)m.Unit(x.casualty);
        }
        static void GetPose(ref Input m,ref Posture x){
            int bits=m.B();
            x.pitch=m.Delta();x.twist=m.Delta();x.lean=m.Delta();x.look=m.Delta();x.nod=m.Delta();
            x.stride=m.Delta(100);x.motion=m.Unit();x.seat=m.Unit();x.trail=m.Unit();x.plantedKnee=m.Unit();
            x.flat=m.Unit();x.waist=m.Delta(2);x.advance=m.Unit();
            x.footL=m.Small();x.footR=m.Small();x.rotL=m.Turn();x.rotR=m.Turn();
            x.eyeFrame=x.aim=x.restBore=x.leftFacing=x.rightFacing=Q.identity;
            x.cabinSeat=(bits&16)!=0;
            if((bits&1)!=0){
                x.shoulder=m.Unit();x.line=m.Unit();x.handheld=m.Unit();x.seating=m.Unit();
                x.kickBack=m.Delta(1000);x.inHand=m.Small(170);x.cheek=m.Small(720);
                x.aim=m.Turn();x.eyeFrame=m.Turn();x.restBore=m.Turn();
            }
            if((bits&2)!=0){
                x.openLeft=m.Unit();x.openRight=m.Unit();x.brace=m.Unit();x.release=m.Unit();
                x.secure=m.Unit();x.onCord=m.Unit();
                x.leftGoal=m.Small(83);x.rightGoal=m.Small(83);x.leftFacing=m.Turn();x.rightFacing=m.Turn();
            }
            if((bits&4)!=0){
                x.launch.draw=m.Unit();x.launch.shock=m.Unit();x.launch.kneel=m.Unit();
                x.launch.sight=m.Small(126);x.launch.idx=m.B();x.launch.walk=m.Delta(50);
                x.launch.dismount=true;x.launch.release=1;x.launch.vertical=V.up;
            }
            if((bits&8)!=0){x.observe=m.Unit();x.slingOut=m.Unit();}
            if((bits&32)!=0){x.guard=m.Unit();x.lift=m.Unit();x.narrow=m.Unit();x.straps=m.Unit();}
            if((bits&64)!=0)x.fromHelper=m.Small(80);
            if((bits&128)!=0)x.casualty=m.Unit();
        }
        // A stationary helper can be sampled 210 ms apart. Blend both
        // wrists using the existing samples, without sending more poses.
        static void MixAssistance(in Posture a,in Posture b,float t,ref Posture x){
            if(a.brace<=0||a.release<=0||b.brace<=0||b.release<=0)return;
            x.leftFacing=Q.Slerp(a.leftFacing,b.leftFacing,t);
            x.rightFacing=Q.Slerp(a.rightFacing,b.rightFacing,t);
            x.openLeft=Mathf.Lerp(a.openLeft,b.openLeft,t);
            x.openRight=Mathf.Lerp(a.openRight,b.openRight,t);
            x.secure=Mathf.Lerp(a.secure,b.secure,t);
        }
        static void Mix(in Posture a,in Posture b,float t,out Posture x){
            x=b;
            float L(float v,float w)=>v+(w-v)*t;
            x.pitch=L(a.pitch,b.pitch);x.lean=L(a.lean,b.lean);x.twist=L(a.twist,b.twist);
            x.look=L(a.look,b.look);x.nod=L(a.nod,b.nod);x.stride=L(a.stride,b.stride);
            x.advance=L(a.advance,b.advance);x.motion=L(a.motion,b.motion);x.waist=L(a.waist,b.waist);
            x.seat=L(a.seat,b.seat);x.flat=L(a.flat,b.flat);x.trail=L(a.trail,b.trail);
            x.casualty=L(a.casualty,b.casualty);
            x.footL=V.LerpUnclamped(a.footL,b.footL,t);x.footR=V.LerpUnclamped(a.footR,b.footR,t);
            x.rotL=Q.Lerp(a.rotL,b.rotL,t);x.rotR=Q.Lerp(a.rotR,b.rotR,t);
            x.plantedKnee=L(a.plantedKnee,b.plantedKnee);x.line=L(a.line,b.line);
            x.shoulder=L(a.shoulder,b.shoulder);x.guard=L(a.guard,b.guard);
            x.lift=L(a.lift,b.lift);x.release=L(a.release,b.release);x.brace=L(a.brace,b.brace);
            x.leftGoal=V.LerpUnclamped(a.leftGoal,b.leftGoal,t);x.rightGoal=V.LerpUnclamped(a.rightGoal,b.rightGoal,t);
            if(x.shoulder>0||x.line>0){
                x.aim=Q.Lerp(a.aim,b.aim,t);x.eyeFrame=Q.Lerp(a.eyeFrame,b.eyeFrame,t);x.restBore=Q.Lerp(a.restBore,b.restBore,t);
                x.cheek=V.LerpUnclamped(a.cheek,b.cheek,t);x.inHand=V.LerpUnclamped(a.inHand,b.inHand,t);
                x.handheld=L(a.handheld,b.handheld);x.seating=L(a.seating,b.seating);
            }
            x.launch.draw=L(a.launch.draw,b.launch.draw);
            if(a.launch.draw>0&&b.launch.draw>0)x.launch.sight=V.LerpUnclamped(a.launch.sight,b.launch.sight,t);
            else if(a.launch.draw>0){x.launch=a.launch;x.launch.draw=L(a.launch.draw,0);}
            x.observe=L(a.observe,b.observe);x.slingOut=L(a.slingOut,b.slingOut);
        }
    }
}
