using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;
using static AH16N.Airborne.Person;

namespace AH16N.Airborne {
    internal sealed partial class LandingRoutes {
        // A road is not required for short cross-country trips. On longer
        // trips reason about the road islands and the two off-road legs
        // separately. Never ray march a straight line through the bay and
        // conclude that a connected objective is unreachable.
        static bool LandAt(V p,out V at,float normal=.74f){
            at=p;
            if(!PathfindingAgent.RaycastTerrain(p,out var h)||h.point.y<=Datum.LocalSeaY+.12f||h.normal.y<normal)return false;
            at=h.point;return true;
        }
        internal static bool Parking(V p,out V at){
            if(!LandAt(p,out at,.969f))return false;
            for(int i=0;i<4;i++){
                V axis=i<2?V.right:V.forward;
                if(!LandAt(at+axis*((i&1)==0?4.4f:-4.4f),out var corner,.95f)||Abs(corner.y-at.y)>1.16f)return false;
            }
            return true;
        }
        // Command-time probe only. A squad crossing a dry field within
        // its objective should not detour via the nearest vehicle entrance.
        // Local steering still owns obstacle, danger and foot placement checks.
        // A level road shelf is often narrower than the square used by the
        // parking search. Only accept it when the actual, already aligned
        // vehicle has supporting terrain along its wheels and exit apron.
        internal static bool SupportedBay(V p,V direction,float length,out V at){
            if(!LandAt(p,out at,.973f))return false;
            V forward=Flat(direction).normalized;
            if(forward.sqrMagnitude<.95f)return false;
            V across=new V(forward.z,0,-forward.x);
            float extent=Clamp(length*.5f,2.6f,7.3f);
            for(int i=-2;i<=2;i++){
                V axis=at+forward*(i*extent*.5f);
                for(int side=-1;side<=1;side+=2){
                    if(!LandAt(axis+across*(side*1.84f),out V contact,.95f)||
                       Abs(contact.y-at.y)>.32f+extent*(.116f*Abs(i)))return false;
                    if(i>0)continue;
                    if(!LandAt(axis+across*(side*2.87f),out V clear,.91f)||Abs(clear.y-contact.y)>.33f)return false;
                }
            }
            return LandAt(at-forward*(extent+1.6f),out V behind,.925f)&&Abs(behind.y-at.y)<extent*.22f+.38f;
        }

        internal static bool FootPass(V from,V to){
            float length=Flat(to-from).magnitude;
            if(length>1140f||!LandAt(from,out V prev,.74f))return false;
            int n=Max(1,CeilToInt(length/9f));
            float rise=.48f*length/n+.32f;
            for(int i=1;i<=n;i++){
                if(!LandAt(V.LerpUnclamped(from,to,(float)i/n),out V h,.809f)||Abs(prev.y-h.y)>rise)return false;
                prev=h;
            }
            return true;
        }
        // At some junctions the native road index advances to the next
        // link well before the vehicle clears the deck. Check the physical
        // route when issuing an order, retaining only that span while queued.
        internal static bool OnSpan(RoadPathfinding.Road link,V here){
            if(link==null||!link.IsBridge()||link.startNode==null||link.endNode==null)return false;
            V a=link.startNode.position.ToLocalPosition();
            V b=link.endNode.position.ToLocalPosition();
            V axis=Flat(b-a);
            float along=V.Dot(here-a,axis);
            if(along<0f||along>axis.sqrMagnitude)return false;
            var points=link.points;
            int n=points.Count;
            if(n<2)return Flat(here-a-axis*(along/Max(.001f,axis.sqrMagnitude))).sqrMagnitude<16*16;
            V previous=points[0].ToLocalPosition();
            for(int i=1;i<n;i++){
                V next=points[i].ToLocalPosition();
                V step=Flat(next-previous),delta=Flat(here-previous);
                float ratio=Clamp01(V.Dot(delta,step)/Max(.001f,step.sqrMagnitude));
                if((delta-step*ratio).sqrMagnitude<16*16)return true;
                previous=next;
            }
            return false;
        }
        internal static RoadPathfinding.Road Deck(V at){
            var level=NetworkSceneSingleton<LevelInfo>.i;
            var net=level?level.roadNetwork:null;
            if(net!=null&&net.roads!=null)foreach(var r in net.roads)
                if(OnSpan(r,at))return r;
            return null;
        }

