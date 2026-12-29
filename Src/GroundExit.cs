using UnityEngine;
using NuclearOption.Networking;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N {
    internal sealed partial class Transport {
        FlightDeck deck;
        bool walking,privateWalk;
        float fileTime;
        bool Parked()=>deck&&air.rb.linearVelocity.sqrMagnitude<.36f&&air.rb.angularVelocity.sqrMagnitude<.04f&&
            (deck.Settled||squad&&(deck.BoardingSurface||RestingOnGround())&&Abs(air.rb.linearVelocity.y)<.12f);

        // Vacate the ends first. The two cabin seats use the freed port rear
        // and starboard front passages. Preserve fore/aft order at the posts.
        static readonly float[] leaveAt={.04f,1.203f,.349f,.194f,1.342f,.473f,1.68f,1.774f};
        static V EdgeSeat(int i)=>i==6?Rider.Seat(3):i==7?new V(-1.09f,-.194f,-.145f):Rider.Seat(i);

        bool DryStep(int index,out V floor){
            int sign=index<3||index==7?-1:1;
            V edge=EdgeSeat(index);
            V probe=transform.TransformPoint(new V(sign*1.72f,edge.y,edge.z));
            if(!Support(probe+V.up*.46f,2.07f,out floor,out V n)||n.y<.88f)return false;
            float drop=probe.y-floor.y;
            if(drop<.63f||drop>1.38f||floor.y<WaterManager.GetPositionOnWater(floor).y+.08f)return false;
            return !Physics.CheckCapsule(floor+V.up*.335f,floor+V.up*1.48f,.241f,
                PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore);
        }
        bool PlanWalk(V origin,Q heading,out int count,Airborne.Team only){
            count=0;fileTime=0;
            for(int i=0;i<8;i++){
                if(riders[i]==null||!riders[i].Root)continue;
                if(only!=null&&squad.seats[i]?.team!=only)continue;
                int side=i<3||i==7?0:1;
                Q look=heading*Q.Euler(0,(side==0?1:-1)*arcs[sectors[i]],0);
                if(!DryStep(i,out var from)||!Stable(from,look)||!FindPost(i,origin,from,look,out var point))return false;
                trips[i]=new Trip{index=i,line=side,start=leaveAt[i],step=i>=6?1.197f:0,
                    span=.729f+.023f*(i%3),foot=from.ToGlobalPosition(),facing=look,destination=point.ToGlobalPosition()};
                count++;
            }
            return true;
        }

        void WalkOff(float dt){
            elapsed+=dt;
            bool still=Parked()&&BenchOK(0)&&BenchOK(1)&&transform.up.y>.974f;
            excess=still?0:excess+dt;
            if(excess>.105f)cut=true;
            // Start the ordinary bench stagger only when the last player
            // has stepped clear. Never freeze a committed descent.
            bool blocked=squad&&squad.PassengerBlocked;
            int first=-1;
            if(squad)for(int i=0;i<8;i++){
                if(trips[i]==null||trips[i].failed||riders[i]==null||!riders[i].Root)continue;
                if(Airborne.PassengerExit.Rider(squad.seats[i])){first=i;break;}
            }
            if(still&&!blocked&&first>=0&&!privateWalk&&trips[first].clock<=0)
                blocked=Airborne.FieldPassenger.WaitForExit(squad.seats[first]);
            if(!blocked&&first<0)fileTime+=dt;
            int waiting=0;
            engaged=0;
            for(int i=0;i<8;i++){
                var person=riders[i];var t=trips[i];
                if(person==null||!person.Root)continue;
                if(t==null){person.Sit(i,transform,Time.time);person.Render();continue;}
                if(t.clock<=0&&(blocked||(first<0?fileTime<t.start:first!=i)||cut||!still||t.failed)){
                    person.Sit(i,transform,Time.time);person.Render();
                    if(!cut&&!t.failed)waiting++;
                    continue;
                }
                // Before leaving the seat, a lift-off reverses the shuffle.
                // Once free of the bench the landing stays in world space.
                if(!t.committed&&!cut&&still){
                    if(!DryStep(i,out var floor)||(floor-t.foot.ToLocalPosition()).sqrMagnitude>.16f)cut=true;
                    else t.foot=floor.ToGlobalPosition();
                }
                if(t.committed||!cut&&still)t.clock+=dt;
                else if(cut)t.clock=Max(0,t.clock-dt*1.55f);
                StepFromBench(t,person);
                if(t.clock<=0)phase[i]=0;
                else if(phase[i]<4)engaged++;
            }
            if(waiting+engaged==0){
                LittleOwl.Log.LogInfo("Dismount complete. On foot "+group.placed+", remaining "+team.ammo);
                Finish();
            }else Status=cut?"SETTLE":"EXITING";
        }

        void StepFromBench(Trip t,Rider rider){
            int i=t.index,sign=t.line==0?-1:1;
            float size=Rider.Size(i);
            float cross=t.step==0?1:Clamp01(t.clock/t.step);
            float u=Clamp01((t.clock-t.step)/t.span);
            if(i>=6&&cross<1){
                phase[i]=1;
                Cabin(rider,i,cross);
                return;
            }
            V local=EdgeSeat(i);
            V floor=t.foot.ToLocalPosition();
            V across=V.ProjectOnPlane(transform.right*sign,V.up).normalized;
            Q yaw=Q.LookRotation(across,V.up);
            Q turn=Q.Slerp(transform.rotation*Rider.Facing(i),yaw,i>=6?B(cross/.76f):B(u/.74f));
            V seat=transform.TransformPoint(local);
            float push=B((u-.08f)/1.08f);
            float fall=Clamp01((u-.41f)/.59f);
            V target=floor+V.up*(.81f*size);
            V hip=V.Lerp(seat,target,push);
            hip.y=Lerp(seat.y,target.y,fall*fall)+.068f*Sin(PI*B(u));
            if(u>=.52f&&!t.committed){
                t.committed=true;t.departure=hip.ToGlobalPosition();t.leaveTurn=turn;t.airborneAt=u;
            }
            if(t.committed){
                float f=Clamp01((u-t.airborneAt)/Max(.001f,1-t.airborneAt));
                V takeoff=t.departure.ToLocalPosition();
                hip=V.Lerp(takeoff,target,1-(1-f)*(1-f));
                hip.y=Lerp(takeoff.y,target.y,f*(.48f+.52f*f));
                turn=t.leaveTurn;
            }
            phase[i]=t.committed?2:1;
            rider.Place(hip,turn,size);
            float clear=i>=6?1-B(u/.64f):0;
            rider.Pose(new Rider.Move{idx=i,now=Time.time,dismount=true,stepOff=u,stow=clear,leanForward=7*clear,
                release=B((u-.055f)/.86f),tubeClear=Pulse(u,.155f,.478f,.642f,.91f),vertical=Q.Inverse(turn)*V.up});
            rider.Render();
            if(u<1)return;
            if(!Touch(t,floor,turn)){t.failed=true;cut=true;t.clock=0;phase[i]=0;}
        }
    }
}
