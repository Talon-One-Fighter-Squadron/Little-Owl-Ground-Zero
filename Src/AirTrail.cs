using System;
using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
using static AH16N.Airborne.Person;

namespace AH16N.Airborne {
    // Static scenery obstructs the whole body. The personnel layer
    // uses the separate start-of-step neighbour index, so two people crossing
    // paths don't invalidate a team's route.
    internal static class Footing {
        static readonly RaycastHit[] touches=new RaycastHit[12];
        // Ignore other walking characters here. Their capsules belong to
        // the spacing solver. Parked vehicles and low wings still block.
        // Unity can return a synthetic normal opposite the search direction
        // for every cast starting inside a collider, even when moving out.
        // Confirm the same face from free space and allow only a shallow exit.
        static bool Leaving(V p,V d,float r,Collider surface){
            const float step=.127f;
            var check=p+d*step;
            if(!Physics.CapsuleCast(check+V.up*(r+.181f),check+V.up*(1.625f-r),r,-d,
                out var back,step+.001f,PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore)||
                back.collider!=surface||back.distance<=0)return false;
            float outward=V.Dot(d,back.normal);
            return outward>.31f&&(step-back.distance)*outward<=.066f;
        }
        internal static bool Sweep(V feet,V move,float extent,float half,out float gap)=>
            Sweep(feet,move,extent,half,out gap,out _);
        internal static bool Sweep(V feet,V move,float extent,float half,out float gap,out RaycastHit edge){
            gap=extent;edge=default;
            int count=Physics.CapsuleCastNonAlloc(feet+V.up*(half+.181f),feet+V.up*(1.625f-half),
                half,move,touches,extent,ray|PhysicsLayers.CockpitAndExternalMask,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++){
                ref var h=ref touches[i];
                if(h.distance>=gap||h.normal.y>.766f&&h.point.y<feet.y+.38f)continue;
                if(h.collider.gameObject.layer==PhysicsLayers.Default&&Flight.Personnel(h))continue;
                if(h.distance<=0&&h.rigidbody==null&&Leaving(feet,move,half,h.collider))continue;
                gap=h.distance;edge=h;
            }
            return gap>=extent;
        }
        // Capsule casts omit a collider if the character already touches
        // it at the start. A short shin-height ray closes that seam on
        // replans and rejects sudden steps that the walking rig cannot take.
        internal static bool Riser(V feet,V delta){
            float height=delta.y;delta.y=0;
            float d=delta.magnitude;
            if(d<.03f)return true;
            if(height<-.24f)feet+=V.up*height;
            return Physics.Raycast(feet+V.up*.235f,delta/d,out var hit,
                Abs(height)>.226f?d+.038f:Min(.52f,d+.026f),PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore)
                &&hit.normal.y<.54f;
        }
        internal static bool Ground(V around,float limit,out V ground){
            return Transport.Support(around+V.up*limit,2*limit+.12f,out ground,out _)&&
                ground.y>Datum.LocalSeaY+.021f;
        }
        internal static bool Room(V p,float width=.31f){
            return !Physics.CheckCapsule(p+V.up*(width+.158f),p+V.up*(1.637f-width),width,
                PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore);
        }
        // Project the next leg down to the actual surface. A visible landmark
        // does not establish that there is walkable ground in between.
        internal static bool Leg(V feet,V to,out V step,float girth=.315f){
            V d=Flat(to-feet);
            float length=d.magnitude;
            if(length<.067f){step=feet;return true;}
            int n=Max(1,CeilToInt(length/1.56f));
            V at=feet;
            step=feet;
            for(int i=1;i<=n;i++){
                V q=feet+d*((float)i/n);q.y=at.y;
                if(!Ground(q,Min(1.09f,.39f+.575f*length/n),out step))return false;
                if(Abs(step.y-at.y)>.242f+.545f*length/n)return false;
                V leg=step-at;
                if((i==1||Abs(leg.y)>.226f)&&Riser(at,leg))return false;
                if(!Sweep(at,leg.normalized,leg.magnitude,girth,out _))return false;
                at=step;
            }
            return true;
        }
    }

