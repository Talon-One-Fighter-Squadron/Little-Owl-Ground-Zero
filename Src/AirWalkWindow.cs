using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
namespace AH16N {
    internal sealed partial class Rider {
        // Only the interpolation during a distant, invisible, free swing can
        // be combined. Never skip a plant, a ground move, a sight query or a shot.
        Airborne.Person postponed;
        Airborne.Person restOwner;
        internal bool RemoteWalk=>unpresented&&!heldLimbs&&formation!=null&&
            (visualCenter-observerPoint).sqrMagnitude>=safeDistance;
        internal bool CanWait=>unpresented&&!heldLimbs&&formation!=null&&
            (visualCenter-observerPoint).sqrMagnitude>150f*150f;
        internal void TrackHidden(){standby.Add(this);}
        internal void WaitForVisual(Airborne.Person owner,V approximate){
            restOwner=owner;
            visualCenter=approximate;
            standby.Add(this);
        }
        internal void ForgetVisual(){restOwner=null;}
        internal void FlushVisual(){
            if(restOwner==null)return;
            var p=restOwner;
            restOwner=null;
            p.FlushWalk();
        }
        internal bool CanCombine=>shelved&&unpresented&&!heldLimbs&&CanProject;
        internal void CarryStep(Airborne.Person p,V point){
            postponed=p;
            visualCenter=point;
            standby.Add(this);
        }
        internal void ConsumeStep(){
            if(postponed==null)return;
            var person=postponed;postponed=null;
            person.FinishSwing(this);
        }
        internal void SaveSwing(ref Posture p,V center,Q yaw){
            waitForSight=false;HeadBase(in p);
            pausedKit=p;
            visualCenter=center;visualHeading=yaw;
        }
        internal void ReleaseStep(){postponed=null;}
    }
}
namespace AH16N.Airborne {
    internal sealed partial class Person {
        // Far outside every camera only the cosmetic part of the stride can
        // wait. The next boot contact, aim, line-of-sight sample, handoff or
        // change of camera consumes it before the corresponding use.
        float visualDebt,debtTime;
        float coastDebt,coastTick;
        // Never merge aim, fire, contact, footfall or obstruction checks. A
        // remote patrol on an unchanged straight leg may combine one short
        // frame. Stagger the extra work by rider, never the squad decision.
        GlobalPosition lastCoastGoal;
        bool Cruise(float now,ref float dt){
            float tick=Rider.fieldTime;
            float elapsed=dt+coastDebt;
            bool planted=pace==0&&swing==0&&upperStride==0&&!hipRising&&stanceKnown&&
                         watch<=0&&tuck==0&&now>reactUntil&&!advancing&&meeting.Equals(boots);
            bool spare=tick==coastTick;
            bool clear=!spare&&coastDebt==0&&dt<=.018f&&((Rider.framePhase^id)&1)==0&&
                       rig.RemoteWalk&&lastCoastGoal.Equals(meeting)&&watch<=0&&fear==0&&tuck==0&&
                       (planted||steer==0&&pace*dt<.063f&&swing!=0&&interval>.11f&&
                        step+(dt+visualDebt)/interval<.88f&&stepCheck>dt*2&&stepGap>.74f);
            if((spare||clear)&&dt>0&&rig.CanWait&&elapsed<(rig.RemoteWalk?.028f:.015f)&&(planted||pace>.55f)&&
               focus==null&&selectedTube==null&&pull<=0&&!wantShoulder&&ready<=0&&
               !ride&&van==null&&!stationKeeping&&!stores.changing&&!Sheltered&&
               !managedKnee&&knee==0&&prone==0&&stancePlan==FiringPose.Free&&
               !Signalling(now)&&hullUntil<=now&&
               now>clearOfEdge&&now>freeAfter&&(planted||!closeStep&&stepGap>.38f&&stepCheck>elapsed)&&
               team!=null&&now>team.alarm&&StableMotion(now)){
                V leg=Flat(meeting-boots);
                if(planted||leg.sqrMagnitude>10f&&V.Dot(leg,direction)>.97f*leg.magnitude){
                    coastDebt=elapsed;
                    rig.TrackHidden();
                    return true;
                }
            }
            coastTick=tick;coastDebt=0;
            lastCoastGoal=meeting;
            dt=elapsed;
            return false;
        }
        bool refreshing;
        internal void FlushWalk(){
            if(visualDebt<=0)return;
            float dt=visualDebt;visualDebt=0;
            if(state!=State.Field)return;
            refreshing=true;
            try{PoseWalk(debtTime,dt,tuck,glance);}finally{refreshing=false;}
        }
        void Motion(float now,float dt){
            float elapsed=dt+visualDebt;
            // Guard the contact itself, rather than running another foot solve
            // for every render tick of an unseen, unarmed stride. Combat and
            // kneeling transitions, not visibility, still drive the hit volume.
            bool calm=rig.CanWait&&focus==null&&!ride&&van==null&&!stationKeeping&&collect==null&&
                       pull<=0&&ready<=0&&selectedTube==null&&!wantShoulder&&!stores.changing&&
                       knee<=0&&!managedKnee&&prone<=0&&!Signalling(now)&&
                       !Sheltered&&coverBlend<=0&&
                       !CrossStep&&hullLevel<=0&&upperSet==0&&stancePlan==FiringPose.Free&&
                       now>blink+.35f&&response<=0&&punch<=0&&settle<=0&&lean==0;
            bool settled=calm&&swing==0&&pace==0&&lastSpeed==0&&upperStride==0&&
                         stanceKnown&&!hipRising&&stancePoint.Equals(boots)&&stanceDir.Equals(facing)&&
                         now>reactUntil&&tuck==0;
            // Never advance across a planting event. If a camera or sightline
            // requires the exact current pose, FlushVisual runs before the read.
            if(settled?elapsed<.104f:calm&&elapsed<.054f&&
               (swing==0?pace==0&&lastSpeed==0:interval>.1f&&step+elapsed/interval<.955f)){
                visualDebt=elapsed;debtTime=now;
                rig.WaitForVisual(this,point+V.up*.8f);
                return;
            }
            if(visualDebt>0){
                if(!calm||elapsed>(settled?.116f:.074f)){
                    rig.FlushVisual();elapsed=dt;
                }else{
                    visualDebt=0;rig.ForgetVisual();
                }
            }
            PoseWalk(now,elapsed,tuck,glance);
        }
        bool StableMotion(float now)=>now>blink+.35f&&now>reactUntil&&response<=0&&punch<=0&&settle<=0&&lean==0;
        sealed class SwingSample {
            internal float elapsed,height,speed;
            internal V move,center;
            internal Q yaw;
            internal Posture pose;
        }
        SwingSample hiddenSwing;
        bool CombineStep(ref Posture p,float height,V move,ref float dt,Rider.PosePass pass){
            float pending=hiddenSwing?.elapsed??0;
            if(pass!=null&&swing!=0&&!rig.RemoteWalk&&pace>.2f&&interval>.09f&&
               pending+dt<.035f&&step+(pending+dt)/interval<.975f&&
               !CrossStep&&upperSet==0&&guardAmount==0&&rig.CanCombine){
                var s=hiddenSwing??(hiddenSwing=new SwingSample());
                s.elapsed=pending+dt;s.height=height;s.speed=pace;
                s.move=move;s.center=boots.AsVector3();s.yaw=facing;s.pose=p;
                rig.CarryStep(this,point+V.up*height);
                return true;
            }
            if(pending>0){
                if(pass==null||pending+dt>.054f||step+(pending+dt)/interval>=.975f){
                    rig.ConsumeStep();
                }else{
                    dt+=pending;hiddenSwing.elapsed=0;rig.ReleaseStep();
                }
            }
            return false;
        }
        internal void FinishSwing(Rider actor){
            var s=hiddenSwing;
            if(s==null||s.elapsed<=0)return;
            float h=s.height;
            WalkFeet(ref s.pose,s.center,s.yaw,s.move,s.elapsed,s.speed,ref h);
            s.elapsed=0;
            var at=new GlobalPosition(s.center).ToLocalPosition()+V.up*h;
            if(s.pose.shift.z!=0||s.pose.shift.x!=0){
                s.pose.footL-=s.pose.shift;s.pose.footR-=s.pose.shift;
                at+=s.yaw*s.pose.shift;
            }
            actor.SaveSwing(ref s.pose,at,s.yaw);
        }
    }
}
