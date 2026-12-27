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
        internal bool CanReceive=>!disposed&&live&&plane&&!plane.disabled&&bay&&floor&&ramp&&
            Grounded&&plane.rb.linearVelocity.sqrMagnitude<2.56f&&plane.transform.up.y>.972f&&
            !returning&&queued==0&&inTransit==climbing&&AirCargo.physical(bay).Count==1&&!AirCargo.Occupied(bay);

        // Reserve the complete surviving team before diverting anyone. Boarding
        // exchanges the person's live body for that same person's occupied seat.
        internal bool SeatCheck(Team group,out int need,out float kg){
            need=0;kg=0;
            if(group==null||!CanReceive||group.faction!=plane.NetworkHQ)return false;
            foreach(var p in group.members){
                if(p==null||p.state==State.Gone||p.on==this)continue;
                if(!p.AbleToBoard(plane,cabin))return false;
                if(p.ride==this)continue;
                need++;kg+=p.Weight;
            }
            if(need==0)return group.recall==this;
            if(Vacant<need||bay.currentMass+reservedKg+kg>cabin.kg+.01f)return false;
            return true;
        }
        internal bool Invite(Team group){
            if(!SeatCheck(group,out int need,out _))return false;
            if(need==0)return true;
            if(waiting==null)waiting=new Person[seats.Length];
            if(group.recall&&group.recall!=this)group.recall.Withdraw(group);
            foreach(var p in group.members){
                if(p==null||p.state!=State.Field||p.on||p.ride==this)continue;
                for(int i=seats.Length-1;i>=0;i--){
                    if(seats[i]!=null||waiting[i]!=null)continue;
                    waiting[i]=p;p.ride=this;p.ticket=i;
                    p.queueSide=plane.transform.InverseTransformPoint(p.point).x<0?-1:1;
                    p.arrange=0;p.enteredFile=false;p.until=Time.time+Max(56,Flat(p.point-plane.transform.position).magnitude*.81f+52)+seats.Length*3;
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
            waiting[i]=null;
            if(atRamp[cabin.Lane(i)]==i)atRamp[cabin.Lane(i)]=-1;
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
                if(atRamp[lane]==i&&d<11*11)return i;
                if(d<best){best=d;close=i;}
            }
            if(close>=0&&first>=0&&Flat(waiting[first].point-toe).sqrMagnitude>11*11)first=close;
            return atRamp[lane]=first;
        }
        float openingSince=-1;
        // A soldier can be standing below the raised panel at recall. Move
        // out of its swept volume before opening, otherwise the real hinge
        // can settle on the helmet while reporting that the door is open.
        bool ClearApron(float now){
            if(waiting==null||!plane||climbing!=0)return true;
            var root=plane.transform;
            float tip=cabin.sill-cabin.run;
            bool ready=true;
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
        internal void ReturnFile(float now){
            if(now<callNext)return;
            callNext=now+.124f;
            if(!CanReceive){
                if(rollingSince<0)rollingSince=now;
                if(!Grounded||now-rollingSince>.89f){
                    Withdraw();Notify("Pickup paused · land to recall");
                }
                return;
            }
            rollingSince=-1;
            if(!ReadRamp()){
                if(openingSince<0)openingSince=now;
                if(now-openingSince>25){
                    Withdraw();openingSince=-1;Notify("Pickup paused · clear the ramp");return;
                }
                if(!ClearApron(now)){Notify("Clearing ramp");return;}
                KeepOpen();Notify("Opening ramp");return;
            }
            openingSince=-1;
            KeepOpen();
            Transform root=plane.transform;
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
                    float path=cabin.PathX(i);
                    int place=first==i?0:++behind;
                    // Keep each side of the waiting line stable. A removal at the
                    // front must never send the rest across the center aisle.
                    float flank=cabin.lanes==2?Sign(path):p.queueSide;
                    int rank=place==0?0:flank<0?left++:right++;
                    int rows=cabin.lanes==2?12:14;
                    float gap=place==0?.445f:1.95f+1.52f*(rank%rows);
                    float x=place==0?path:path+flank*(1.63f+rank/rows*1.71f);
                    V want=root.TransformPoint(edge+new V(x,0,-gap));
                    if(!Transport.Support(want+V.up*.957f,2.5f,out var step,out var normal)||normal.y<.842f||
                        step.y<WaterManager.GetPositionOnWater(step).y+.035f)continue;
                    if(!p.enteredFile&&Flat(p.point-step).sqrMagnitude<16*16){
                        // Grant the short final approach once, even if a long
                        // walk around a hangar exhausted the travel allowance.
                        p.enteredFile=true;p.until=Max(p.until,now+22+place*2.6f);
                    }
                    p.ApproachRamp(step,place==0,now);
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
        internal bool enteredFile;
        internal bool ReadyForRamp=>state==State.Field&&!stationKeeping&&!RaisingOrder&&
            !stores.changing&&!vaulting&&collect==null&&(crew==null||!crew.Busy);
        internal void ApproachRamp(V at,bool first,float now){
            float range=Flat(point-at).sqrMagnitude;
            if(range<2.25f){
                way?.Clear();meeting=at.ToGlobalPosition();
                advancing=true;marchSpeed=1.57f;
                if(first&&range<.345f){
                    prefer=Flat(ride.plane.transform.forward).normalized;
                    checkQueue=now+.27f;clearOfEdge=0;
                }
                return;
            }
            if(now<arrange||Shifting(now))return;
            arrange=now+.28f+.058f*Abs(Sin(seed));
            Travel(at,now,range>26*26,false,true);
        }
    }
}
