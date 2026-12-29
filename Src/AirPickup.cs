using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
using static AH16N.Airborne.Person;

namespace AH16N.Airborne {
    internal sealed partial class Deck {
        internal Person[] waiting;
        internal int reserved;
        readonly int[] atRamp={-1,-1};
        internal float reservedKg;
        float callNext,rollingSince=-1;
        internal bool Receiving=>reserved>0||climbing>0;
        internal int climbing;
        internal int Vacant=>seats==null?0:seats.Length-aboard-reserved;
        internal bool CanReceive=>!OwlAboard&&!disposed&&live&&plane&&!plane.disabled&&bay&&floor&&ramp&&
            Grounded&&plane.rb.linearVelocity.sqrMagnitude<2.56f&&plane.transform.up.y>.972f&&
            !returning&&queued==0&&inTransit==climbing&&AirCargo.physical(bay).Count==1&&!AirCargo.Occupied(bay);

        // Preview the same seating mask used at commit, including the weight of
        // actual riders. The person's live body exists up to the sill.
        // Only a shortage of NEW seats can split a team. A hold/reissue
        // leaves some people aboard and can leave others en route.
        internal int TicketsNeeded(Team group){
            int n=0;
            foreach(var p in group.members)
                if(p!=null&&p.state!=State.Gone&&p.on!=this&&p.ride!=this)n++;
            return n;
        }
        internal bool SeatCheck(Team group,out int need,out float kg){
            need=0;kg=0;
            if(owl)return CanOwl(group,out need,out kg);
            if(group==null||!CanReceive||group.faction!=plane.NetworkHQ)return false;
            foreach(var p in group.members){
                if(p==null||p.state==State.Gone||p.on==this)continue;
                if(!p.AbleToBoard(plane,cabin))return false;
                if(p.ride==this)continue;
                need++;kg+=p.Weight;
            }
            if(need==0)return group.recall==this;
            int room=group.Offered(PickupRoom-PassengerSeats.Held(plane));
            if(room<need){
                if(group.LiveSeats()!=need||group.recall||group.inbound!=null||group.truck!=null)return false;
                need=group.Booking(room);
                if(need<=0)return false;
                int seatsToTake=group.BoardingMask(need,out _);
                if(seatsToTake==0)return false;
                kg=0;
                for(int i=0;i<4;i++)if((seatsToTake&(1<<i))!=0)kg+=group.members[i].Weight;
            }
            if(bay.currentMass+reservedKg+PassengerSeats.HeldKg(plane)+kg+5.5f*(PickupLimit-seats.Length)>cabin.kg+.01f)return false;
            return true;
        }
        internal bool Invite(Team group){
            if(owl)return InviteOwl(group);
            if(!SeatCheck(group,out int need,out _))return false;
            if(need==0)return true;
            if(PickupLimit>seats.Length&&!ExtendSeats(PickupLimit,false))return false;
            if(need<TicketsNeeded(group)&&!group.SplitForSeats(need))return false;
            if(waiting==null)waiting=new Person[seats.Length];
            if(group.recall&&group.recall!=this)group.recall.Withdraw(group);
            foreach(var p in group.members){
                if(p==null||p.state!=State.Field||p.on||p.ride==this)continue;
                for(int i=seats.Length-1;i>=0;i--){
                    if(seats[i]!=null||waiting[i]!=null)continue;
                    waiting[i]=p;p.ride=this;p.ticket=i;
                    var relative=plane.transform.InverseTransformPoint(p.point);
                    // Select a side once. People coming from ahead can sort
                    // into the two files before reaching the nose wheel.
                    p.queueSide=cabin==Cabin.Mercator&&relative.z>27f&&Abs(relative.x)<relative.z*.55f?
                        (cabin.Lane(i)==0?-1:1):(relative.x<0?-1:1);
                    p.arrange=0;p.enteredFile=p.flankingRamp=false;p.until=Time.time+Max(56,Flat(p.point-plane.transform.position).magnitude*.81f+52)+seats.Length*3;
                    p.checkQueue=-1;reserved++;reservedKg+=p.Weight;
                    break;
                }
            }
            if(reserved==need)openingSince=-1;
            callNext=0;
            return true;
        }
        void Forget(int i){
            var p=waiting[i];if(p==null)return;
            if(owl||entryPairs!=null)BenchContact(p,i,false);
            waiting[i]=null;
            if(cabin!=null&&atRamp[cabin.Lane(i)]==i)atRamp[cabin.Lane(i)]=-1;
            p.ticket=-1;p.ride=null;
            reserved=Max(0,reserved-1);
            reservedKg=reserved==0?0:Max(0,reservedKg-p.Weight);
        }
        internal void Withdraw(Team team=null){
            if(waiting==null||reserved==0)return;
            for(int i=0;i<waiting.Length;i++){
                var p=waiting[i];
                if(p==null||team!=null&&p.team!=team)continue;
                if(p.state==State.Field){
                    p.advancing=false;p.way?.Clear();p.meeting=p.boots;
                }
                if(team==null&&p.team.recall==this){
                    p.team.recall=null;
                    if(p.team.order==Instruction.Recall)p.team.order=Instruction.Hold;
                }
                Forget(i);
            }
        }
        // Keep seat and team allocations intact. Only advance the queue when
        // the front passenger is still on the other side of a long detour.
        int CallForward(int lane,V toe,float now){
            int first=-1,close=-1;
            float best=6.5f*6.5f;
            for(int i=waiting.Length-1;i>=0;i--){
                var p=waiting[i];
                if(p==null||cabin.Lane(i)!=lane||!p.ReadyForRamp||p.team.recall!=this||
                    p.team.order!=Instruction.Recall||now>p.until||!p.rig.Root)continue;
                float d=Flat(p.point-toe).sqrMagnitude;
                if(first<0||atRamp[lane]==i)first=i;
                if((!cabin.HeloRamp||!p.flankingRamp)&&atRamp[lane]==i&&d<11*11)return i;
                if(d<best&&(!cabin.HeloRamp||!p.flankingRamp)){best=d;close=i;}
            }
            if(close>=0&&first>=0&&(cabin.HeloRamp&&waiting[first].flankingRamp||Flat(waiting[first].point-toe).sqrMagnitude>11*11))first=close;
            return atRamp[lane]=first;
        }
        float openingSince=-1;
        // A soldier can be standing below the raised panel at recall. Move
        // out of its swept volume before opening, otherwise the real hinge
        // can settle on the helmet while reporting that the door is open.
        // A quick second pickup can find an earlier occupant still on
        // hold under the *closed* hatch. The booking list does not include
        // those people. Check only the swept strip while the door opens.
        bool ClearTail(Transform root,float tip,float now){
            var flight=Flight.action;
            if(!flight)return true;
            float width=cabin.wall+.625f;
            float reach=cabin.run*.5f;
            var focus=root.TransformPoint(new V(0,cabin.deck,tip+reach));
            var nearby=flight.space.Near(focus.ToGlobalPosition(),reach+width+1.4f);
            bool free=true;
            while(nearby.Take(out var p)){
                if(p.on||p.ride||p.van!=null||p.state!=State.Field||p.team.origin!=plane)continue;
                V local=root.InverseTransformPoint(p.point);
                if(Abs(local.x)>width||local.z<tip-.53f||local.z>cabin.sill+.12f||
                   Abs(local.y-cabin.deck)>4.7f)continue;
                free=false;
                // Only this carrier's own idle dismounts can take a short
                // safety step. Keep the original team, task and orders.
                if(p.directControlled||p.team.order!=Instruction.Hold||p.team.guardPost||!p.ReadyForRamp||
                   p.Sheltered||p.Shifting(now)||now<p.arrange||p.pace>.48f)continue;
                p.arrange=now+.29f;
                float side=local.x<0?-1:1;
                for(int k=0;k<3;k++){
                    V dest=local;
                    if(k!=1)dest.x=side*(width+.81f);
                    if(k!=0)dest.z=tip-1.56f;
                    if(!Footing.Leg(p.point,root.TransformPoint(dest),out var step,.28f)||
                       !TerrainFit.Free(step,p,null,.9f))continue;
                    p.meeting=step.ToGlobalPosition();p.seekUntil=now+2.47f;
                    p.advancing=true;p.marchSpeed=2.18f;
                    break;
                }
            }
            return free;
        }
        bool ClearApron(float now){
            if(waiting==null||!plane||climbing!=0)return true;
            var root=plane.transform;
            float tip=cabin.sill-cabin.run;
            bool ready=ClearTail(root,tip,now);
            for(int i=0;i<waiting.Length;i++){
                var p=waiting[i];
                if(p==null||!p.rig.Root||p.ride!=this||p.on||p.state!=State.Field||p.team.recall!=this)continue;
                var local=root.InverseTransformPoint(p.point);
                if(Abs(local.x)>cabin.wall+.64f||local.z<tip-.94f||local.z>cabin.sill+.43f)continue;
                ready=false;
                if(!p.ReadyForRamp||now<p.arrange)continue;
                float away=local.x<0?-1:1;
                for(int k=0;k<3;k++){
                    var mark=local;
                    mark.z=tip-2.38f-(i%3)*.67f;
                    if(k==1)mark.x+=away*1.72f;
                    if(k==2){mark.z=local.z-.58f;mark.x=away*(cabin.wall+1.82f);}
                    V w=root.TransformPoint(mark);
                    if(!Transport.Support(w+V.up*1.31f,3,out var step,out var n)||n.y<.836f||
                        step.y<Datum.LocalSeaY+.11f||!TerrainFit.Free(step,p,null,.85f))continue;
                    p.ApproachRamp(step,false,now);
                    break;
                }
            }
            return ready;
        }
        // The Mercator has wheel fairings and low tail booms outside
        // the bay. A path to the ramp alone can take a walker under a
        // loaded strut. Stage the pickup along the outside of the wheels.
        bool GuideToTail(Person p,Transform root,int seat,float now){
            V local=root.InverseTransformPoint(p.point);
            if(local.z<endZ-.04f||local.z>67||Abs(local.x)>66)return false;
            if(now<p.arrange)return true;
            int flank=p.queueSide;
            float width=8.38f+1.38f*((seat>>1)%3);
            float z=endZ-1.75f-1.42f*((seat>>1)%4);
            if(local.z>12&&local.x*flank<7.21f)
                z=Max(14.7f,Min(25,local.z-1.75f));
            else if(local.z> -12&&local.x*flank<7.04f)z=local.z-.48f;
            V guide=root.TransformPoint(new V(flank*width,local.y,z));
            if(!Transport.Support(guide+V.up*5.8f,11.6f,out var ground,out var normal)||
                normal.y<.842f||ground.y<Datum.LocalSeaY+.11f)return false;
            p.ApproachRamp(ground,false,now);
            return true;
        }
        internal void ReturnFile(float now){
            if(now<callNext)return;
            callNext=now+.124f*(cabin.HeloRamp?HeloWalkScale:1f);
            if(!CanReceive){
                if(rollingSince<0)rollingSince=now;
                if(!Grounded||now-rollingSince>.89f){
                    // Stop immediately if the skids lift. An AUTO flight may
                    // reissue these same tickets once, only after it settles.
                    if(mapBoarding)foreach(var member in waiting)if(member!=null)ExpiredBoarding(member);
                    Withdraw();Notify("Pickup paused · land to recall");
                }
                return;
            }
            rollingSince=-1;
            if(!ReadRamp()){
                if(openingSince<0)openingSince=now;
                if(now-openingSince>25){
                    if(mapBoarding)foreach(var member in waiting)if(member!=null)ExpiredBoarding(member);
                    Withdraw();openingSince=-1;Notify("Pickup paused · clear the ramp");return;
                }
                if(!ClearApron(now)){Notify("Clearing ramp");return;}
                KeepOpen();Notify("Opening ramp");return;
            }
            openingSince=-1;
            KeepOpen();
            Transform root=plane.transform;
            bool brisk=cabin.HeloRamp;
            for(int lane=0;lane<cabin.lanes;lane++){
                int first=CallForward(lane,root.TransformPoint(edge+new V(cabin.PathX(lane),0,-.445f)),now);
                int behind=0,left=0,right=0;
                float space=99;
                for(int i=0;i<seats.Length;i++){
                    var aboardNow=seats[i];
                    if(cabin.Lane(i)!=lane||aboardNow==null||aboardNow.state==State.Seated)continue;
                    space=Min(space,aboardNow.state==State.Climb?0:aboardNow.center.z-endZ);
                }
                for(int i=waiting.Length-1;i>=0;i--){
                    var p=waiting[i];if(p==null||cabin.Lane(i)!=lane)continue;
                    if(!p.rig.Root||p.state==State.Gone||p.team.recall!=this||p.team.order!=Instruction.Recall||p.on||now>p.until){
                        if(now>p.until){
                            ExpiredBoarding(p);
                            p.meeting=p.boots;p.advancing=false;p.way?.Clear();
                            Notify("Pickup held · check approach");
                            if(p.team.order==Instruction.Recall&&p.team.recall==this){
                                bool active=false;
                                foreach(var other in p.team.members)
                                    if(other!=null&&other!=p&&other.ride==this&&other.until>=now)active=true;
                                if(!active){p.team.recall=null;p.team.order=Instruction.Hold;}
                            }
                        }
                        Forget(i);continue;
                    }
                    if(!p.ReadyForRamp)continue;
                    if(cabin==Cabin.Mercator&&!p.enteredFile&&GuideToTail(p,root,i,now))continue;
                    if(brisk&&!p.enteredFile&&p.RoundRamp(root,endZ,cabin==Cabin.Tarantula,now))continue;
                    float path=cabin.PathX(i);
                    int place=first==i?0:++behind;
                    // Keep each side of the waiting line stable. A removal at the
                    // front must never send the rest across the center aisle.
                    float flank=cabin.lanes==2?Sign(path):p.queueSide;
                    int rank=place==0?0:flank<0?left++:right++;
                    int rows=cabin.lanes==2?12:14;
                    // A narrower, staggered merge at single-file helicopter ramps
                    // shortens the turn to the sill without changing entry clearance.
                    float gap=place==0?.445f:(brisk?1.71f:1.95f)+1.52f*(rank%rows);
                    float x=place==0?path:path+flank*((brisk?1.14f:1.63f)+rank/rows*1.71f);
                    V want=root.TransformPoint(edge+new V(x,0,-gap));
                    if(!Transport.Support(want+V.up*.957f,2.5f,out var step,out var normal)||normal.y<.842f||
                        step.y<WaterManager.GetPositionOnWater(step).y+.035f)continue;
                    if(!p.enteredFile&&Flat(p.point-step).sqrMagnitude<16*16){
                        // Grant the short final approach once, even if a long
                        // walk around a hangar exhausted the travel allowance.
                        p.enteredFile=true;p.until=Max(p.until,now+22+place*2.6f);
                    }
                    p.ApproachRamp(step,place==0,now,brisk);
                    if(place!=0||space<1.35f||Flat(p.point-step).sqrMagnitude>.086f||
                        V.Dot(p.direction,Flat(root.forward).normalized)<.858f||p.knee>.12f)continue;
                    V where=root.InverseTransformPoint(p.point);
                    float rise=edge.y-where.y;
                    if(rise<-.12f||rise>StepHeight){Notify("Check ramp height");continue;}
                    Forget(i);
                    p.StartClimb(this,i,where);
                    seats[i]=p;aboard++;inTransit++;climbing++;sent=Max(0,sent-1);
                    walkOut=true;
                    Payload(-p.Weight);space=0;
                    Notify("Boarding · "+aboard+" aboard",false);
                }
            }
        }
    }

