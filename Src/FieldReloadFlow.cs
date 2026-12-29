using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
namespace AH16N.Airborne {
    internal sealed partial class FieldArms {
        StingerArt.Fold tubeFold;
        float spentAt=-10,previousTubePhase=1;
        // The hand follows the actual launcher sockets. Exchange the prop
        // below frame, keeping a single rig even during a quick item swap.
        float ExchangeTube(Transform item,bool aa,float until,int count,float now,ref V at,ref Q turn){
            if(count==0){
                float rest=Smooth(.06f,.64f,now-spentAt);
                at+=new V(.025f,-.114f,.043f)*rest;
                turn*=Q.Euler(13*rest,-9*rest,12*rest);
            }
            float t=until>now?Clamp01(1-(until-now)/Person.TubeCycle(who.launcher)):1;
            if(t==1&&previousTubePhase==1)return 0;
            float peel=Smooth(.013f,.17f,t)-Smooth(.24f,.408f,t);
            float away=Smooth(.105f,.353f,t)-Smooth(.53f,.878f,t);
            float catchUp=Smooth(.395f,.69f,t)-Smooth(.69f,.961f,t);
            float seat=Smooth(.761f,.864f,t)-Smooth(.864f,.996f,t);
            float open=Smooth(.17f,.39f,t)-Smooth(.651f,.844f,t);
            float guide=aa?Smooth(.088f,.277f,t)-Smooth(.669f,.823f,t):0;
            if(aa){
                at+=new V(.027f,-.018f,.054f)*peel+new V(.124f,-.591f,.083f)*away
                    +new V(-.046f,.033f,.082f)*catchUp+new V(-.018f,.016f,-.012f)*seat;
                turn*=Q.Euler(-6*peel+24*away-7*catchUp-2*seat,
                    -11*peel+18*away-5*catchUp,22*peel+13*away-17*catchUp+3*seat);
                tubeFold?.Set(1-open);
                fingers.Flex(.81f*guide);
            }else{
                at+=new V(-.033f,-.022f,.071f)*peel+new V(.068f,-.716f,.062f)*away
                    +new V(.058f,.021f,.072f)*catchUp+new V(-.012f,.013f,-.009f)*seat;
                turn*=Q.Euler(-3*peel+27*away-4*catchUp-2*seat,
                    -9*peel+8*away-6*catchUp,-16*peel-7*away+14*catchUp-3*seat);
                JavelinArt.SetCover(item,1-open);
            }
            if(t>previousTubePhase&&t-previousTubePhase<.09f&&Flight.action){
                var cue=t>=.814f&&previousTubePhase<.814f?Noise.Seat:
                    t>=.55f&&previousTubePhase<.55f?Noise.Handle:Noise.Sling;
                if(cue!=Noise.Sling||t>=.216f&&previousTubePhase<.216f)
                    Flight.action.sound?.Cue(cue,null,root.position,.21f,12,who.id,true);
            }
            previousTubePhase=t;
            return guide;
        }
        void HeronShoulder(float t,float pull,float seat,float sway,out V at,out Q tilt){
            float curl=Smooth(.115f,.425f,t)-Smooth(.46f,.818f,t);
            float meet=Smooth(.46f,.651f,t)-Smooth(.651f,.795f,t);
            float close=dryReload?Smooth(.66f,.832f,t):0;
            float push=dryReload?Smooth(.818f,.897f,t)-Smooth(.897f,.975f,t):0;
            at=new V(.114f+.019f*sway-.021f*curl+.012f*meet-.104f*close,
                -.142f+.019f*seat-.014f*pull+.014f*curl-.009f*meet+.014f*close-.008f*push,
                .348f+.028f*curl-.015f*sway+.017f*meet-.014f*seat+.030f*push);
            tilt=Q.Euler(-18-4*curl-3.1f*seat+2.3f*pull+8*close+2*push,
                -20+5*curl-3.2f*sway+17*close,-32-8*curl+6*sway-5*meet+3*seat+39*close-3*push);
        }
        void HeronExchange(V at,Q turn,float t,ref V grip,ref Q support){
            // Withdraw straight until the box clears. The elbow then swings
            // outside the stock and takes a different path back to the well.
            float drop=Smooth(.204f,.311f,t)-Smooth(.62f,.732f,t);
            float side=Smooth(.26f,.479f,t)-Smooth(.486f,.675f,t);
            float fresh=Smooth(.371f,.566f,t);
            float arc=Sin(PI*side);
            Q inv=Q.Inverse(turn);
            V pocket=new V(-.162f-.102f*fresh,-.447f-.039f*Sin(PI*fresh),.252f+.057f*fresh);
            V socket=V.Lerp(kit.feed+new V(-.003f,-.121f,.003f)*drop,inv*(pocket-at),side)
                +inv*new V(-.067f-.036f*fresh,.016f,.057f*fresh-.021f)*arc;
            Q box=Q.Slerp(Q.identity,inv*Q.Euler(-21+24*fresh,-23+18*fresh,31-23*fresh),side);
            bool show=t<.454f||t>=.502f;
            AirObjects.Set(mag,show);
            if(show)mag.SetLocalPositionAndRotation(socket,box);
            float carry=Smooth(.008f,.196f,t)-Smooth(.736f,dryReload?.895f:.952f,t);
            float open=Sin(PI*carry);
            float give=Smooth(.712f,.738f,t)-Smooth(.738f,.806f,t);
            grip=V.Lerp(grip,socket+box*new V(-.013f,-.019f,.004f),carry)
                +new V(-.079f,-.013f-.022f*fresh,-.017f)*open+V.down*(.006f*give);
            support=turn*Q.Slerp(Gear.HeronPalm,box*Q.Euler(4+3*give,-8,7),carry)
                *Q.Euler(-13*open,-17*open,11*open);
            fingers.Flex(.16f*carry+.79f*open+.49f*Sin(PI*fresh));
        }
    }
}
