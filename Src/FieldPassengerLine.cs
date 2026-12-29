using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace AH16N.Airborne {
    internal static partial class FieldPassenger {
        static FieldArms ropeArms;
        static float ropeLean,ropeTime,ropeFoot,ropeLoad,ropeLastY;
        // Use the rider's movement relative to the aircraft so the response
        // survives an origin shift and never changes the simulated descent.
        static void RopeMotion(bool line,float y,float dt){
            if(!line){
                ropeTime=ropeFoot=0;
                ropeLoad=MoveTowards(ropeLoad,0,dt*5);
                return;
            }
            if(ropeTime==0){ropeLastY=y;ropeLoad=0;}
            float rate=Clamp01((ropeLastY-y)/Max(.001f,dt*5.3f));
            ropeLastY=y;
            ropeTime+=dt;
            ropeLoad=Lerp(ropeLoad,rate,1-Exp(-dt*8));
            if(viewer.state==State.LineClear)ropeFoot+=dt;
        }
        static void PresentRope(bool line){
            if(!line){ropeArms?.Dispose();ropeArms=null;return;}
            if(ropeArms==null){
                StowAA();
                ropeArms=new FieldArms(viewer,true,true);
            }
            ropeArms.Slide(viewer.rig,viewer.state==State.Seated,ropeTime,ropeLoad,ropeFoot);
        }
        static void StowRope(){
            ropeArms?.Dispose();ropeArms=null;ropeLean=ropeTime=ropeFoot=ropeLoad=0;
        }
    }
    internal sealed partial class FieldArms {
        struct RopeContact {
            internal V at;
            internal Q turn;
        }
        RopeContact ropeHigh,ropeLow;
        // Follow the actual two hand contacts in rider space. The camera can
        // still turn freely without dragging either glove across the line.
        internal void Slide(Rider rider,bool bench,float elapsed,float speed,float landed){
            var hip=rider.Root;
            root.SetPositionAndRotation(hip.position,hip.rotation);
            root.localScale=V.one*hip.lossyScale.x;
            for(int side=-1;side<=1;side+=2){
                bool port=side<0;
                var glove=port?left:right;var arm=port?armL:armR;
                // The high hand takes the strain first. The lower hand
                // feeds the rope and rolls inward to arrest the slide.
                float reach=port?Smooth(0,.221f,elapsed):Smooth(.077f,.351f,elapsed);
                float brake=bench?rider.lastPose.brake:landed>0?1:Smooth(.64f,1.17f,elapsed)*(1-speed);
                float letGo=bench?Smooth(port?.92f:.76f,1,brake):Smooth(port?.171f:.062f,port?.448f:.342f,landed);
                float held=reach*(1-letGo);
                float arc=4*held*(1-held);
                Q contact=Q.Euler(port?-6:-4,port?23:-21,port?-12:14);
                V palm=new V(.032f*side,-.010f,-.061f);
                V grip=bench?(port?rider.lastPose.hi:rider.lastPose.lo):rider.AirBone(port?6:12)-contact*palm;
                // The physical rig already slides its contacts independently
                // along the cord. Rotate around them, never around a fixed wrist.
                float flex=Clamp((grip.y-(port?.742f:.53f))*100,-5,5)*speed;
                Q turn=contact*Q.Euler(17*(1-held)+flex-(port?3:9)*brake,
                    -side*(12*arc+5*speed),side*(17*arc+flex-(port?4:11)*brake));
                V offset=turn*palm;
                V elbow=new V(side*(.278f+.046f*arc+.025f*brake),
                    .268f+(port?.043f:-.019f)*held-.027f*brake,-.079f+.037f*arc);
                grip=V.Lerp(new V(.231f*side,.205f,.405f),grip,held)
                    +new V(.036f*side,.045f,.064f)*arc;
                if(!bench){
                    // At touchdown the body rig changes to a stepping pose. Continue
                    // from the last two rope contacts instead of following its wrists.
                    ref RopeContact hold=ref (port?ref ropeHigh:ref ropeLow);
                    if(landed<=0||hold.at==V.zero){
                        hold.at=grip;hold.turn=turn;
                    }
                    if(landed>0){
                        // Release the brake hand first, then let the high hand slide
                        // down and peel away. Both cuffs tuck back before the weapon rises.
                        float age=Max(0,landed-(port?.053f:0));
                        float unroll=Smooth(0,.124f,age);
                        float peel=Smooth(.014f,.236f,age);
                        float tuck=Smooth(.124f,.388f,age);
                        float spread=4*peel*(1-peel);
                        V aside=new V(side*(port?.197f:.181f),port?.387f:.311f,port?.335f:.295f);
                        grip=V.Lerp(hold.at,aside,peel)+new V(side*.027f,-.029f,.024f)*spread;
                        grip=V.Lerp(grip,new V(side*.232f,.144f,.026f),tuck);
                        turn=Q.Slerp(hold.turn,Q.Euler(35,-side*27,side*41),peel);
                        turn=Q.Slerp(turn,Q.Euler(65,-side*16,side*15),tuck);
                        elbow=V.Lerp(elbow,new V(side*.344f,.213f,-.115f),peel);
                        elbow=V.Lerp(elbow,new V(side*.259f,.18f,-.189f),tuck);
                        offset=turn*palm;
                        float open=unroll*(port?.85f:.75f)*(1-.65f*tuck);
                        (port?fingers:triggerHand).Flex(Round(open*32)/32);
                    }
                }
                V wrist=grip+offset;
                V span=wrist-elbow;
                glove.SetLocalPositionAndRotation(grip,turn);
                arm.SetLocalPositionAndRotation(wrist,Q.LookRotation(span.sqrMagnitude>.0001f?span:V.forward,V.up));
                arm.localScale=new V(1,1,Max(span.magnitude,.235f));
            }
        }
    }
}
