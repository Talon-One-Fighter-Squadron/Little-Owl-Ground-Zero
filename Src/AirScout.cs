using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
namespace AH16N.Airborne {
    internal sealed partial class Team {
        float lastCall=-15;
        int lastBound=-1;
        void SignalTurn(float now){
            if(count<2||!moving||advances==lastBound||now<lastCall+8.1f||chief==null||
               !chief.GestureFree||chief.optics>.001f||!chief.ClearOfLanding||chief.crew!=null||
               chief.Follows||chief.advancing&&chief.pace>2.1f)return;
            lastBound=advances;lastCall=now;
            chief.directAt=now;
        }
    }
    internal sealed partial class Person {
        internal float optics,directAt=-12,waveAt;
        // directAt is the time the last instruction started. An old order must
        // not keep passive people on the immediate gesture path forever.
        bool Signalling(float now)=>signals!=null&&(signals.tool!=0||signals.blend>0)||liftLeft>0||now-directAt<1.067f||
                                      (role==Job.Scout&&(optics>0||now<putAway));
        internal int spotChecks,points;
        float putAway,scoutAt,nextGlass,liftLeft,signalTime,waveSweep;
        internal bool GestureFree=>!Raising&&!Sheltered&&!stationKeeping&&!stores.changing&&
            collect==null&&!vaulting&&ready<.045f&&fear<.241f&&team.order!=Instruction.Recall&&
            team.order!=Instruction.Ride&&!Shifting(Time.time)&&!wantShoulder;
        internal void ScanPost(float now){
            if(role!=Job.Scout||now<nextGlass||time<2.06f||pace>.32f||team.alarm>now||
               Follows||!GestureFree||now<directAt+1.39f||Flat(meeting-boots).sqrMagnitude>.534f)return;
            // Scan along the current watch line at a halt. The lenses give no
            // new sensor or perfect track and never keep the rifle busy.
            scoutAt=now;
            putAway=now+(onPost>0?4.17f:2.61f)+.69f*Sin(seed+now);
            nextGlass=putAway+11.76f+4.14f*Sin(seed-now*.7f);
            spotChecks++;
        }
        internal void SignalPose(ref Posture p,float now,float dt){
            if(signals!=null&&FieldSignals.Pose(this,ref p,now,dt)){
                putAway=-1;optics=liftLeft=0;directAt=-12;
                return;
            }
            bool scout=role==Job.Scout;
            bool gesture=GestureFree&&!Follows;
            float u=now-directAt;
            if(scout){
                if(!gesture||pace>.67f||u<1.19f||p.shoulder>.05f)putAway=-1;
                float before=optics;
                optics=MoveTowards(optics,now<putAway?1:0,(now<putAway?1.319f:gesture?1.56f:2.51f)*dt);
                if(before<.257f&&optics>=.257f)Foley(Noise.Cloth,.192f,9);
                if(before>.206f&&optics<=.206f)Foley(Noise.Handle,.169f,8);
                if(optics>.001f){
                    float progress=now-scoutAt;
                    float yaw=17.1f*Sin(progress*1.861f+seed)+5.3f*Sin(progress*3.136f+seed);
                    float pitch=-3.55f+4.63f*Sin(seed+now*1.116f);
                    float scan=E(.327f,.824f,optics);
                    p.twist=Lerp(p.twist,yaw*.43f,scan);
                    p.lean=Lerp(p.lean,-3.04f,scan);
                    p.look=Lerp(p.look,yaw*.57f,scan);
                    p.nod=Lerp(p.nod,pitch-p.pitch,scan);
                    p.observe=optics;
                    return;
                }
            }
            // Start with an open palm and sweep it in the direction of the
            // next bound. Lower the elbow as the rifle comes back into use.
            bool go=gesture&&u>=0&&u<1.067f;
            if(go&&waveAt!=directAt){waveAt=directAt;points++;}
            liftLeft=MoveTowards(liftLeft,go?1:0,dt*(go?3.77f:4.13f));
            if(liftLeft<.001f)return;
            if(go)signalTime=u;
            // If interrupted, fade from the current hand pose instead of
            // jumping to the final pointing key on the next frame.
            if(!gesture&&u<1.067f)directAt=now-1.119f;
            float part=E(.311f,.842f,signalTime);
            float rise=Sin(PI*part);
            float amount=Ease(liftLeft)*(1-p.shoulder);
            if(go)waveSweep=MoveTowards(waveSweep,Clamp(V.SignedAngle(direction,team.line,V.up),-47,42),dt*154f);
            float sweep=waveSweep;
            Q along=Q.AngleAxis(sweep*part,V.up);
            p.lean+=3*amount;p.twist+=amount*(8-14*part);
            p.look=Lerp(p.look,-32+34*part+sweep*part,amount);
            p.brace=amount;p.openLeft=amount*.89f;
            p.leftGoal=along*V.Lerp(new V(-.352f,.636f,.197f),new V(-.186f,.345f,.474f),part)+new V(-.084f,.087f,.092f)*rise;
            p.leftFacing=along*Q.Euler(-72+63*part,7+10*rise,-14*part);
        }
    }
}
namespace AH16N {
    internal sealed partial class Rider {
        bool toolOffBelt;
        void Spyglass(ref Posture p,V pelvis,Q torso,Q skull){
            if(!kit.tool)return;
            float activity=p.observe;
            V home=new V(-.17f,.013f,.115f);
            if(activity<=0){
                if(toolOffBelt){kit.tool.SetLocalPositionAndRotation(home,Q.identity);toolOffBelt=false;}
                return;
            }
            toolOffBelt=true;
            float raise=Blend((activity-.34f)/.65f);
            float ease=Blend(activity/.402f);
            V goal=poseP[2]+skull*new V(.030f,.133f,.244f);
            V arc=new V(-.103f,.011f,.175f)*Sin(raise*PI);
            V center=V.Lerp(pelvis+torso*home,goal,raise)+arc;
            Q rot=Q.Slerp(torso,skull,raise)*Q.Euler(-24*Sin(raise*PI),0,0);
            Q back=Q.Inverse(torso);
            kit.tool.SetLocalPositionAndRotation(back*(center-pelvis),back*rot);
            p.brace=ease;p.openLeft=.156f*ease;
            p.leftGoal=center+rot*new V(-.075f,-.011f,-.017f);
            p.leftFacing=rot*Q.Euler(-22,83,-3);
        }
    }
}
