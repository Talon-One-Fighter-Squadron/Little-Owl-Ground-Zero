using UnityEngine;
using Q=UnityEngine.Quaternion;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;
using static AH16N.Airborne.Person;

namespace AH16N.Airborne {
    internal sealed partial class Gear {
        // The rig palette has two animated part slots. The Condor uses them
        // for separate left and right drums, in place of a box and a lid.
        internal static readonly V PortDrum=new V(-.159f,.184f,.177f);
        internal static readonly V StarboardDrum=new V(-.001f,.184f,.177f);
        internal static readonly V DrumHome=new V(0,.062f,.137f);
        internal static readonly V DrumPin=new V(0,.148f,.137f);
        internal string SecondKey=>job==Job.Cannon?"CondorMag":"Feed";
        internal V SecondHome=>job==Job.Cannon?StarboardDrum:new V(0,.148f,.193f);
        internal V Barrel(int shot)=>job==Job.Cannon?muzzle+V.right*((shot&1)==0?.079f:-.079f):muzzle;

        // Hold both handles until the first drum unlatches. The operator
        // swaps the port side, the loader follows on the starboard side.
        internal static float Twin(float t,bool right,Transform part,V grip,out V palm,out Q hand){
            float phase=right?E(.514f,.574f,t)-E(.802f,.88f,t):E(.136f,.206f,t)-E(.425f,.511f,t);
            float up=right?E(.511f,.575f,t)-E(.729f,.802f,t):E(.143f,.206f,t)-E(.366f,.425f,t);
            float outboard=right?E(.56f,.65f,t)-E(.66f,.745f,t):E(.192f,.28f,t)-E(.30f,.381f,t);
            float side=right?1:-1;
            V socket=(right?StarboardDrum:PortDrum)+new V(side*(.018f*up+.295f*outboard),
                .119f*up-.346f*outboard+.037f*Sin(PI*outboard),-.019f*up-.116f*outboard);
            Q rot=Q.Euler(-8*up+27*outboard,side*27*outboard,-side*(6*up+23*outboard));
            part.SetLocalPositionAndRotation(socket,rot);
            float grasp=right?E(.45f,.513f,t)-E(.825f,.941f,t):E(.014f,.128f,t)-E(.449f,.585f,t);
            palm=V.Lerp(grip,socket+rot*new V(0,.004f,-.085f),grasp)+
                 new V(.061f*side,.021f,-.049f)*Sin(grasp*PI);
            hand=Q.Slerp(Q.identity,rot*Q.Euler(-8,-11*side,4*side),grasp);
            return Clamp01(.65f*Sin(grasp*PI)+.23f*phase+.22f*outboard);
        }

