using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
using static AH16N.Airborne.Person;

namespace AH16N.Airborne {
    // Stand at a place that works for a gunner AND a helper. Eye, shoulder,
    // swept barrel, foot supports, and the aisle to the position are separate.
    internal static class TerrainFit {
        internal static bool Walkable(V a,V b,float half=.304f,float roof=1.59f){
            V d=b-a;
            if(d.sqrMagnitude<.0004f)return true;
            if(Abs(d.y)>.22f+Flat(d).magnitude*.64f)return false;
            return !Physics.CapsuleCast(a+V.up*(half+.143f),a+V.up*(roof-half),half,d.normalized,d.magnitude,
                PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore);
        }
        internal static bool Place(V point,float radius=.324f,float h=1.56f)=>!Physics.CheckCapsule(
            point+V.up*(radius+.116f),point+V.up*(h-radius),radius,PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore);
        internal static bool Stand(V v,out V ground,float ceiling=1.57f){
            if(!Transport.Support(v+V.up*.642f,1.314f,out ground,out _))return false;
            return ground.y>Datum.LocalSeaY+.037f&&Place(ground,.306f,ceiling);
        }
        internal static bool Free(V pos,Person s,Person reserve,float distance,bool stand=false){
            var onMap=pos.ToGlobalPosition();
            var near=Flight.action.space.Near(onMap,stand?4.6f:Max(distance,3));
            while(near.Take(out var p)){
                if(p==s||p==reserve)continue;
                V d=onMap-p.sample;
                if(d.sqrMagnitude<distance*distance||(onMap-p.meeting).sqrMagnitude<distance*distance)return false;
                // The two foot slots can be empty just as another file is
                // about to cross them. Check its current stride on this pass.
                if(stand&&p.pace>.22f&&d.sqrMagnitude<21.16f){
                    float next=Clamp(V.Dot(d,p.travelDir),0,Min(3.6f,p.pace*1.48f));
                    if((d-p.travelDir*next).sqrMagnitude<3.9f)return false;
                }
            }
            return true;
        }
    }
    internal sealed partial class Person {
        internal float extraVisibility,gapNext=-1,postNext=-1,seekUntil=-1,traceHold;
        internal int postsTested,postFail,relocations,raised,deniedStand;
        internal float clearAfter,holdGap;
        internal GlobalPosition oldPost;
        internal Candidate oldTarget;
        internal bool standing;
        internal bool Shifting(float now)=>now<seekUntil&&Flat(meeting-boots).sqrMagnitude>.059f;
        internal void Presence(float now){
            if(!body||body.disabled)return;
            var a=Armament;
            float movement=Clamp01(pace*.53f);
            float visible=(a.belt?176:98)+92*movement+87*ready-81*tuck;
            visible*=E(.44f,2.64f,time);
            float flare=(a.belt?759:a.light?417:651)*(1-E(.22f,2.73f,now-stores.lastReport));
            float show=FloorToInt(Max(visible,flare)/12)*12;
            if(show==extraVisibility)return;
            body.ModifyVisibility(show-extraVisibility);extraVisibility=show;
        }
        internal bool Window(V shoulder,V muzzle,Contact m,bool stand){
            V target=m.last.ToLocalPosition();
            V normal=(target-muzzle).normalized;
            if(stand&&Flat(normal).sqrMagnitude<.17f)return false;
            V eye=shoulder+V.up*(stand?.21f:.15f);
            if(!CanView(eye,m.source.unit,target))return false;
            float near=Min(3.14f,(target-shoulder).magnitude);
            if(Physics.SphereCast(shoulder,.068f,normal,out var h,near,ray,QueryTriggerInteraction.Ignore)&&
                !Hits(h,body)&&!(stand&&crew!=null&&crew.hand!=null&&Hits(h,crew.hand.body)))return false;
            if(Physics.Linecast(muzzle,target,out var hit,ray,QueryTriggerInteraction.Ignore)&&!Hits(hit,m.source.unit))return false;
            return true;
        }
        // Use the same clearance mask as a stride, including trucks and
        // wrecks. This replaces the old static-only approach cast.
        static bool WalkToPost(V a,V b){
            V d=b-a;
            if(d.sqrMagnitude<.0004f)return true;
            if(Abs(d.y)>.22f+Flat(d).magnitude*.64f)return false;
            float length=d.magnitude;
            return Footing.Sweep(a,d/length,length,.304f,out _);
        }
        internal void PositionMount(Contact m,float now){
            if(now<postNext||Shifting(now)||time<.89f||crew.hand.time<.58f||crew.hand.collect!=null||crew.hand.stores.changing)return;
            // Give everyone time to step away from the exit before the two
            // crew members claim deployment space on either side of the mount.
            if(beachOff>0&&now-beachOff<13.6f&&(!movedClear||!crew.hand.movedClear||
                now-beachOff<6.55f||Flat(boots-groundContact).sqrMagnitude<10f*10f)){
                postNext=now+.4f;return;
            }
            if(now<crew.next||Flat(crew.hand.boots-boots).sqrMagnitude>21*21||team.WaitForShot(now))return;
            V advance=team.Pushing?team.push:V.zero;
            if(YieldSetup(now,advance)){
                delayedPosts++;
                postNext=Max(occupiedUntil,now+.286f+.113f*Abs(Sin(seed)));
                return;
            }
            postNext=now+.46f;
            V forward=Flat(m.last-boots).normalized;
            if(forward.sqrMagnitude<.9f)return;
            // A fixed team is already placed around the tripod by the author.
            // Traverse in place instead of walking the loader around the gun.
            if(team.guardPost){
                forward=team.script.sector;
                if(Flat(crew.hand.point-point-Q.LookRotation(forward)*FootRoster.StationMate).sqrMagnitude>.015f)return;
            }
            V lateral=new V(forward.z,0,-forward.x);
            float height=crew.cart?.741f:focus.flying?.808f:.754f;
            V p=point;
            bool rejected=oldTarget==focus&&now<clearAfter;
            for(int i=0;i<(team.guardPost?1:6);i++){
                int side=((i+id+postFail)&1)==1?1:-1;
                float gap=i==0?0:i<3?1.76f:i<5?3.44f:5.17f;
                V n=p+lateral*(gap*side)+forward*(gap*(i<3?.21f:i<5?.589f:.13f));
                if(!SharedPost(ref n,forward,advance))continue;
                if(beachOff>0&&now-beachOff<19f&&team.InExitFile(n))continue;
                if(rejected&&Flat(oldPost.ToLocalPosition()-n).sqrMagnitude<1.85f)continue;
                if(!TerrainFit.Stand(n,out var foot)||!WalkToPost(p,foot))continue;
                V axis=team.guardPost?forward:Flat(m.last.ToLocalPosition()-foot).normalized;
                Q yaw=Q.LookRotation(axis);
                V spot=foot-yaw*Crew.GunStation;
                V other=spot+yaw*Crew.HelperStation;
                if(!TerrainFit.Stand(other,out other)||!TerrainFit.Free(other,this,crew.hand,1.57f)||
                    !TerrainFit.Free(foot,this,crew.hand,2.06f,true)||!WalkToPost(crew.hand.point,other))continue;
                // Reject a pair of crossing approaches before calling either
                // member away. A free endpoint doesn't guarantee a clear join.
                V between=Flat(crew.hand.point-p);
                V relative=Flat(other-foot)-between;
                float u=Clamp01(-V.Dot(between,relative)/Max(.001f,relative.sqrMagnitude));
                if(u>.04f&&u<.96f&&(between+relative*u).sqrMagnitude<.48f)continue;
                postsTested++;
                V support=spot+V.up*(height+.073f);
                if(!Window(support,support+axis*.54f,m,true))continue;
                if(!crew.Deploy(spot,axis,focus.flying,now))continue;
                proposedUntil=0;clearedPosts++;
                oldTarget=focus;oldPost=foot.ToGlobalPosition();clearAfter=now+11;
                crew.hand.Unwatch();
                return;
            }
            postFail++;
            postNext=now+1.22f;
            if(beachOff>0&&now-beachOff<18f&&team.InExitFile(point))return;
            if(now>=gapNext)TryOtherLane(m,now,true);
        }
        // A clear firing point is useless if reaching it means threading
        // through the rest of the file. This runs only on a relocation bid.
        // The snapshot index is shared with normal step avoidance.
        bool ClearApproach(V delta){
            delta.y=0;
            float len=delta.magnitude;
            if(len<.14f)return true;
            V axis=delta/len;
            var crowd=Flight.action.space.Near(boots+delta*.5f,len*.5f+1.13f);
            while(crowd.Take(out var p)){
                if(p==this||p.state==State.Gone)continue;
                V d=p.sample-boots;
                if(Abs(d.y)>.92f)continue;
                d.y=0;
                float along=V.Dot(d,axis);
                if(along<=0||along>len+.86f)continue;
                float width=p.stationKeeping||p.prone>.21f?.91f:.753f;
                if((d-axis*Min(len,along)).sqrMagnitude<width*width)return false;
                if(p.pace<.27f)continue;
                // Only reserve the next footfall, never an entire planned route.
                V soon=d+p.travelDir*Min(.81f,p.pace*Min(.393f,along*.53f));
                float near=V.Dot(soon,axis);
                if(near>0&&near<len&&(soon-axis*near).sqrMagnitude<.51f)return false;
            }
            return true;
        }
        float laneUntil,nextGapSample,laneRemaining;
        internal int laneReject,laneStop;
        // A new crossing can still invalidate the chosen gap. Retire only
        // that move, never a pickup, order, shelter or launcher clearance.
        void CheckLane(float now){
            if(laneUntil<=0)return;
            if(laneUntil!=seekUntil||now>=laneUntil||advancing||stationKeeping||
               Sheltered||collect!=null||ride||van!=null||CrossStep||team.order==Instruction.Recall||
               team.order==Instruction.Ride){laneUntil=0;return;}
            if(now<nextGapSample)return;
            float remains=Flat(meeting-boots).magnitude;
            if(remains<.34f||laneRemaining-remains<.164f){
                if(remains>=.34f){laneStop++;gapNext=now+1.09f+.289f*Abs(Sin(seed));}
                seekUntil=laneUntil=0;meeting=boots;holdGap=0;
                return;
            }
            laneRemaining=remains;nextGapSample=now+.48f;
        }
        internal void TryOtherLane(Contact m,float now,bool heavy){
            if(team.guardPost)return;
            if(Sheltered||now<gapNext||Shifting(now)||m==null||m.source==null||collect!=null)return;
            gapNext=now+1.18f+.29f*Abs(Sin(seed));
            V forward=Flat(m.last-boots).normalized;
            if(forward.sqrMagnitude<.9f)return;
            V lateral=new V(forward.z,0,-forward.x);
            V p=point;
            if(!heavy&&!standing&&tuck>.18f&&Window(p+V.up*1.27f,p+V.up*1.29f+forward*.56f,m,false)){
                standing=true;raised++;traceHold=now+3.42f;
                return;
            }
            if(heavy&&crew.Busy){crew.Finish(now);deniedStand++;}
            for(int i=0;i<8;i++){
                int side=((i+id+relocations)&1)==1?1:-1;
                float width=(i/2+1)*1.701f;
                V aim=p+lateral*(width*side)+forward*width*((i&2)!=0?.66f:.176f);
                if(!heavy&&team.Pushing&&V.Dot(aim-p,team.push)<-.42f)continue;
                if(heavy&&team.Pushing&&!SharedPost(ref aim,forward,team.push))continue;
                if(!TerrainFit.Stand(aim,out var foot)||!TerrainFit.Free(foot,this,null,1.55f))continue;
                if(!ClearApproach(foot-p)){laneReject++;continue;}
                if(!WalkToPost(p,foot))continue;
                V shoulder=foot+V.up*(heavy?.831f:1.244f);
                if(!Window(shoulder,shoulder+forward*.6f,m,heavy))continue;
                if(heavy){
                    // A packed crew needs a reachable location for the assistant.
                    V mate=foot+lateral*.705f+forward*.37f;
                    if(!TerrainFit.Stand(mate,out mate)||!TerrainFit.Free(mate,this,crew.hand,.96f))continue;
                }
                GoToGap(foot,now,m);
                if(!heavy&&!RaisingOrder){
                    laneUntil=seekUntil;nextGapSample=now+.759f;laneRemaining=Flat(foot-p).magnitude;
                }
                return;
            }
        }
        void GoToGap(V newFoot,float now,Contact report=null){
            relocations++;
            seekUntil=now+1.15f+.72f*V.Distance(point,newFoot);
            gapNext=seekUntil;
            if(crew!=null&&crew.gun==this)holdGap=seekUntil+2.28f;
            standing=true;traceHold=seekUntil+2.17f;
            meeting=newFoot.ToGlobalPosition();
            advancing=false;
            actAt=now+.46f;denies=0;blockedAt=-1;
            var seen=report??track;
            if(seen!=null&&crew!=null&&crew.gun==this&&crew.Live&&!crew.Busy&&crew.hand.collect==null)
                crew.hand.meeting=meeting+Q.Euler(0,90,0)*Flat(seen.last-meeting).normalized*1.37f;
        }
    }
}