    // A team has one itinerary. Only someone cut off from that itinerary needs
    // a separate search. Nodes along a trip survive world-origin changes.
    internal sealed class Trail {
        readonly GlobalPosition[] via=new GlobalPosition[32];
        internal GlobalPosition start,finish;
        internal bool pending;
        internal int index,length,attempts,stops,detours,around;
        V skirt;
        float resetSkirt;
        GlobalPosition edge;
        internal bool wide;
        internal int serial,completedLong;
        internal float next;
        internal bool Routing(float now)=>pending||index<length||resetSkirt>now;
        internal void Clear(){
            serial++;index=length=0;next=0;resetSkirt=0;skirt=V.zero;wide=false;
            if(pending)pending=false;
        }
        internal void Retry(float now){
            length=0;stops++;
            if(!wide){wide=true;next=now+.06f;}
            else {next=now+1.54f;resetSkirt=now+36;}
        }
        internal void Save(V[] path,int n,float now){
            for(int i=0;i<n;i++)via[i]=path[n-i-1].ToGlobalPosition();
            index=0;length=n;pending=false;
            if(n>0){
                detours++;next=now+.2f;
                if(wide){completedLong++;resetSkirt=0;skirt=V.zero;}
            }
            else Retry(now);
        }
        // Local grids alone prefer the nearest face of a large hangar.
        // Follow a consistent tangent until the original route opens up.
        bool Contour(V a,V goal,float now,out V step){
            step=a;
            if(resetSkirt<=now)return false;
            V delta=Flat(goal-a);
            if(delta.sqrMagnitude<.125f)return false;
            V dir=delta.normalized;
            bool following=skirt.sqrMagnitude>.4f;
            if(following&&Flat(edge.ToLocalPosition()-a).sqrMagnitude>1.77f&&
                Footing.Leg(a,edge.ToLocalPosition(),out step))return true;
            V test=a+V.up*.895f;
            V normal=-dir;
            float length=Min(24,delta.magnitude);
            bool wall=(Physics.SphereCast(test,.19f,dir,out var hit,length,ray,QueryTriggerInteraction.Ignore)||
                Physics.Raycast(a+V.up*.237f,dir,out hit,length,PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore))&&
                Abs(hit.normal.y)<.718f;
            if(wall)normal=Flat(hit.normal).normalized;
            else {
                // A cambered verge or a crest can hide the far marker without
                // being a wall. Prefer a short, verified uphill diagonal.
                V side=new V(dir.z,0,-dir.x);
                if(following&&V.Dot(side,skirt)<0)side=-side;
                for(int j=0;j<6;j++){
                    float distance=Min(length,j<2?7.2f:j<4?5.1f:2.35f);
                    float angle=j<2?.49f:j<4?.94f:1.45f;
                    V q=a+(dir+side*((j&1)==0?angle:-angle)).normalized*distance;
                    if(!Footing.Leg(a,q,out var floor))continue;
                    if(Flat(floor-goal).sqrMagnitude+.32f>=delta.sqrMagnitude)continue;
                    around++;step=floor;skirt=Flat(step-a).normalized;edge=step.ToGlobalPosition();
                    return true;
                }
            }
            V tangent=new V(normal.z,0,-normal.x);
            if(following?V.Dot(skirt,tangent)<0:V.Dot(dir,tangent)<0)tangent=-tangent;
            float best=float.NegativeInfinity;
            for(int i=0;i<6;i++){
                int sign=i<3?1:-1;
                float along=i%3==0?11.6f:i%3==1?6.37f:3.14f;
                var dirSide=tangent*sign;
                var p=a+dirSide*along+normal*(i%3==2?1.87f:1.09f);
                float merit=along+V.Dot(dirSide,dir)*5.45f;
                if(following)merit+=V.Dot(dirSide,skirt)*13;
                // Even a clear view cannot improve this tangent. Equal
                // scores retain the first reachable option as before.
                const float clearBonus=19f;
                if(merit+clearBonus<=best||!Footing.Leg(a,p,out p))continue;
                if(!Physics.Linecast(p+V.up*.91f,goal+V.up*.91f,ray,QueryTriggerInteraction.Ignore)&&
                    !Physics.Linecast(p+V.up*.243f,goal+V.up*.243f,PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore))merit+=clearBonus;
                if(merit<=best)continue;
                best=merit;step=p;
            }
            if(best==float.NegativeInfinity)return false;
            around++;skirt=Flat(step-a).normalized;edge=step.ToGlobalPosition();return true;
        }
        // A clear stride can end deep inside a blind alley. Only pay for
        // lateral checks if a tall static face closes the lane ahead.
        static bool BlindAlley(V floor,V forward,float remaining){
            V eye=floor+V.up*1.32f;
            const QueryTriggerInteraction skip=QueryTriggerInteraction.Ignore;
            int mask=PhysicsLayers.StaticsMask;
            if(!Physics.Raycast(eye,forward,out var end,Min(10.8f,remaining-.7f),mask,skip)||
                V.Dot(end.normal,forward)>-.84f)return false;
            V side=new V(forward.z,0,-forward.x);
            return Physics.Raycast(eye,side,out var right,7.4f,mask,skip)&&V.Dot(right.normal,side)<-.84f&&
                Physics.Raycast(eye,-side,out var left,7.4f,mask,skip)&&V.Dot(left.normal,side)>.84f;
        }
        internal bool Steer(V from,V destination,float jump,float now,out V aim,float radius=.36f,Person runner=null,V? rejected=null,bool preview=false){
            var diff=Flat(destination-from);
            if(pending){
                // Keep the origin of an in-progress search. Only a new order
                // or actual displacement warrants throwing that work away.
                if(Flat(finish.ToLocalPosition()-destination).sqrMagnitude>32*32||
                   Flat(start.ToLocalPosition()-from).sqrMagnitude>5.5f*5.5f)Clear();
                else {aim=from;return false;}
            }
            if(length>0&&Flat(finish.ToLocalPosition()-destination).sqrMagnitude>32*32)length=0;
            while(index<length){
                V p=via[index].ToLocalPosition();
                if(Flat(p-from).sqrMagnitude<radius*radius){
                    // Keep walking into the corner until there is real clearance
                    // to move around it, rather than cutting the inside of a wall.
                    if(index+1==length||Flat(p-from).sqrMagnitude<.075f){index++;continue;}
                }
                if(index+1<length&&Footing.Leg(from,via[index+1].ToLocalPosition(),out var further)){
                    index++;aim=further;return true;
                }
                if(Footing.Leg(from,p,out aim))return true;
                // A compressed grid segment can miss a height break sampled by a
                // boot. Keep the walkable prefix instead of retrying that same grid.
                var legDelta=Flat(p-from);
                if(!wide&&legDelta.sqrMagnitude>4.6f*4.6f&&Abs(p.y-from.y)>1.15f){
                    V legDir=legDelta.normalized;
                    if(Footing.Leg(from,from+legDir*3.08f,out aim))return true;
                    if(resetSkirt<=now)resetSkirt=now+4;
                    if(Contour(from,p,now,out aim))return true;
                }
                // A trailing boot may be displaced by another person near
                // a corner. Rejoin the clear side of the same leg first.
                if(wide&&index+1<length){
                    var onward=via[index+1].ToLocalPosition();
                    V leg=Flat(p-from).normalized;
                    V across=new V(leg.z,0,-leg.x);
                    for(int a=0;a<4;a++){
                        V offset=across*((a&1)==0?1:-1)*(a<2?.83f:1.87f);
                        if(!Footing.Leg(from,p+offset,out V alternate)||!Footing.Leg(alternate,onward,out _))continue;
                        via[index]=alternate.ToGlobalPosition();aim=alternate;return true;
                    }
                }
                length=0;
                if(wide&&now>=next&&diff.sqrMagnitude>jump*jump){
                    Request(from,destination);aim=from;return false;
                }
            }
            float r=diff.magnitude;
            V first=from+diff*(r>jump?jump/r:1);
            // Reuse only this call's failed straight leg, with exactly
            // matching coordinates. Recheck after movement or a new tick.
            if((!rejected.HasValue||!first.Equals(rejected.Value))&&Footing.Leg(from,first,out aim)){
                if(preview&&r>jump+1.4f&&!wide&&now>=next&&Flight.action.trails.CanPreview&&
                    BlindAlley(aim,diff/r,r-jump)){
                    // Route from the entrance before committing the file.
                    // Use the same queue, collision checks and visit budget.
                    Request(from,destination);aim=from;return false;
                }
                if(resetSkirt>now){
                    // Check walkable ground rather than requiring an unobstructed
                    // view through a whole hill to an objective on its far side.
                    bool clear=r<=jump+.08f||Footing.Leg(aim,aim+diff*(Min(r-jump,9f)/r),out _);
                    if(clear){resetSkirt=0;skirt=V.zero;wide=false;}
                }
                if(resetSkirt<=now||skirt.sqrMagnitude<.4f)return true;
                // A clear first few metres may still lead back to the very
                // same wall. Keep the tangent until the end becomes visible.
                if(!Contour(from,destination,now,out var far))return true;
                aim=far;return true;
            }
            if(runner!=null&&r>1.23f&&runner.Over(from,diff/r,Min(r,jump+1.68f),out aim))return true;
            // Replan from the new clearing after moving around the corner.
            // Don't keep walking away for the full contour interval. Wall
            // following remains available if the wider path is still blocked.
            if(wide&&resetSkirt>now&&now>=next&&diff.sqrMagnitude>jump*jump&&
                Flat(start.ToLocalPosition()-from).sqrMagnitude>17*17){
                Request(from,destination);aim=from;return false;
            }
            if(Contour(from,destination,now,out aim))return true;
            if(!pending&&now>=next)Request(from,destination);
            aim=from;
            return false;
        }
        void Request(V from,V destination){
            start=from.ToGlobalPosition();
            finish=destination.ToGlobalPosition();
            pending=true;attempts++;serial++;
            Flight.action.trails.Offer(this);
        }
    }
    // One bounded search workspace per mission. A long wall can be explored
    // over successive frames without a burst of path queries per soldier.
    internal sealed class Trails {
        const int span=39,half=span/2,limit=span*span,origin=half*span+half;
        float side;
        int ticket;
        struct Tile {
            internal float cost,score;
            internal short prev,at;
            internal byte seen;
            internal float y;
        }
        readonly Tile[] tile=new Tile[limit];
        readonly int[] heap=new int[limit+1];
        readonly Queue<Trail> waiting=new Queue<Trail>(96);
        readonly V[] path=new V[32];
        Trail job;
        V source,forward,cross;
        float reach,best,credit;
        int length,explored,chosen;
        internal int visits,completed,blocked;
        // Never grow a backlog of speculative work behind active searches.
        internal bool CanPreview=>job==null&&waiting.Count<2;
        internal void Offer(Trail r){waiting.Enqueue(r);}
        V Point(int i){
            V p=source+(forward*(i/span-half)+cross*(i%span-half))*side;
            p.y+=tile[i].y;
            return p;
        }
        void Push(int i){
            int n=tile[i].at;
            if(n==0)n=++length;
            while(n>1&&tile[heap[n>>1]].score>tile[i].score){
                heap[n]=heap[n>>1];tile[heap[n]].at=(short)n;n>>=1;
            }
            heap[n]=i;tile[i].at=(short)n;
        }
        int Pop(){
            int top=heap[1],last=heap[length--];
            tile[top].at=0;
            if(length==0)return top;
            int n=1;
            while(n*2<=length){
                int j=n*2;
                if(j<length&&tile[heap[j+1]].score<tile[heap[j]].score)j++;
                if(tile[last].score<=tile[heap[j]].score)break;
                heap[n]=heap[j];tile[heap[n]].at=(short)n;n=j;
            }
            heap[n]=last;tile[last].at=(short)n;
            return top;
        }
        bool Next(){
            while(waiting.Count>0){
                var r=waiting.Dequeue();
                if(!r.pending)continue;
                job=r;ticket=r.serial;
                side=r.wide?5.43f:1.57f;
                Array.Clear(tile,0,limit);
                var line=Flat(job.finish-job.start);
                forward=line.normalized;
                cross=new V(forward.z,0,-forward.x);
                reach=Min((half-1)*side,line.magnitude);
                chosen=origin;best=reach;
                length=explored=0;
                Push(origin);return true;
            }
            return false;
        }
        void Visit(int i,int j,V at,bool diagonal){
            ref var b=ref tile[j];
            if(b.seen>=2)return;
            float next=tile[i].cost+(diagonal?1.41421356f:1)*side;
            if(b.seen==1&&next>=b.cost)return;
            V p=Point(j);
            if(b.seen==0){
                p.y=at.y;
                if(!Footing.Ground(p,job.wide?2.48f:diagonal?1.425f:1.113f,out p)||!Footing.Room(p)){
                    b.seen=3;return;
                }
                b.y=p.y-source.y;
            }
            next+=Abs(p.y-at.y)*.67f;
            if(b.seen==1&&next>=b.cost)return;
            V delta=p-at;
            if((tile[i].cost<.01f||Abs(delta.y)>.226f)&&Footing.Riser(at,delta))return;
            if(!Footing.Sweep(at,delta.normalized,delta.magnitude,.322f,out _))return;
            if(job.wide&&(!Footing.Ground((at+p)*.5f,1.29f,out var floor)||
               Abs(floor.y-(at.y+p.y)*.5f)>.72f))return;
            b.seen=1;b.prev=(short)i;b.cost=next;
            float h=Flat(p-source-forward*reach).magnitude;
            b.score=next+1.18f*h;
            if(h<best){best=h;chosen=j;}
            Push(j);
        }
        void Done(float now){
            int n=0;
            // Collapse runs of cells in the same direction. Do not cut
            // corners across a railing, building or the edge of a pier.
            if(chosen!=origin&&best<reach-.64f&&best<Max(side*1.3f,reach*(job.wide?.71f:.62f))){
                int v=chosen;
                while(v!=origin&&n<path.Length){
                    path[n++]=Point(v);
                    int prev=tile[v].prev,step=v-prev;
                    v=prev;
                    while(v!=origin&&v-tile[v].prev==step)v=tile[v].prev;
                }
                if(v!=origin)n=0;
            }
            if(n==0)blocked++;
            completed++;
            job.Save(path,n,now);
            job=null;
        }
        internal void Tick(float now,float dt){
            credit=Min(31,credit+1340*dt);
            while(credit>=1){
                if(job!=null&&(!job.pending||job.serial!=ticket))job=null;
                if(job==null&&!Next())break;
                source=job.start.ToLocalPosition();
                credit--;visits++;
                int i=Pop();
                tile[i].seen=2;explored++;
                int x=i%span,z=i/span;
                if(z>0&&z<span-1&&x>0&&x<span-1){
                    V p=Point(i);
                    for(int a=-1;a<=1;a++)for(int b=-1;b<=1;b++){
                        if(a==0&&b==0)continue;
                        Visit(i,i+a*span+b,p,a!=0&&b!=0);
                    }
                }
                if(best<side*.737f||length==0||explored>=(job.wide?1220:342))Done(now);
            }
            if(job==null&&waiting.Count==0)credit=0;
        }
    }
    internal sealed partial class Flight {
        internal readonly Trails trails=new Trails();
        internal static bool Personnel(RaycastHit hit){
            if(!action)return false;
            if(hit.collider.TryGetComponent<IDamageable>(out var part)&&part.GetUnit() is Container u&&action.outboard.ContainsKey(u))return true;
            return hit.rigidbody&&hit.rigidbody.TryGetComponent<Container>(out var box)&&action.outboard.ContainsKey(box);
        }
    }
}
