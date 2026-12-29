using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal sealed partial class Person {
        float patientAt,nextBreath;
        // Support is probed in short steps. Carry the remaining displacement
        // into the next sample so the pack and hands glide between them.
        V towOffset;
        Q towTurn;
        float towEnd,towSpan,shoulderLift;
        float TowRemaining(float now)=>towEnd>now?Clamp01((towEnd-now)/towSpan):0;
        void CatchTow(V floor,Q turn,float now){
            float left=TowRemaining(now);
            V old=point+towOffset*left;
            towTurn=left>0?Q.Slerp(facing,towTurn,left):facing;
            towOffset=old-floor;
            towSpan=Clamp(Max(towOffset.magnitude/2.1f,Q.Angle(towTurn,turn)/220f),.073f,.17f);
            towEnd=now+towSpan;
        }
        internal bool EvacWalking=>injury!=null&&injury.evacStep&&state==State.Field&&(medical&Triage.Sling)==0;
        float leftPad,rightPad,legReach,patientPadAt;
        void SetPatientFeet(float now){
            legReach=.724f;
            var start=point+V.up*.22f;
            if(Physics.SphereCast(start,.151f,direction,out var hit,.855f,
               PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore))
                legReach=Clamp(hit.distance-.09f,.32f,.724f);
            AlignPatientFeet(false);
            patientPadAt=now+.19f;
        }
        static float DragPad(V ankle,V foot,V center,Q roll,Q back,out V normal){
            // PullTo already resolved the support at each hip after turning.
            // Extend that plane to the seated contact until the next probe.
            normal=back*(roll*V.up);
            return normal.y>.77f?V.Dot(normal,back*(foot-center)-ankle)/normal.y:0;
        }
        void AlignPatientFeet(bool dragging){
            var here=point;var back=Q.Inverse(facing);
            float Pad(in Sole support,V offset,Q angle,float depth,out Q boot,out float rise){
                V n;float ground;
                if(dragging){
                    ground=DragPad(offset,support.pos,boots.AsVector3(),support.roll,back,out n);
                }else if(Transport.Support(here+facing*offset+V.up*.4f,.85f,out var pad,out var up)){
                    ground=pad.y-here.y;n=back*up;
                }else{ground=0;n=V.up;}
                if(Abs(ground)>=.27f||n.y<=.77f){ground=0;n=V.up;}
                boot=Q.FromToRotation(V.up,n)*angle;
                rise=depth/n.y;
                return ground;
            }
            // The extended leg rests on the back of the heel. The bent
            // leg bears weight on the full sole. Its local up also carries
            // the support normal to remote launcher poses.
            var c=injury;
            leftPad=Pad(in leftBoot,new V(-.236f,0,legReach),Q.Euler(-54,-21,4),.139f,out c.seatedLeft,out c.heelRise);
            rightPad=Pad(in rightBoot,new V(.131f,0,legReach*.695f),Q.Euler(0,11,0),Rider.PatientSole,out c.seatedRight,out c.soleRise);
        }
        internal void BeginCollapse(float now){
            rig.FlushVisual();
            patientAt=now;nextBreath=0;towEnd=shoulderLift=0;
            SetPatientFeet(now);
            stancePlan=FiringPose.Kneel;
        }
        internal void FinishCare(){
            stancePlan=FiringPose.Free;
            managedKnee=true;
            nextBreath=0;advancing=false;meeting=boots;
            gripFire=Time.time+2;
        }
        void PatientStep(float now,float dt){
            var c=injury;
            if(c.basket){
                c.basket.PlacePatient(this,now);
                return;
            }
            // Complete an already open magazine transfer once, never fire,
            // and keep the same magazine array through every later transfer.
            if(stores.changing)stores.Tick(this,dt);
            bool leaveRamp=c.transported&&!movedClear&&time<3.4f&&Flat(meeting-boots).sqrMagnitude>.13f;
            bool walking=FieldMedical.Stable(this)&&(ride||van!=null||leaveRamp);
            if(walking){
                // The normal ground queue, tickets, door, and seat joints
                // handle the rest. The wounded can only move under a ticket
                // or to clear the exit, never as an independent combatant.
                if(!c.evacStep){c.evacStep=true;LeavePost();nextBreath=0;checkWalk=0;}
                FieldStep(now,dt);
                PoseWalk(now,dt,.31f+.047f*Sin(now*5.3f+seed),0);
                SyncBody(point+V.up*.645f);
                return;
            }
            if(c.evacStep){c.evacStep=false;BeginCollapse(now);}
            fear=Max(0,fear-.235f*dt);
            bool pulling=c.helper!=null&&c.drag;
            // Once settled, a still casualty only needs a breathing pose,
            // with the normal renderer frustum and detail checks retained.
            float weight=pulling?Ease(c.grip):0;
            shoulderLift=MoveTowards(shoulderLift,weight,dt*4.5f);
            if(!pulling&&shoulderLift<=0&&now>=towEnd&&now<nextBreath)return;
            bool settled=now>patientAt+1.7f&&pace<.02f&&knee>=.998f;
            nextBreath=settled&&!pulling&&shoulderLift<=0&&now>=towEnd?now+(rig.RemoteWalk?.16f:.041f):0;
            if(pace>0)Advance(V.zero,0,dt);
            meeting=boots;advancing=false;
            if(pulling?now>=patientPadAt:c.dragged)SetPatientFeet(now);
            c.dragged=pulling;
            stancePlan=FiringPose.Kneel;
            PoseWalk(now,dt,.71f,0);
            SyncBody(point+V.up*.645f);
        }
        void InjuredPose(ref Posture p,float now,ref float h){
            bool walking=injury.evacStep;
            if(walking){
                // Keep the other hand available for a step, handle, or rail.
                p.release=.94f;p.secure=.82f;p.rightGoal=new V(-.056f,.194f,.213f);
                p.rightFacing=Q.Euler(0,-88,-138);
                p.twist-=9;p.nod+=12;p.lean+=6f+2*Sin(5.3f*now+seed);
                return;
            }
            float age=now-patientAt;
            // The upper body recoils first. The support side folds under the
            // hips, then the free boot slides out while the palm takes weight.
            float u=E(.045f,.59f,age);
            float down=E(.235f,.86f,age)*E(.08f,.77f,knee);
            float plant=down,left=down,right=down,flinch=0,buckle=0,catchHip=0;
            if(age<1.17f){
                flinch=E(0,.095f,age)*(1-E(.095f,.31f,age));
                buckle=E(.10f,.34f,age)*(1-E(.36f,.77f,age));
                catchHip=E(.54f,.79f,age)*(1-E(.79f,1.17f,age));
                plant=E(.16f,.715f,age)*E(.04f,.68f,knee);
                left=E(.205f,.893f,age)*E(.11f,.83f,knee);
                right=E(.375f,1.02f,age)*E(.13f,.84f,knee);
                p.shift+=new V(-.081f*buckle-.034f*catchHip,0,-.024f*flinch-.069f*buckle);
            }
            bool stable=FieldMedical.Stable(this);
            float breath=Sin(now*(stable?2.74f:3.61f)+seed);
            float held=shoulderLift;
            float slump=stable?.68f:1;
            float sway=Sin(now*.91f+seed);
            p.look=Lerp(p.look,14*Sin(seed)+9*sway+6*held,u);
            p.nod=Lerp(p.nod,28*slump+breath*1.65f+2*sway,u)-6*flinch+4*buckle;
            p.pitch=Lerp(Lerp(p.pitch,25f,u),-8f+breath*slump*1.78f-held*7,down)-7*flinch+11*buckle-5*catchHip;
            p.twist=Lerp(p.twist,8-4*held+1.8f*sway,u)-9*flinch+8*buckle;
            p.lean=Lerp(p.lean,12+3.1f*slump+breath*.74f-held*12,u)+6*buckle+3*catchHip;
            // The left palm bears the weight. The free hand stays pressed
            // against the side of the vest as the shoulders rise and fall.
            p.brace=E(.12f,.49f,age);
            p.release=E(.05f,.385f,age);
            p.secure=E(.09f,.665f,age);
            p.leftGoal=V.Lerp(new V(-.25f,.081f,.15f),new V(-.389f,-.115f,-.133f),plant);
            p.leftGoal.x-=.047f*buckle;
            p.leftFacing=Q.Euler(9,22,91);
            p.rightGoal=Q.Euler(p.pitch,p.twist,p.lean)*new V(-.025f,.236f,.208f);
            p.rightFacing=Q.Euler(17,-83,-36);
            p.openLeft=.81f*u;p.openRight=.32f*u;
            float old=h;
            h=Lerp(old,.185f+.029f*held,down)-.048f*buckle-.013f*catchHip;
            p.leftGoal.y=Lerp(p.leftGoal.y,.07f-h,plant);
            p.footL.y+=old-h;p.footR.y+=old-h;
            p.footL=V.Lerp(p.footL,new V(-.236f,leftPad+injury.heelRise-h,legReach),left);
            p.footR=V.Lerp(p.footR,new V(.131f,rightPad+injury.soleRise-h,legReach*.695f),right)
                +new V(.112f,.072f,0)*Sin(PI*right);
            p.rotL=Q.Slerp(p.rotL,injury.seatedLeft,left);
            p.rotR=Q.Slerp(p.rotR,injury.seatedRight,right);
            p.plantedKnee*=1-down;
            p.casualty=down;
        }
    }
}