        // A new order issued over water is evaluated from the dry end
        // of the current intact bridge. The driver keeps its old course
        // until clear of the span. No open-water shortcut is added.
        internal static bool ExitBank(RoadPathfinding.Road span,V heading,out V start){
            start=default;
            if(span==null||span.length>=1000000f||!span.IsBridge()||span.startNode==null||span.endNode==null)return false;
            V a=span.startNode.position.ToLocalPosition(),b=span.endNode.position.ToLocalPosition();
            V axis=Flat(b-a).normalized;
            if(axis.sqrMagnitude<.9f)return false;
            bool forward=V.Dot(axis,heading)>=0;
            V bank=forward?b:a;
            if(!forward)axis=-axis;
            for(int i=0;i<=12;i++)if(LandAt(bank+axis*(i*4),out start,.75f))return true;
            return false;
        }
        internal static bool DriveLeg(V from,V to){
            float length=Flat(to-from).magnitude;
            if(length<4)return true;
            int steps=Clamp(CeilToInt(length/8),2,156);
            float maxRise=.39f*length/steps+.44f;
            if(!LandAt(from,out V prior,.78f))return false;
            for(int i=1;i<=steps;i++){
                var p=V.LerpUnclamped(from,to,(float)i/steps);
                if(!LandAt(p,out V floor,.861f)||Abs(prior.y-floor.y)>maxRise)return false;
                prior=floor;
            }
            return true;
        }
        // A long road can pass close to the pin while its nearest junction
        // is several valleys away. Cache the planar extents once. Identify a
        // real adjacent link before testing the last unpaved stretch.
        struct RoadRange {
            internal float west,east,south,north;
            internal RoadPathfinding.Road road;
            internal RoadRange(RoadPathfinding.Road r){
                road=r;west=south=float.MaxValue;east=north=float.MinValue;
                foreach(var p in r.points){
                    west=Min(west,p.x);east=Max(east,p.x);
                    south=Min(south,p.z);north=Max(north,p.z);
                }
            }
        }
        RoadRange[] extent;
        bool AccessRoad(V pos,out V on,out int island){
            island=-1;on=pos;
            if(roads==null||parent==null)return false;
            if(extent==null){
                extent=new RoadRange[roads.roads.Count];
                int j=0;
                foreach(var r in roads.roads)extent[j++]=new RoadRange(r);
            }
            var at=pos.ToGlobalPosition();
            GlobalPosition p=at;
            float best=1300f*1300;
            int node=-1;
            for(int i=0;i<extent.Length;i++){
                ref var box=ref extent[i];
                float x=at.x<box.west?box.west-at.x:at.x>box.east?at.x-box.east:0;
                float z=at.z<box.south?box.south-at.z:at.z>box.north?at.z-box.north:0;
                if(x*x+z*z>=best)continue;
                var link=box.road;
                // A bridge link also owns the approach lanes on dry ground.
                // Use its connected component. The actual dismount still
                // needs dry terrain, grade and wheelbase checks below.
                if(link.length>=1000000f||link.startNode==null||(uint)link.startNode.id>=parent.Length)continue;
                var pts=link.points;
                for(int k=0;k<pts.Count;k++){
                    var pt=pts[k];
                    float dx=pt.x-at.x,dz=pt.z-at.z;
                    float d=dx*dx+dz*dz;
                    if(d>=best)continue;
                    float dy=pt.y-at.y;
                    d+=dy*dy;
                    if(d<best){best=d;p=pt;node=link.startNode.id;}
                }
                if(best<.04f)break;
            }
            if(node<0)return false;
            on=p.ToLocalPosition();island=Group(node);
            return true;
        }
        // A pin on a winding pass may land on the only bend too
        // steep for a vehicle. Search open road on the same network.
        // Uneven road shoulders between the native graph samples. Only used
        // after ordinary stopping places fail, never on a bridge or in water.
        bool BetweenStops(V target,int island,float limit,out V best){
            best=default;
            if(extent==null)return false;
            GlobalPosition at=target.ToGlobalPosition();
            float score=limit*limit;bool found=false;
            int budget=128;
            for(int i=0;i<extent.Length;i++){
                ref var box=ref extent[i];
                if(at.x<box.west-limit||at.x>box.east+limit||at.z<box.south-limit||at.z>box.north+limit)continue;
                var road=box.road;
                if(road.length>=1000000f||road.IsBridge()||road.startNode==null||
                   (uint)road.startNode.id>=parent.Length||Group(road.startNode.id)!=island)continue;
                var points=road.points;
                for(int k=1;k<points.Count;k++){
                    V from=points[k-1]-at, leg=points[k]-points[k-1];
                    float sq=leg.sqrMagnitude;
                    if(sq<2.25f)continue;
                    float u=Clamp01(-V.Dot(from,leg)/sq);
                    if((from+leg*u).sqrMagnitude>=score)continue;
                    int n=Clamp(CeilToInt(Sqrt(sq)*.25f),2,12);
                    for(int j=1;j<n;j++){
                        V d=from+leg*((float)j/n);
                        float cost=d.sqrMagnitude;
                        if(cost>=score)continue;
                        if(--budget<0)return found;
                        V spot=target+d;
                        if(!Parking(spot,out V p)||Abs(p.y-spot.y)>2.1f||!FootPass(p,target)||
                           !DryLine(p,target)||!WalkIn(p,target))continue;
                        best=p;found=true;score=cost;
                    }
                }
            }
            return found;
        }

