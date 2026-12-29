using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    // An abort keeps all physical places and all the weight on the carrier.
    // The front of the returning file gets first use of its row. Late arrivals
    // stop one stride short until the outside shoulder has cleared the aisle.
    internal sealed partial class Deck {
        internal bool returning;
        internal void StandDown(){
            queued=0;
            stopped=false;
            returning=inTransit>0;
            Notify(returning?"Return to seats":"Drop cancelled");
        }
        internal void Stowed(Person p){
            seatedReady=false;
            supplies.Changed(p);
            inTransit=Max(0,inTransit-1);
            if(climbing>0){
                climbing--;p.team.origin=plane;
                if(p.team.recall==this&&p.team.Carrier){
                    p.team.recall=null;p.team.order=Instruction.Hold;
                }
            }
            if(inTransit!=0||reserved!=0)return;
            returning=false;
            Notify("Secured · "+aboard+" aboard");
        }
        internal float ReturnSpace(Person p){
            float headway=99;
            int lane=cabin.Lane(p.slot);
            foreach(var other in seats){
                if(other==null||other.on!=this||other==p||other.state==State.Seated||cabin.Lane(other.slot)!=lane)continue;
                float dz=other.center.z-p.center.z;
                if(dz<0||dz>headway)continue;
                if(other.state==State.Sit&&Abs(other.center.x-cabin.PathX(p.slot))>.48f&&other.time>.91f*RampTimeScale)continue;
                headway=dz;
            }
            return headway;
        }
    }
    internal sealed partial class Person {
        Q backYaw;
        V seatStart;
        Posture turnPose;
        float stowedGun,stowedStrap;
        bool reverse;
        internal void WalkIn(float now,float dt){
            if(state==State.Sit){StrapIn(now,dt);return;}
            if(state!=State.Board){
                // Anyone who has yet to step away from the bench can sit
                // straight back down. Don't push through the returning file.
                if(state==State.Rise){
                    if(on.streaming&&time<=.703f*RiseSeconds){
                        time=Max(0,time-dt);
                        ChangeSeat(now,time/RiseSeconds);
                        if(time<=0){
                            Once(4,true,(id&1)==0?Noise.Buckle0:Noise.Buckle1,.327f);
                            state=State.Seated;pace=lastSpeed=lastFoot=step=0;
                            swing=steps=0;stepping=waitBySeat=false;
                            on.Stowed(this);
                        }
                        return;
                    }
                    OnDeck(now,dt,true,1.8f);
                    if(state==State.Rise)return;
                }
                turnPose=priorDeck;
                stowedGun=turnPose.secure;stowedStrap=turnPose.straps;
                if(stepping){
                    SetBoots(center,facing,turnPose);
                    stepping=false;
                }
                reverse=V.Dot(facing*V.forward,V.back)>.5f;
                pace=Min(pace,1.23f);
                state=State.Board;time=0;
            }
            time+=dt;
            float ahead=on.ReturnSpace(this);
            float remaining=rest.z-center.z;
            int side=on.cabin.Toward(slot);
            float deep=Min(.628f,Abs(rest.x-on.cabin.PathX(slot)));
            float slotX=rest.x+deep*side;
            float lane=on.cabin.PathX(slot);
            var target=new V(Lerp(lane,slotX,E(2.04f,.84f,remaining)),0,rest.z-.132f);
            var delta=Flat(target-center);
            V travel=delta.normalized;
            float heading=V.Dot(facing*V.forward,travel);
            Q next=Q.identity;
            if(delta.sqrMagnitude>.014f&&travel.z>.45f)next=Q.Slerp(Q.identity,Q.LookRotation(travel),E(.38f,1.72f,remaining));
            float steer=E(.016f,.269f,time);
            if(reverse&&time<.23f)next=facing*Q.Euler(0,66*on.cabin.Toward(slot),0);
            facing=Q.RotateTowards(facing,next,dt*191*steer);
            float scale=on.RampTimeScale;
            float want=Min((on.walkOut?(on.cabin.HeloRamp?1.76f:1.39f):1.55f)+.06f*Sin(seed),delta.magnitude*3.41f)*E(.79f,1.38f,ahead)/scale;
            if(heading<.426f&&time<1.07f)want=0;
            pace=MoveTowards(pace,want,dt*(pace>want?5.4f:3.9f)/(scale*scale));
            float stepLength=Min(Max(0,ahead-.795f),pace*dt);
            if(heading>.42f||time>=1.07f)center+=travel*Min(stepLength,delta.magnitude);
            else if(reverse)center.z=Max(on.endZ+.084f,center.z-stepLength*.346f);
            center=on.PelvisPath(center);
            float h=WalkHeight(pace,Lerp(on.cabin==Cabin.Ibis?.25f:.058f,.31f,E(.89f,.16f,remaining)));
            var q=new Posture{time=now+seed,pitch=7f,lean=1.4f*Sin(seed+1.87f*now),
                look=Clamp(remaining*8,-23,34)*Sin(time*2.3f),nod=4+2*Sin(seed+now*.86f),
                secure=stowedGun*(1-E(.56f,1.39f,time)),straps=stowedStrap*(1-E(.22f,.85f,time))};
            WalkFeet(ref q,center,facing,travel,dt,pace,ref h);
            float join=E(0,.31f,time);
            q.waist=turnPose.waist*(1-join); q.advance=turnPose.advance*(1-join);
            q.pitch=Lerp(turnPose.pitch,q.pitch,join);
            q.twist=Lerp(turnPose.twist,q.twist,join);
            q.lean=Lerp(turnPose.lean,q.lean,join);
            q.look=Lerp(turnPose.look,q.look,join);
            q.nod=Lerp(turnPose.nod,q.nod,join);
            SetDeck(ref q,center+V.up*h,facing);
            if(delta.sqrMagnitude<.026f&&ahead>.81f&&time>.28f){
                seatStart=center+V.up*h;
                backYaw=facing;
                turnPose=q;
                time=0;state=State.Sit;spoken=0;
            }
        }
        void StrapIn(float now,float dt){
            time+=dt;
            float u=Clamp01(time/((1.61f+.096f*Sin(seed))*on.RampTimeScale));
            float turn=E(.008f,.461f,u);
            float stepIn=E(.075f,.625f,u);
            float down=E(.455f,.804f,u);
            float settle=E(.76f,1,u);
            float lean=E(.244f,.534f,u)*(1-E(.612f,.91f,u));
            Q turnFrom=backYaw;
            facing=Q.Slerp(turnFrom,restYaw,turn);
            V goal=rest+V.up*.54f;
            // Begin with a curving step. Drop weight onto the cushion only
            // once the pelvis has travelled back over the seat pan.
            center=V.Lerp(seatStart,goal,stepIn*.837f+.163f*down);
            center.z=Lerp(seatStart.z,goal.z,E(0,.378f,u));
            float height=Lerp(seatStart.y,goal.y,down)-.039f*Sin(PI*turn)-.023f*Sin(PI*settle);
            center.y=rest.y;
            V hip=center;
            hip.y=height;
            var q=SeatedPose(now,on.sway);
            q.pitch=Lerp(turnPose.pitch,q.pitch,stepIn)+lean*21;
            q.nod=Lerp(turnPose.nod,q.nod,stepIn)+14*Sin(u*PI);
            q.lean=Lerp(turnPose.lean,q.lean,stepIn)+Sin(PI*stepIn)*on.cabin.Toward(slot)*5;
            q.look=Lerp(turnPose.look,q.look,stepIn)-19*lean*on.cabin.Toward(slot);
            q.twist=Lerp(turnPose.twist,q.twist,stepIn);
            q.stride=turnPose.stride*(1-E(0,.195f,u));
            q.secure=turnPose.secure*(1-stepIn);q.straps=turnPose.straps*(1-turn);
            q.seat=down*.764f+.236f*E(.811f,.957f,u);
            q.release=E(.737f,.821f,u)*(1-E(.91f,.989f,u));
            q.rightGoal=new V(.026f,.068f,.212f);
            q.rightFacing=Q.Euler(43,-17,-22);
            q.brace=E(.463f,.611f,u)*(1-E(.727f,.824f,u));
            q.leftGoal=Q.Inverse(facing)*(rest+restYaw*new V(-.195f,.516f,.22f)-hip);
            q.leftFacing=Q.Inverse(facing)*restYaw*Q.Euler(61,13,0);
            for(int k=-1;k<=1;k+=2){
                bool first=k==-on.cabin.Toward(slot);
                V boot=seatStart+turnFrom*(k<0?turnPose.footL:turnPose.footR);
                V finish=goal+restYaw*(k<0?q.footL:q.footR);
                Q bootQ=turnFrom*(k<0?turnPose.rotL:turnPose.rotR);
                Q finishQ=restYaw*(k<0?q.rotL:q.rotR);
                float move=first?E(.012f,.304f,u):E(.192f,.513f,u);
                V at=V.Lerp(boot,finish,move)+V.up*(.096f*Sin(PI*move));
                V ankle=Q.Inverse(facing)*(at-hip);
                Q rot=Q.Inverse(facing)*Q.Slerp(bootQ,finishQ,move);
                if(k<0){q.footL=ankle;q.rotL=rot;}else{q.footR=ankle;q.rotR=rot;}
            }
            Once(1,u>.311f,Noise.Deck2,.279f);
            Once(2,u>.517f,Noise.Deck1,.256f);
            Once(3,u>.664f,Noise.Cloth,.238f);
            Once(4,u>.864f,(id&1)==0?Noise.Buckle0:Noise.Buckle1,.327f);
            SetDeck(ref q,hip,facing);
            if(u>=1){
                state=State.Seated;time=pace=lastSpeed=lastFoot=step=0;
                swing=steps=0;stepping=false;
                on.Stowed(this);
            }
        }
    }
}