        internal static V Chamber(int k)=>Q.AngleAxis(k*60,V.forward)*new V(0,.045f,-.057f);
        // Swing around the top of the frame, then index around the cylinder's
        // own centre. Only the first-person rig needs individual brass bases.
        internal static float Cylinder(float t,int count,V grip,Transform cylinder,Transform arm,Transform[] rounds,
            out V palm,out Q wrist,out float contact){
            float swing=E(.095f,.224f,t)-E(.747f,.85f,t);
            Q hinge=Q.AngleAxis(-72*swing,V.forward);
            V socket=DrumPin+hinge*(DrumHome-DrumPin);
            count=Clamp(count,1,6);
            float sequence=Clamp01((t-.255f)/.486f)*count;
            int index=Min(count-1,(int)sequence);
            float f=sequence-index;
            float advance=index+E(.78f,1,f);
            float spin=90*E(.105f,.237f,t)-60*advance;
            // Leave the indexed chamber in battery without reversing the cylinder.
            spin+=30*E(.746f,.845f,t);
            Q rot=Q.AngleAxis(spin,V.forward);
            cylinder.SetLocalPositionAndRotation(socket,rot);
            if(arm)arm.localRotation=hinge;
            V seat=socket+new V(-.045f,0,-.057f);
            V pocket=new V(-.149f,-.127f,-.080f);
            float offer=E(.014f,.527f,f)-E(.80f,1,f);
            float press=E(.519f,.781f,f)-E(.781f,.893f,f);
            float away=Sin(PI*offer);
            V round=V.Lerp(pocket,seat-V.forward*.101f,offer)+new V(-.055f*away,.008f*away,.101f*press);
            Q angle=Q.Euler(-34*(1-offer),18*(1-offer),0);
            if(rounds!=null){
                Q inv=Q.Inverse(rot);
                for(int k=0;k<6;k++){
                    var piece=rounds[k];
                    bool old=k<count&&t<.255f;
                    bool live=k>=count||k<index||k==index&&f>=.781f;
                    bool offered=k==index&&t>=.255f&&f<.781f;
                    AirObjects.Set(piece,live||old||offered);
                    // Empty brass peels off the ejector and falls clear.
                    if(old){
                        float slip=E(.180f,.221f,t);
                        float drop=Max(0,t-.203f)*17;
                        V drift=new V(-.055f*drop,-.53f*drop*drop,-.088f*slip-.093f*drop);
                        piece.localScale=new V(1,1,.54f);
                        piece.SetLocalPositionAndRotation(Chamber(k)+inv*drift,Q.Euler(100*drop,35*drop,0));
                        continue;
                    }
                    piece.localScale=V.one;
                    if(offered)piece.SetLocalPositionAndRotation(inv*(round-socket),inv*angle);
                    else if(live)piece.SetLocalPositionAndRotation(Chamber(k),Q.identity);
                }
            }
            float reach=E(.008f,.090f,t),travel=E(.095f,.173f,t);
            float pickup=E(.174f,.255f,t)-E(.741f,.791f,t);
            float back=E(.853f,.985f,t);
            V latch=new V(-.022f,.088f,.046f);
            V edge=socket+new V(-.066f,-.023f,-.014f);
            V tab=V.Lerp(latch,edge,travel);
            palm=V.Lerp(grip,tab,reach)+new V(-.076f,-.009f,.013f)*Sin(PI*reach);
            V glove=round+angle*new V(-.017f,-.008f,.011f)-V.forward*(.022f*press);
            palm=V.Lerp(palm,glove,pickup)+V.left*(.038f*Sin(PI*pickup));
            palm=V.Lerp(palm,grip,back)+new V(-.057f,-.032f,-.009f)*Sin(PI*back);
            wrist=Q.Slerp(Q.identity,Q.Euler(9,-12,22+13*travel),reach);
            wrist=Q.Slerp(wrist,angle*Q.Euler(24,29,58-17*press),pickup);
            wrist=Q.Slerp(wrist,Q.identity,back);
            contact=1-E(.01f,.071f,t)+E(.89f,.984f,t);
            return Clamp01(.44f*Sin(PI*reach)+.31f*pickup+.15f*offer+.42f*Sin(PI*back));
        }
        void RoundExchange(ref Posture p,V gun,Q rot,float t){
            V palm;Q hand;
            AirObjects.Set(mag,true);
            if(job==Job.Cannon){
                p.openLeft=Twin(t,false,mag,grip,out palm,out hand);
                float opened=Twin(t,true,cover,V.zero,out V other,out Q turn);
                if(!p.exchange.partner){
                    p.openRight=opened;p.release=1;p.rightGoal=gun+rot*other;p.rightFacing=rot*turn;
                }
            }else{
                p.openLeft=Cylinder(t,p.exchange.replenish,grip,mag,null,null,out palm,out hand,out _);
            }
            p.brace=1;p.leftGoal=gun+rot*palm;p.leftFacing=rot*hand;
        }
    }
    internal static partial class FieldControl {
        internal static bool LoaderHandle(Person p,out V at){
            at=default;
            return local==p&&view!=null&&view.LoaderHandle(out at);
        }
    }
    internal sealed partial class FieldArms {
        internal bool LoaderHandle(out V at){
            at=default;
            if(active!=HandItem.Weapon||!cover||!cover.gameObject.activeInHierarchy||loadTime<=0)return false;
            at=cover.TransformPoint(new V(.012f,.004f,-.083f));
            return true;
        }
        int loadCount=1;
        int priorRounds=-1;
        Transform swingArm;
        Transform[] shells;
        float indexAt=-1;
        void FitCylinder(Transform gun){
            swingArm=AirObjects.FirstPerson("CloveArm",gun);
            swingArm.localPosition=Gear.DrumPin;
            shells=new Transform[6];
            for(int i=0;i<shells.Length;i++){
                shells[i]=AirObjects.FirstPerson("CloveShell",mag);
                shells[i].localPosition=Gear.Chamber(i);
            }
        }
        void CloseCylinder(bool shot,float now){
            if(handled){
                swingArm.localRotation=Q.identity;
                mag.localPosition=Gear.DrumHome;
                for(int i=0;i<shells.Length;i++){
                    shells[i].localScale=V.one;
                    shells[i].SetLocalPositionAndRotation(Gear.Chamber(i),Q.identity);
                    AirObjects.Set(shells[i],true);
                }
            }
            if(shot)indexAt=now;
            float elapsed=now-indexAt;
            if(handled||elapsed<.24f)mag.localRotation=Q.AngleAxis(60*(1-Smooth(.028f,.162f,elapsed)),V.forward);
            else if(indexAt>=0){mag.localRotation=Q.identity;indexAt=-1;}
        }
    }
}