        bool FindPullOff(V target,int island,float limit,out V best){
            best=default;
            if(extent==null)return false;
            GlobalPosition at=target.ToGlobalPosition();
            float score=limit*limit;bool found=false;
            for(int i=0;i<extent.Length;i++){
                ref var box=ref extent[i];
                if(at.x<box.west-limit||at.x>box.east+limit||at.z<box.south-limit||at.z>box.north+limit)continue;
                var link=box.road;
                if(link.length>=1000000f||link.IsBridge()||link.startNode==null||
                   (uint)link.startNode.id>=parent.Length||Group(link.startNode.id)!=island)continue;
                foreach(var pt in link.points){
                    V d=pt-at;
                    float cost=d.sqrMagnitude;
                    if(cost>=score||!Parking(pt.ToLocalPosition(),out var p)||Abs(p.y-target.y-d.y)>3.5f||
                       !FootPass(p,target)||!DryLine(p,target)||!WalkIn(p,target))continue;
                    best=p;found=true;score=cost;
                }
            }
            return found;
        }
        internal static bool WalkIn(V roadside,V request){
            // Native roads can sit on a raised bank only one or two metres wide.
            // Sample at stride spacing here, only for a proposed walk from the road.
            int steps=Clamp(CeilToInt(Flat(roadside-request).magnitude/1.42f),2,225);
            V prior=roadside;
            for(int i=1;i<=steps;i++){
                if(!LandAt(V.LerpUnclamped(roadside,request,(float)i/steps),out V h,.79f)||
                   Abs(h.y-prior.y)>Flat(h-prior).magnitude*.545f+.233f)return false;
                prior=h;
            }
            return true;
        }
        // Around cuts in hills, the shortest pedestrian path often crosses
        // a vertical face. Check both legs of a small dogleg on dry ground.
        // Only called for a stalled drop or for a rejected approach.
        internal static bool FootTurn(V at,V pin,V shoulder,out V step){
            step=default;
            V line=Flat(pin-at);
            float len=line.magnitude;
            if(len<19f||len>220f||!LandAt(at,out V baseAt,.872f))return false;
            V across=new V(line.z,0,-line.x);across/=len;
            for(int i=-1;i<12;i++){
                float f=i<4?.43f:i<8?.21f:.69f;
                float w=(i%4<2?1:-1)*Min(len*.42f,(i&1)==0?16:36);
                V q=i<0?shoulder:baseAt+line*f+across*w;
                float a=Flat(q-baseAt).magnitude,b=Flat(pin-q).magnitude;
                if(a<5||b<5||a+b>len+67f||!LandAt(q,out var floor,.85f))continue;
                if(!FootPass(baseAt,floor)||!FootPass(floor,pin)||
                   !WalkIn(baseAt,floor)||!WalkIn(floor,pin))continue;
                step=floor;return true;
            }
            return false;
        }
        internal bool ParkAlongRoad(V at,V pin,float reach,out V goal){
            goal=default;
            if(!AccessRoad(at,out var near,out int island)||!DriveLeg(at,near))return false;
            return FindPullOff(pin,island,reach,out goal)&&Flat(goal-at).sqrMagnitude>12f*12f;
        }
        // Called on assignment, never per troop or per physics tick.
        // A short road cutting can sit entirely between the eight-metre
        // samples in DriveLeg. Test the actual departure from the road before
        // sending a vehicle to an otherwise attractive hilltop.
        static bool RoadLip(V start,V goal){
            V d=Flat(goal-start);float length=d.magnitude;
            if(length<7f)return true;
            if(!LandAt(start,out V prior,.86f))return false;
            int n=Min(CeilToInt(length/1.19f),15);
            V step=d*(Min(17f,length)/(length*n));
            float rise=step.magnitude*.404f+.14f;
            for(int i=1;i<=n;i++){
                if(!LandAt(start+step*i,out V h,.86f)||Abs(h.y-prior.y)>rise)return false;
                prior=h;
            }
            return true;
        }

