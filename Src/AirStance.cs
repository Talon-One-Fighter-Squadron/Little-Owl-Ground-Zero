using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal sealed partial class Flight {
        // A separate allowance keeps a large firefight from starving wall searches.
        float fitCredit;
        internal bool CanFit(){
            if(fitCredit<1)return false;
            fitCredit--;return true;
        }
    }
    internal sealed partial class Person {
        enum FiringPose:byte { Free, Upright, Kneel, Low }
        FiringPose stancePlan;
        float planAt,lowUntil,upperSet,prone,spreadAfter,stirAt,reactUntil,freeAfter;
        int pressureSteps;
        V lowDirection;
        BoxCollider bodyHull;
        int hullLevel=-1;
        bool managedKnee;
        bool IsLow=>stancePlan==FiringPose.Low||stancePlan==FiringPose.Kneel;

        void LeavePost(){
            stancePlan=FiringPose.Free;
            lowUntil=0;
        }
        void ResetPost(){
            LeavePost();ClearPlant();
            upperSet=prone=0;managedKnee=false;hullLevel=-1;
            freeAfter=planAt=reactUntil=spreadAfter=0;
        }
        void FeelPressure(float now){
            if(now>=reactUntil){
                stirAt=now+.167f+.39f*(1+Sin(seed*1.74f+pressureSteps));
            }
            reactUntil=Max(reactUntil,now+2.8f+.99f*Abs(Sin(seed)));
        }
        // A single short opening in the formation is enough. Move through
        // normal locomotion and release the slot on a redirect or a new wall.
        bool PartCompany(float now){
            if(now<spreadAfter||now<stirAt||now>reactUntil||pace>.34f||IsLow||
               advancing||Shifting(now)||stores.changing||stationKeeping||crew!=null&&crew.Busy||
               team.order==Instruction.Recall||team.order==Instruction.Ride)return false;
            spreadAfter=now+.64f;
            var scan=Flight.action.space.Near(boots,2.9f);
            V apart=V.zero;int seen=0;
            while(scan.Take(out var n)){
                if(n==this||n.team!=team||!n.capturing||n.state!=State.Field)continue;
                V d=Flat(boots-n.sample);
                float ds=d.sqrMagnitude;
                if(ds>.01f&&ds<3.61f){apart+=d/ds;seen++;}
            }
            if(seen==0||!Flight.action.CanFit())return false;
            V ahead=Follows?Flat(track.last-boots).normalized:direction;
            V right=new V(ahead.z,0,-ahead.x);
            float dot=V.Dot(apart,right);
            int side=Abs(dot)<.067f?(id%2==0?1:-1):dot>0?1:-1;
            V origin=point;
            for(int i=0;i<2;i++){
                // Try the open side of a blocked file before stepping back
                // into a following soldier. Preserve the sight line on exit.
                V walk=right*((i==0?side:-side)*(1.48f+.39f*Abs(Sin(seed))))+ahead*(i==0?.85f:.49f);
                if(!ClearApproach(walk))continue;
                V at=origin+walk;
                if(!Footing.Leg(origin,at,out var dest,.316f)||!Footing.Room(dest,.412f)||
                   !TerrainFit.Free(dest,this,null,1.61f))continue;
                if(Follows&&!CanView(dest+V.up*1.135f,focus.unit,track.last.ToLocalPosition()))continue;
                meeting=dest.ToGlobalPosition();way?.Clear();seekUntil=now+1.67f;
                spreadAfter=now+6.4f+Abs(Sin(seed));pressureSteps++;
                freeAfter=now+1.64f;
                return true;
            }
            return false;
        }
        // In a prone pose the end of the boot, rather than the heel,
        // bears the load. Sample both tips once at the stance decision.
        // Stay in the landing heading for small upper-body adjustments.
        static readonly Q LeftLow=Q.Euler(68,-29,-9),RightLow=Q.Euler(68,23,9);
        static readonly V BootTip=new V(0,-.103f,.114f);
        Q lieYaw;
        float toeLeft,toeRight;
        bool ToeLevel(V home,V offset,Q angle,out float ankle){
            var tip=angle*BootTip;
            var at=home+facing*(offset+tip);
            ankle=0;
            if(!Transport.Support(at+V.up*.42f,.71f,out var surface,out var normal)||
                Abs(surface.y-home.y)>.052f||normal.y<.946f)return false;
            ankle=surface.y-home.y-tip.y;
            return true;
        }
        bool RoomBelow(V forward,bool full,bool shelterOnly=false){
            V here=point;
            var p=here-forward*(full?.81f:.59f);
            if(!Transport.Support(p+V.up*.35f,.79f,out var pad,out var up)||
               Abs(here.y-pad.y)>(full?.038f:.105f)||up.y<.95f||
               !TerrainFit.Free(pad,this,null,full?.91f:.69f))return false;
            var front=here+forward*(full?.81f:.492f);
            if(!Transport.Support(front+V.up*.35f,.79f,out var ledge,out _)||
               Abs(here.y-ledge.y)>(full?.04f:.104f))return false;
            if(full&&!TerrainFit.Free(ledge,this,null,.941f))return false;
            if(Physics.CheckCapsule(pad+V.up*.38f,ledge+V.up*.38f,.315f,
               PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore))return false;
            float height=full?.385f:.903f;
            if(Follows?!Window(here+V.up*height,here+V.up*height+forward*(full?.98f:.62f),track,false):!shelterOnly)return false;
            if(full&&prone<=.001f){
                if(!ToeLevel(here,new V(-.257f,0,-.719f),LeftLow,out var l)||
                   !ToeLevel(here,new V(.218f,0,-.722f),RightLow,out var r))return false;
                lieYaw=facing;toeLeft=l;toeRight=r;
            }
            return true;
        }
        // Kneel on clear ground while sheltered. Keep the upper body
        // mobile when the wall only needs a short side-step.
        bool lowRest;
        bool CheckRest(V forward)=>KneeRoom(point,forward);
        bool KneeRoom(V point,V forward){
            V back=point-forward*.52f+V.Cross(V.up,forward)*.187f;
            return Transport.Support(back+V.up*.42f,.85f,out var pad,out var n)&&
                Abs(point.y-pad.y)<.084f&&n.y>.93f&&
                TerrainFit.Free(pad,this,null,.668f)&&
                !Physics.CheckCapsule(pad+V.up*.366f,point+V.up*.366f,.285f,
                    PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore);
        }
        void ChoosePost(float now,bool moving,bool engaged){
            if(Sheltered&&!stationKeeping&&!ride&&van==null&&collect==null&&!RaisingOrder){
                stancePlan=shelter==Shelter.Wait&&lowRest?FiringPose.Kneel:FiringPose.Upright;
                return;
            }
            if(stationKeeping||van!=null||ride||RaisingOrder||collect!=null||
               !capturing||time<.72f||rig.kit.heavy||team.order==Instruction.Recall||team.order==Instruction.Ride){
                LeavePost();return;
            }
            bool pressure=now<reactUntil||team.alarm>now;
            if(team.alarm>now&&now>=reactUntil)FeelPressure(now);
            if(pressure&&!moving&&PartCompany(now)){LeavePost();return;}
            if(moving||pace>.19f||standing||Shifting(now)){
                LeavePost();
                if(engaged&&pace<2.23f&&!standing)stancePlan=FiringPose.Upright;
                return;
            }
            // Cover from a nearby impact is useful even to a rifleman who
            // cannot engage the vehicle. This never creates a firing solution.
            // The deck slot is -1 once dismounted. Keep the same preference
            // through reloads and target changes, including after a second lift.
            bool lieDown=role==Job.Automatic||role==Job.Scout||role==Job.Grenadier&&Sin(seed)<-.16f;
            if(!Follows&&IsLow&&now<lowUntil)return;
            if(!Follows&&pressure&&now>=stirAt&&!stores.changing&&
                    (lieDown||role==Job.Assistant||role==Job.Marksman||role==Job.Grenadier||fear>.29f)){
                // An impact gives a direction to glance at, not a reason
                // to stand up every time another round lands.
                if(IsLow&&now<planAt)return;
                if(now>=planAt&&Flight.action.CanFit()){
                    planAt=now+1.1f;
                    if(lieDown&&RoomBelow(direction,true,true))stancePlan=FiringPose.Low;
                    else if(RoomBelow(direction,false,true))stancePlan=FiringPose.Kneel;
                    else stancePlan=FiringPose.Upright;
                    if(IsLow){lowDirection=direction;lowUntil=now+2.18f+.96f*Abs(Sin(seed));return;}
                }
            }
            if(IsLow){
                if(!Follows&&pressure&&V.Dot(direction,lowDirection)>.85f&&now<planAt)return;
                if(Follows&&V.Dot(direction,lowDirection)>.876f&&!focus.flying&&denies<2&&Abs(predicted.y)<.35f){
                    if(now<lowUntil||!Flight.action.CanFit())return;
                    bool full=stancePlan==FiringPose.Low;
                    if((pressure||role==Job.Marksman&&!full)&&RoomBelow(direction,full)){
                        lowUntil=now+2.86f+.37f*Sin(seed);
                        return;
                    }
                }
                LeavePost();planAt=now+.238f;
            }
            if(!engaged||!Follows){LeavePost();return;}
            stancePlan=FiringPose.Upright;
            if(team.moving&&finishPost>0&&finishPost-now<.8f&&!stationKeeping)return;
            if(pressure&&now<stirAt||now<planAt||stores.changing||focus.flying||!observe||
                actionRange<48||Abs(predicted.y)>.35f||now-changeAt<.188f)return;
            bool down=pressure&&lieDown&&
                       actionRange>88&&Abs(predicted.y)<.166f;
            bool bent=role==Job.Marksman&&actionRange>106||pressure&&
                     (role==Job.Marksman||role==Job.Assistant||role==Job.Grenadier||Sin(seed+.5f)>.23f);
            if(!down&&!bent||!Flight.action.CanFit())return;
            planAt=now+1.12f+.37f*Abs(Sin(seed));
            V f=direction;
            if(down&&RoomBelow(f,true))stancePlan=FiringPose.Low;
            else if(RoomBelow(f,false))stancePlan=FiringPose.Kneel;
            if(IsLow){
                lowDirection=f;
                lowUntil=now+(pressure?3.51f:5.77f)+1.87f*Abs(Sin(seed+now));
            }
        }
        // Get the lead foot out, then lower the hip. On rising, the back
        // leg comes underneath the body before full stride resumes.
        void WeightTransfer(float dt,ref float drop,ref float height,float duck){
            bool equipped=stationKeeping||collect!=null;
            if(equipped||state!=State.Field||RaisingOrder)LeavePost();
            bool lower=IsLow&&!equipped;
            if(lower)managedKnee=true;
            float flat=stancePlan==FiringPose.Low&&knee>.86f&&!equipped?1:0;
            if(prone>0||flat>0)prone=MoveTowards(prone,flat,dt*(flat>prone?1.71f:2.58f));
            if(managedKnee&&!equipped)drop=lower||prone>.17f?1:0;
            knee=MoveTowards(knee,drop,dt*(drop>knee?(managedKnee?1.723f:1.94f):managedKnee?2.14f:3.18f));
            if(equipped||knee==0)managedKnee=false;
            bool upright=stancePlan==FiringPose.Upright||IsLow;
            upperSet=MoveTowards(upperSet,upright&&!equipped?1:0,dt*(upright?3.43f:2.82f));
            if(upperSet>0){
                // The descending knee and the protective torso tuck share one
                // dip. Do not apply a second squat ahead of the knee.
                float lift=Ease(upperSet)*(managedKnee?1:1-E(.078f,.53f,duck));
                height=Lerp(height,.841f-.018f*Min(pace,2.32f)+.009f*Abs(Sin(PI*step)),lift);
            }
            height=Lerp(height,.438f,E(managedKnee?.023f:.047f,1,knee));
        }
        void LowPose(ref Posture p,ref float h){
            float flat=Ease(prone);
            float old=h;
            h=Lerp(h,.208f,flat);
            p.footL+=V.up*(old-h);p.footR+=V.up*(old-h);
            p.flat=flat;
            float swingL=E(.17f,.961f,prone);
            float swingR=E(0,.81f,prone);
            Q grounded=Q.Inverse(facing)*lieYaw;
            // A full turn requires leaving the prone stance. Limit the
            // difference on the way back to the knee, avoiding a leg cross.
            grounded=Q.RotateTowards(Q.identity,grounded,24);
            p.footL=V.Lerp(p.footL,grounded*new V(-.257f,toeLeft-h,-.719f),swingL)+new V(-.128f,.12f,0)*Sin(PI*swingL);
            p.footR=V.Lerp(p.footR,grounded*new V(.218f,toeRight-h,-.722f),swingR)+new V(.028f,.039f,0)*Sin(PI*swingR);
            p.rotL=Q.Slerp(p.rotL,grounded*LeftLow,swingL);
            p.rotR=Q.Slerp(p.rotR,grounded*RightLow,swingR);
            p.pitch=Lerp(p.pitch,76.7f+Clamp(-predicted.y*31,-5,4),flat);
            p.lean=Lerp(p.lean,1.84f,flat);
            p.twist=Lerp(p.twist,4.12f,flat);
            p.nod=Lerp(p.nod,-69,flat);
        }
        void FitPost(){
            if(!body)return;
            int level=RoundToInt(knee*12)+RoundToInt(prone*12);
            if(level==hullLevel)return;
            if(hullLevel<0&&level==0){hullLevel=0;return;}
            if(!bodyHull||bodyHull.gameObject!=body.gameObject)bodyHull=body.GetComponent<BoxCollider>();
            hullLevel=level;
            if(!bodyHull)return;
            float width=Ease(prone);
            float h=Lerp(Lerp(1.29f,1.058f,knee),.501f,width);
            if(injury!=null&&!injury.evacStep)h=Lerp(h,.908f,E(.12f,1,knee));
            bodyHull.center=new V(0,h*.5f-.645f,.029f*width);
            bodyHull.size=new V(.49f,h,Lerp(.49f,1.61f,width));
        }
    }
}
