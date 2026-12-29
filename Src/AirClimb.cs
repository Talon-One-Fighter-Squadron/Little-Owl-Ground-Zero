using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal sealed partial class Person {
        V startHip,firstPlant,secondPlant;
        Q faceStart,bootA,bootB;
        float climbSpan;
        int leadKnee;
        const float RampEntryPace=1.085f/Deck.HeloWalkScale,RampLanding=.298f;
        internal void StartClimb(Deck deck,int place,V where){
            var t=deck.plane.transform;
            startHip=t.InverseTransformPoint(rig.Root.position);
            faceStart=Q.Inverse(t.rotation)*facing;
            firstPlant=t.InverseTransformPoint(new GlobalPosition(leftBoot.pos).ToLocalPosition());
            secondPlant=t.InverseTransformPoint(new GlobalPosition(rightBoot.pos).ToLocalPosition());
            bootA=Q.Inverse(t.rotation)*leftBoot.facing;
            bootB=Q.Inverse(t.rotation)*rightBoot.facing;
            leadKnee=swing==0?(firstPlant.z<secondPlant.z?-1:1):swing;
            climbSpan=.574f+Clamp01((deck.edge.y-where.y)/.61f)*.489f+.042f*Sin(seed);
            if(deck.cabin.HeloRamp){
                // The swinging ankle can already be well past its last
                // footprint. Start from the field pose, including toe roll.
                turnPose=priorDeck;
                if(Abs(turnPose.time-seed-Time.time)<.22f&&turnPose.footL.y<-.1f&&turnPose.footR.y<-.1f){
                    faceStart=Q.Inverse(t.rotation)*rig.Root.rotation;
                    bootA=faceStart*turnPose.rotL;bootB=faceStart*turnPose.rotR;
                    firstPlant=startHip+faceStart*(turnPose.footL-turnPose.shift)-bootA*V.up*.103f;
                    secondPlant=startHip+faceStart*(turnPose.footR-turnPose.shift)-bootB*V.up*.103f;
                }
                step=0;
                // A level lip can still require a long first stride.
                climbSpan=Max(climbSpan*.91f*Deck.HeloWalkScale,(deck.endZ+RampLanding-startHip.z)*.535f);
            }
            Retire();
            SetSeat(deck,place);
            rig.Root.SetParent(deck.transform,true);
            rig.InCabin();
            state=State.Climb;center=where;facing=faceStart;
            time=0;spoken=0;knee=0;lastPost=-100;
            advancing=regaining=false;way?.Clear();
            stepCheck=stepGap=checkWalk=0;
            transferFrame=Time.frameCount;
        }
        internal void ClimbAboard(float now,float dt){
            time+=dt;
            float u=Clamp01(time/climbSpan);
            float tall=E(.29f,.59f,on.edge.y-center.y);
            float load=E(.19f,.581f+.069f*tall,u),rise=E(.27f+.042f*tall,.87f+.03f*tall,u),brace=E(0,.39f,u)*(1-E(.4f,.96f,u));
            float x=on.cabin.PathX(slot);
            var end=on.Project(new V(x,0,on.endZ+RampLanding),out var slope);
            bool helo=on.cabin.HeloRamp;
            float height=WalkHeight(helo?RampEntryPace:1.16f,on.cabin==Cabin.Ibis?.25f:.058f);
            var target=end+V.up*height;
            var pos=V.Lerp(startHip,target,helo?Ease(u):.38f*u+.62f*E(.061f,1.07f,u));
            if(helo){
                // Match the approach and aisle velocities along the ramp.
                // Limit both tangents for a short step over a high edge.
                float run=Max(0,target.z-startHip.z);
                float enter=Min(run,pace*climbSpan),leave=Min(1.6f*run,RampEntryPace*climbSpan);
                pos.z+=u*(1-u)*((1-u)*enter-u*leave);
            }
            float dip=helo?Lerp(.048f,.104f,tall)*Smooth(.03f,.36f,.72f,u):.107f*Sin(PI*load);
            pos.y=Lerp(startHip.y,target.y,rise)-dip;
            pos.x+=leadKnee*.058f*Smooth(0,.47f,.92f,u);
            facing=Q.Slerp(faceStart,Q.identity,E(.01f,.64f,u));
            // SetDeck records each result in priorDeck. Blend from the
            // captured starting pose so brace and twist never accumulate.
            var p=helo?turnPose:priorDeck;p.time=now+seed;
            if(helo){
                p.stride*=1-E(0,.45f,u);
                p.motion=Lerp(p.motion,RampEntryPace*.59f,E(0,1,u));
            }
            p.trail=Lerp(p.trail,0,E(0,.65f,u));
            p.pitch=Lerp(p.pitch,7,E(0,.88f,u))+brace*13;
            p.nod=Lerp(p.nod,4,E(0,.72f,u))+brace*9;
            p.lean=Lerp(p.lean,0,u)+leadKnee*3.8f*brace;
            p.look=Lerp(p.look,2*Sin(seed+now),E(0,.87f,u));
            p.twist=Lerp(p.twist,0,u)+4*leadKnee*Sin(PI*2*u);
            for(int k=-1;k<=1;k+=2){
                bool lead=k==leadKnee;
                V origin=k<0?firstPlant:secondPlant;
                Q old=k<0?bootA:bootB;
                V to=on.Project(new V(x+k*.127f,0,on.endZ+(lead?.149f-.035f*tall:.469f)),out var level);
                float travel=lead?E(0,.421f-.057f*tall,u):E(.41f-.049f*tall,.993f,u);
                float lift=lead?E(0,.294f-.033f*tall,u):E(.408f-.049f*tall,.804f-.041f*tall,u);
                V boot=V.Lerp(origin,to,travel);
                boot.y=Lerp(origin.y,to.y,lift)+.131f*Sin(PI*travel);
                Q turn=Q.Slerp(old,level*Q.Euler(0,6*k,0),travel)*Q.Euler(10*Sin(PI*travel),0,0);
                V local=Q.Inverse(facing)*(boot+turn*V.up*.103f-pos);
                if(k<0){p.footL=local;p.rotL=Q.Inverse(facing)*turn;}
                else{p.footR=local;p.rotR=Q.Inverse(facing)*turn;}
            }
            Once(0,u>.385f,Noise.Deck1,.38f);
            Once(1,u>.465f,Noise.Cloth,.255f);
            Once(2,u>.954f,Noise.Deck2,.32f);
            SetDeck(ref p,pos,facing);
            if(u<1)return;
            center=end;SetBoots(center,facing,p);
            lastFoot=-leadKnee;
            pace=lastSpeed=helo?RampEntryPace:1.085f;
            if(helo){
                // WalkFeet applies the live slope on top of each heading.
                leftBoot.facing=Q.Inverse(leftBoot.roll)*leftBoot.facing;
                rightBoot.facing=Q.Inverse(rightBoot.roll)*rightBoot.facing;
            }
            turnPose=p;stowedGun=stowedStrap=0;reverse=false;
            float remainder=Clamp(time-climbSpan,0,dt);
            state=State.Board;time=0;
            if(helo&&remainder>.0001f)WalkIn(now,remainder);
        }
        static float Smooth(float a,float b,float c,float value)=>E(a,b,value)*(1-E(b,c,value));
    }
}