        // Four boarding places can fit on a narrow straight section but not
        // at the nearest node. Sample along the pavement, avoiding the waiting
        // team, and validate the return walk from either direction.
        bool MeetOnRoad(V target,V roadside,V origin,int island,out V stop){
            stop=default;
            V axis=Flat(target-origin).normalized;
            if(axis.sqrMagnitude<.95f)return false;
            float near=Flat(target-roadside).magnitude;
            if(near>45)return false;
            for(int k=0;k<8;k++){
                float gap=12+(k/2)*9f;
                V probe=roadside+axis*((k&1)==0?-gap:gap);
                if(!AccessRoad(probe,out V pt,out int side)||side!=island||
                   Flat(pt-probe).sqrMagnitude>12*12||Deck(pt)!=null)continue;
                V along=Flat(pt-roadside);
                if(along.sqrMagnitude<5*5)continue;
                for(int j=0;j<5;j++){
                    V p=pt-along*(j*.14f);
                    if(Flat(p-target).sqrMagnitude<10*10||!Parking(p,out V park)||
                       Abs(park.y-p.y)>1.75f||!DryLine(park,target)||!WalkIn(park,target))continue;
                    stop=park;return true;
                }
            }
            return RoadsidePickup(target,origin,island,out stop);
        }

        // A narrow mountain road often lies across the vehicle-to-squad
        // bearing. Look along the actual centreline before giving up. Test the
        // space around both doors, not just the height of the road node.
        bool RoadsidePickup(V pin,V origin,int island,out V stop){
            stop=default;
            if(extent==null)return false;
            var center=pin.ToGlobalPosition();
            int budget=24;
            float best=float.MaxValue;
            for(int i=0;i<extent.Length;i++){
                ref var box=ref extent[i];
                if(center.x<box.west-65||center.x>box.east+65||
                   center.z<box.south-65||center.z>box.north+65)continue;
                var r=box.road;
                if(r.length>=1000000f||r.IsBridge()||r.startNode==null||
                   (uint)r.startNode.id>=parent.Length||Group(r.startNode.id)!=island)continue;
                var points=r.points;
                for(int k=1;k<points.Count;k++){
                    V begin=points[k-1]-center,end=points[k]-center;
                    V axis=Flat(end-begin);
                    float sq=axis.sqrMagnitude;
                    if(sq<.64f)continue;
                    float u=Clamp01(-V.Dot(begin,axis)/sq);
                    if((begin+(end-begin)*u).sqrMagnitude>65*65)continue;
                    axis/=Sqrt(sq);
                    if(V.Dot(axis,pin-origin)<0)axis=-axis;
                    for(int j=0;j<3;j++){
                        V d=V.LerpUnclamped(begin,end,j/3f);
                        float away=Flat(d).sqrMagnitude;
                        if(away<14*14||away>65*65)continue;
                        float score=away+Max(0,V.Dot(d,axis))*28;
                        if(score>=best)continue;
                        if(--budget<0)return best<float.MaxValue;
                        V probe=pin+d;
                        if(!SupportedBay(probe,axis,12f,out var p)||Abs(p.y-probe.y)>1.66f||
                           Deck(p)!=null||!DryLine(p,pin)||!FootPass(p,pin)||!WalkIn(p,pin))continue;
                        best=score;stop=p;
                    }
                }
            }
            return best<float.MaxValue;
        }