    internal sealed partial class Person {
        internal Deck ride;
        internal int ticket=-1,queueSide;
        internal float arrange,until,checkQueue;
        internal bool enteredFile,flankingRamp;
        // Reach the open side of the tail before turning in. Otherwise the
        // shortest line to the queue can run straight through a hinge or wheel.
        internal bool RoundRamp(Transform root,float toe,bool heavy,float now){
            if(now<arrange)return flankingRamp;
            V local=root.InverseTransformPoint(point);
            if(local.z<toe-.52f||Abs(local.x)>29||local.z>26){
                flankingRamp=false;return false;
            }
            int side=Abs(local.x)>.8f?(local.x<0?-1:1):queueSide;
            float width=heavy?4.7f:3.45f;
            float z=toe-1.83f;
            float ahead=heavy?7.1f:4.9f;
            if(local.z>ahead&&Abs(local.x)<width)z=Max(ahead,local.z-.45f);
            else if(Abs(local.x)<width-.57f&&stepGap<.16f&&pace<.2f)z=local.z+.23f;
            V aim=root.TransformPoint(new V(width*side,local.y,z));
            if(!Footing.Ground(aim,3.5f,out var safe)){
                flankingRamp=false;return false;
            }
            queueSide=side;flankingRamp=true;
            ApproachRamp(safe,false,now,true);
            arrange=Max(arrange,now+.23f);
            return true;
        }
        internal bool ReadyForRamp=>state==State.Field&&!stationKeeping&&!RaisingOrder&&
            !stores.changing&&!vaulting&&collect==null&&(crew==null||!crew.Busy);
        internal void ApproachRamp(V at,bool first,float now,bool brisk=false){
            float range=Flat(point-at).sqrMagnitude;
            if(range<2.25f){
                way?.Clear();meeting=at.ToGlobalPosition();
                advancing=true;marchSpeed=brisk?1.97f:1.57f;
                if(first&&range<.345f){
                    prefer=Flat(ride.plane.transform.forward).normalized;
                    checkQueue=now+.27f;clearOfEdge=0;
                }
                return;
            }
            if(now<arrange||Shifting(now))return;
            arrange=now+.28f+.058f*Abs(Sin(seed));
            Travel(at,now,range>(brisk?12*12:26*26),false,true);
        }
    }
}