        internal bool Approach(V start,V marker,float margin,float zone,out V stop,out bool finishOnFoot,bool staged=false)=>
            PlanApproach(start,marker,margin,zone,out stop,out finishOnFoot,false,staged);
        internal bool Rendezvous(V start,V marker,out V stop)=>
            PlanApproach(start,marker,29f,0,out stop,out _,true);
        bool PlanApproach(V start,V marker,float margin,float zone,out V stop,out bool finishOnFoot,bool pickup,bool staged=false){
            stop=start;finishOnFoot=false;
            if(!LandAt(start,out var origin,.67f))return false;
            bool field=zone>1;
            if(!LandAt(marker,out V request,.5f)){
                if(!field)return false;
                request=marker;
            }
            V delta=Flat(origin-request);
            float length=delta.magnitude;
            V back=length>.1f?delta/length:V.forward;
            V lateral=V.Cross(V.up,back);
            var info=NetworkSceneSingleton<LevelInfo>.i;
            var net=info?info.roadNetwork:null;
            bool paved=net!=null&&net.nodes!=null&&net.nodes.Count>0&&net.roads.Count>0;
            if(paved)Islands(net);
            int entry=-1,exit=-1;
            V first=origin,end=request;
            bool fromRoad=paved&&AccessRoad(origin,out first,out entry);
            bool toRoad=paved&&AccessRoad(request,out end,out exit);
            bool connected=fromRoad&&toRoad&&entry==exit;
            if(fromRoad&&toRoad&&!connected&&length>160)return false;
            if(length>1600&&!connected&&!field)return false;
            // Retain the selected point for the dismount order. Choose a
            // nearby even patch for the actual vehicle's wheelbase.
            int attempts=field?15:13;
            for(int i=0;i<attempts;i++){
                V probe=request;
                if(i==0)probe+=back*Min(length,margin);
                else if(staged){
                    // Same bank first. Search shallow shoulders in both directions
                    // before trying a wider bend. Never put the fallback on the far side.
                    int pair=(i-1)/2;
                    float angle=(pair<3?13f+pair*15f:8f+(pair-3)*13f)*((i&1)==0?1:-1);
                    float r=Min(length,margin+(pair<3?0:pair<5?19f:34f));
                    probe+=Quaternion.AngleAxis(angle,V.up)*back*r;
                }else if(field){
                    float r=Min(190f,zone*.53f)*(i<5?.43f:1f);
                    probe+=Quaternion.AngleAxis((i-1)*137.5078f,V.up)*back*r;
                }else{
                    float r=i<=4?15:i<=8?26:35;
                    int j=(i-1)%4;
                    probe+=(j==0?back:j==1?lateral:j==2?-lateral:-back)*r;
                }
                if(!Parking(probe,out var p))continue;
                if(!field&&i>0&&!DryLine(request,p))continue;
                if(staged&&!FootPass(p,request))continue;
                V roadEnd=end;int side=exit;
                bool joined=connected;
                if(field&&i!=0&&fromRoad){
                    joined=AccessRoad(p,out roadEnd,out side)&&side==entry;
                }
                if(!joined||length<Flat(p-roadEnd).magnitude+8f){
                    if(length>1600||!DriveLeg(origin,p))continue;
                }else{
                    if(!DriveLeg(first,origin)||!DriveLeg(roadEnd,p))continue;
                    if(!field&&Flat(roadEnd-p).sqrMagnitude>28*28&&!RoadLip(roadEnd,p))continue;
                }
                stop=p;return true;
            }
            // A grade that is too steep for the truck can still be
            // walkable. Reject open water and sheer cliffs outright.
            // On a small, heavily defended objective the nearest road to the
            // center can be inside the threat ring. Search at the intended
            // stop first. Require a connected road and a dry walk to the flag.
            if(staged&&fromRoad&&margin>zone*.67f&&DriveLeg(first,origin)){
                float stand=Min(length,margin);
                var shoulder=request+back*stand;
                if(FindPullOff(shoulder,entry,Min(stand*.27f,45f),out var nearby)&&
                   FootPass(nearby,request)){
                    stop=nearby;finishOnFoot=true;return true;
                }
            }
            float limit=field?Min(300f,zone*.67f):pickup?136f:225f;
            if(!connected||Flat(end-request).sqrMagnitude>limit*limit)return false;
            if(!DriveLeg(first,origin))return false;
            // A valid destination on a hill may be closest to a bend that
            // cannot fit a vehicle. Check the next parking bay on the same
            // connected network. A dry route on foot is still required.
            if(!Parking(end,out var roadside)||!DryLine(roadside,request)||!field&&!WalkIn(roadside,request)){
                if(pickup&&MeetOnRoad(request,end,origin,entry,out stop)){
                    finishOnFoot=true;return true;
                }
                if(!FindPullOff(request,entry,limit,out roadside)&&!BetweenStops(request,entry,limit,out roadside)){
                    if(field||!Parking(end,out roadside)||!FootTurn(roadside,request,roadside,out _))return false;
                }
            }
            if(staged){
                var near=Flat(roadside-request);
                float r=near.magnitude;
                if(r>margin+55f||V.Dot(near,back)<Min(length,margin)*.67f||!FootPass(roadside,request))return false;
            }
            stop=roadside;finishOnFoot=true;
            return true;
        }
    }
}
