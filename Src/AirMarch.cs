using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
using static AH16N.Airborne.Person;

namespace AH16N.Airborne {
    internal sealed partial class Flight {
        // Adjacent guides can share a long terrain probe for this order.
        // The per-team obstacle solver and bridge steering remain independent.
        GlobalPosition walkStart,walkEnd;
        float walkUntil=-1;
        FactionHQ walkSide;
        internal bool ColumnPass(V from,V to,FactionHQ side,float now){
            if(now<=walkUntil&&walkSide==side&&(walkEnd.ToLocalPosition()-to).sqrMagnitude<.01f){
                var origin=walkStart.ToLocalPosition();
                if((origin-from).sqrMagnitude<=16*16&&LandingRoutes.FootPass(from,origin))return true;
            }
            if(!LandingRoutes.FootPass(from,to))return false;
            walkStart=from.ToGlobalPosition();walkEnd=to.ToGlobalPosition();
            walkSide=side;walkUntil=now+.85f;
            return true;
        }
    }

    internal sealed partial class Team {
        internal readonly Trail route=new Trail();
        internal bool formed,secured;
        internal int advances,redirections;
        internal float distanceLeft,firstField=-1;
        internal GlobalPosition bound;
        internal V line;
        V pendingLine;
        float lineSince;
        // The guide takes the next corner immediately. A short sideways
        // obstacle probe should not swing all trailing slots across the file.
        // Preserve the file axis until the bend persists or the route opens.
        void MarchAxis(V leg,float now){
            if(leg.sqrMagnitude<=.36f)return;
            V course=leg.normalized;
            if(moving&&distanceLeft>7.5f&&leg.sqrMagnitude<18f&&
               V.Dot(course,line)<.38f&&V.Dot(course,push)<.46f){
                if(V.Dot(pendingLine,course)<.76f){
                    pendingLine=course;lineSince=now;
                }
                if(now-lineSince<1.08f)return;
            }
            line=course;pendingLine=V.zero;
        }
        internal bool moving,heldUp,rallyCrew;
        float reformBy;
        internal V deploymentSlot;
        // Multiple details on the same marker approach separate pieces of
        // ground. Keep the original marker for targeting and re-tasking.
        V SlotAt(Goal point,Deck unloading){
            var ctrl=Flight.action;
            if(!ctrl||!point.fixedPoint||point.field||point.target)return V.zero;
            // Assign separate places on concentric rings. The old strip
            // could leave the fourth element 13 m from a precision click,
            // and repeated orders could reserve the same place twice.
            V p=point.At;
            // The aircraft occupies the marker at touchdown. A route from
            // beneath the hull rejects every slot. Check the last stretch
            // beside the hull. Earlier files take the more distant posts.
            V aft=V.zero;
            if(unloading&&unloading.walkOut&&unloading.cabin==Cabin.Tarantula&&
                point.task==Directive.Defend&&origin){
                V delta=p-origin.transform.position;
                if(Abs(delta.y)<8f&&Flat(delta).sqrMagnitude<9f)
                    aft=-Flat(origin.transform.forward).normalized;
            }
            bool ramp=aft.sqrMagnitude>.5f;
            V across=new V(aft.z,0,-aft.x);
            int firstBand=ramp?Min(2,Max(0,unloading.queued-1)/8):0;
            int slot=0;
            for(int ring=ramp?1:0;ring<(ramp?2:9);ring++){
                int count=Max(1,6*ring);
                for(int j=0;j<count;j++,slot++){
                    V offset;
                    if(ramp){
                        float side=(j&1)==0?1:-1;
                        int band=(j/2+firstBand)%3;
                        // Stay clear of the gears and leave a clear ramp aisle.
                        offset=across*(side*(band==1?8.6f:5.1f))+aft*((1-band)*6.6f);
                    }else{
                        float angle=(j+(ring%2)*.5f)*2*PI/count;
                        offset=new V(Cos(angle),0,Sin(angle))*(ring*7.18f);
                    }
                    bool used=false;
                    foreach(var g in ctrl.groups){
                        if(g==this||g.faction!=faction||g.order!=Instruction.Advance||!g.goal.fixedPoint||
                            g.goal.field||g.goal.target||Flat(g.goal.marker-point.marker).sqrMagnitude>9)continue;
                        if(Flat((g.goal.marker-point.marker)+g.deploymentSlot-offset).sqrMagnitude<6.62f*6.62f&&
                           (g.Released||point.task==Directive.Defend&&g.goal.task==Directive.Defend&&
                            origin&&origin==g.origin&&dispatchAt>=0&&dispatchAt==g.dispatchAt)){
                            used=true;break;
                        }
                    }
                    if(used)continue;
                    if(ramp){
                        V entry=p+offset+aft*2.6f;
                        if(Footing.Ground(entry,.8f,out var start)&&Footing.Leg(start,p+offset,out var post,.36f)&&
                            Abs(post.y-p.y)<.6f)return offset;
                    }else if(slot==0||Footing.Leg(p,p+offset,out _,.36f))return offset;
                    // Avoid scanning a whole grid if someone clicked a roof.
                    if(slot>24)return V.zero;
                }
            }
            return V.zero;
        }
        Person guide,wingLeader,leftWing,rightWing;
        // Choose the outside walkers once on each approach. Swapping the
        // slots every time two people pass would create a weave.
        void OpenFile(V side){
            wingLeader=guide;leftWing=rightWing=null;
            float low=float.PositiveInfinity,high=float.NegativeInfinity;
            foreach(var p in members){
                if(p==guide||!Valid(p)||goal.footOrder&&p.directControlled)continue;
                float x=V.Dot(Flat(p.boots-guide.boots),side);
                if(x<low){leftWing=p;low=x;}
                if(x>=high){rightWing=p;high=x;}
            }
            if(leftWing==rightWing){
                if(low>0)leftWing=null;else rightWing=null;
            }
        }
        // Short, world-stable record of ground actually covered. A trailing
        // member can round the same corner without planning a different lap.
        const int trackMask=31;
        readonly GlobalPosition[] passage=new GlobalPosition[trackMask+1];
        int trackSamples,trackLast,trackNumber;
        void SavePassage(){
            if(trackSamples>0){
                float r=Flat(guide.boots-passage[trackLast]).sqrMagnitude;
                if(r<2.68f*2.68f)return;
                if(r>10*10)trackSamples=0;
            }
            trackLast=(trackLast+1)&trackMask;
            passage[trackLast]=guide.boots;trackNumber++;
            trackSamples=Min(trackMask+1,trackSamples+1);
        }
        bool FollowCorner(Person p,out V to){
            to=V.zero;
            if(trackSamples<2)return false;
            int checks=0;
            for(int i=0;i<trackSamples-1;i++){
                if(trackNumber-i<p.lastPassage)return false;
                var at=passage[(trackLast-i)&trackMask];
                float r=Flat(at-p.boots).sqrMagnitude;
                if(r>13*13)continue;
                if(r<1.34f*1.34f){p.lastPassage=trackNumber-i+1;return false;}
                if(checks++==4)return false;
                // Never drag a soldier back through an already visited bend.
                if(!Footing.Leg(p.point,at.ToLocalPosition(),out to,.315f))continue;
                p.lastPassage=trackNumber-i;
                return true;
            }
            return false;
        }
        int watchFile;
        float dispatchAt=-100,changeFile,chooseRoute,roadAfter,arrivedAt,blockAt,previewAfter;
        GlobalPosition approach;
        bool comingIn,road;
        internal float bendUntil;
        internal GlobalPosition bendThrough;
        PathfindingAgent driver;
        Unit driverBody;

        // In open ground each pair of ranks clears on opposite sides of
        // the beach. Aim one step ahead through the usual terrain solver.
        // Let the normal route take over at a bottleneck or on a new order.
        GlobalPosition shoreMouth;
        V shoreAxis;
        float shoreOffset;
        internal void SetShoreLane(V mouth,V target,int row,int teams){
            V d=Flat(target-mouth);
            if(d.sqrMagnitude<52f*52f)return;
            shoreMouth=mouth.ToGlobalPosition();
            shoreAxis=d.normalized;
            int n=Min(4,teams-(row&~3));
            float width=n==3?9.6f:n==2?6.7f:4.9f+9.2f*((row&3)/2);
            shoreOffset=n==1||n==3&&(row&3)==0?.01f:
                (row%2==0?-width:width);
        }
        internal bool InExitFile(V at){
            if(shoreOffset==0)return false;
            var along=Flat(at-shoreMouth.ToLocalPosition());
            return V.Dot(along,shoreAxis)<22f&&
                Abs(along.x*shoreAxis.z-along.z*shoreAxis.x)<4.9f;
        }
        V ClearBeach(V at,V routePoint,float now){
            V leg=Flat(at-shoreMouth.ToLocalPosition());
            float along=V.Dot(leg,shoreAxis);
            if(distanceLeft<39f||along>94f||now>dispatchAt+46f||V.Dot(push,shoreAxis)<.73f){
                shoreOffset=0;return routePoint;
            }
            // A pending contour is normal at a barrier. Let it finish without
            // permanently collapsing every team onto the same centre line.
            if(heldUp||route.pending||guide.regaining||bendUntil>now)return routePoint;
            // Keep a free lane while the fire team bounds. Pressure changes
            // who moves, not the axis of every file on the same beach.
            if((alarm>now||working)&&along>58f)return routePoint;
            V across=new V(shoreAxis.z,0,-shoreAxis.x);
            float correction=shoreOffset-V.Dot(leg,across);
            float peel=Clamp(correction,-9.8f,9.8f);
            return at+shoreAxis*16f+across*peel;
        }
        internal void BeginOrder(Instruction action,Deck owner,Goal next){
            // Player retasking supersedes the editor route, including future triggers.
            rendezvous=null;script=null;guardPost=false;
            shoreOffset=0;
            bool deploying=action==Instruction.Dispatch;
            if(deploying){
                // A second row leaving the same aircraft does not replace
                // an order already given to its lead pair on the ground.
                foreach(var p in members)if(p!=null&&p.state!=State.Gone&&!p.on)return;
                if(owner&&dispatchAt==owner.signal)return;
                dispatchAt=owner?owner.signal:Time.time;
                origin=owner?owner.plane:origin;
                formed=false;firstField=-1;
            }
            else redirections++;
            footLeader=null;
            ClearFollow();lastCarrier=null;
            inbound?.Cancel(this);
            order=deploying?Instruction.Advance:action;
            recall=order==Instruction.Recall?owner:null;
            bool coverHere=order==Instruction.Advance&&next.priority;
            if(coverHere)order=Instruction.Hold;
            if(order==Instruction.Hold&&!coverHere)goal=new Goal{footOrder=next.footOrder};
            else goal=next;
            resolveEnemyAt=goal.missionTarget!=null&&goal.target?-1:0;
            if(goal.field&&goal.field.CurrentHQ!=faction)goal.contested=true;
            if(order==Instruction.Advance&&!goal.field&&!goal.fixedPoint)order=Instruction.Hold;
            deploymentSlot=order==Instruction.Advance?SlotAt(goal,deploying?owner:null):V.zero;
            chooseRoute=nextPlan=roadAfter=changeFile=arrivedAt=previewAfter=0;
            push=line=pendingLine=V.zero;watching=accepting=false;pressureBreak=0;
            wingLeader=leftWing=rightWing=null;
            road=secured=moving=comingIn=heldUp=false;bendUntil=0;
            askedMove=order==Instruction.Advance;
            sawHostileFlag=false;
            route.Clear();trackSamples=0;
            rallyCrew=!deploying&&pair!=null&&pair.Live&&order==Instruction.Advance&&goal.fixedPoint&&
                !goal.field&&!goal.target&&Flat(goal.marker-pair.gun.boots).sqrMagnitude<34*34;
            reformBy=Time.time+24;
            if(!deploying){
                if(pair!=null&&pair.Busy&&order!=Instruction.Hold&&!(next.footOrder&&pair.gun.directControlled)&&
                    !(rallyCrew&&pair.cart&&(pair.CanFire||pair.Walk)))pair.Finish(Time.time);
                foreach(var p in members)if(p!=null&&!(next.footOrder&&p.directControlled))p.NewOrder();
            }
        }
        bool Valid(Person p)=>FieldEligible(p)&&!FieldMedical.Busy(p);
        bool FieldEligible(Person p)=>p!=null&&p.state==State.Field&&p.body&&!p.body.disabled&&!p.on;
        Person Front(){
            // Use a physical member of the larger group as the path origin.
            // The mean position of separated jumpers can fall inside a wall.
            Person lead=chief;
            float best=float.PositiveInfinity;
            foreach(var p in members){
                if(!Valid(p)||goal.footOrder&&p.directControlled)continue;
                float dr=Flat(p.boots-center).sqrMagnitude;
                if(p==guide)dr*=.64f;
                if(p.stationKeeping||p.collect!=null||p.selectedTube!=null)dr+=169;
                if(dr>=best)continue;
                best=dr;lead=p;
            }
            return lead;
        }
        float secureRadius;
        V TakeCenter(V foot,V middle,float radius){
            // Spread the teams around the centre. If the actual flag is a
            // hangar, water or a wall, choose a nearby standable patch once,
            // not a new direction every plan tick.
            var entry=Flat(foot-middle);
            var axis=entry.sqrMagnitude>1?entry.normalized:V.forward;
            float inner=Clamp(radius*.044f,4.5f,18f);
            V best=middle;
            secureRadius=Min(radius*.8f,Max(inner+14f,23f));
            for(int k=0;k<18;k++){
                float r=Min(radius*.61f,inner*(k<6?.65f+.26f*(id%3):k<12?1.48f:2.14f));
                float angle=Repeat((id%9)*137.5077f+(k%6)*60,360);
                V probe=middle+Q.AngleAxis(angle,V.up)*axis*r;
                if(!PathfindingAgent.RaycastTerrain(probe,out var hit)||hit.point.y<=Datum.LocalSeaY+.1f||hit.normal.y<.795f||
                    !TerrainFit.Place(hit.point,.51f,1.74f))continue;
                best=hit.point;
                bool inUse=false;
                foreach(var other in Flight.action.groups){
                    if(other==this||other.faction!=faction||other.goal.field!=goal.field||!other.comingIn||
                        other.order!=Instruction.Advance)continue;
                    if(Flat(other.approach.ToLocalPosition()-best).sqrMagnitude<6.2f*6.2f){inUse=true;break;}
                }
                if(!inUse)break;
            }
            secureRadius=Min(.85f*radius,Max(secureRadius,Flat(best-middle).magnitude+11f));
            return best;
        }
        V GoalPosition(V foot,float now){
            var f=goal.field;
            if(f&&f.center){
                float r=Max(2,f.SavedAirbase.CaptureRange);
                V middle=f.center.position;
                if(!comingIn){
                    approach=TakeCenter(foot,middle,r).ToGlobalPosition();
                    comingIn=true;
                }
                if(f.CurrentHQ==faction){
                    if(!secured){
                        secured=true;
                        FlagRaised(now);
                        if(Flat(foot-middle).sqrMagnitude<r*r){
                            // Ownership can flip long before the team reaches the centre.
                            if(sawHostileFlag)Flight.action?.sound?.Offer(guide,Report.Clear,now);
                        }
                        sawHostileFlag=false;
                    }
                }else {if(secured)ClearFollow();secured=false;sawHostileFlag=true;}
                return approach.ToLocalPosition();
            }
            return goal.At+deploymentSlot;
        }
        V GroundCourse(V start,V aim,float now){
            if(bendUntil>now){
                var step=bendThrough.ToLocalPosition();
                if(Flat(step-start).sqrMagnitude>3.7f*3.7f)return step;
                bendUntil=0;route.Clear();
            }
            // Use the game's road graph on a long leg. Never use a vehicle
            // transform or force a person onto the graph at a crossing.
            var level=NetworkSceneSingleton<LevelInfo>.i;
            if(distanceLeft<152||!level||level.roadNetwork==null)return aim;
            if(now>=roadAfter&&distanceLeft>295){
                roadAfter=now+18;
                // A plain map point is also a valid cross-country order. Road
                // access can be behind the section on an unobstructed hillside.
                // Keep the road fallback for water, steep terrain and stalled legs.
                if(!heldUp&&(goal.shared?Flight.action.ColumnPass(start,aim,faction,now):LandingRoutes.FootPass(start,aim))){
                    road=false;return aim;
                }
                if(guide.body!=driverBody){
                    driverBody=guide.body;driver=new PathfindingAgent(driverBody);
                }
                driver.Pathfind(level.roadNetwork,aim.ToGlobalPosition(),null);
                road=true;
            }
            if(!road||driver==null||!driverBody)return aim;
            var steering=driver.GetSteerpoint(guide.boots,guide.direction,guide.pace,false);
            if(!steering.HasValue){road=false;return aim;}
            V d=Flat(steering.Value.steerVector);
            if(d.sqrMagnitude<.01f)return aim;
            return start+d.normalized*33;
        }
        // A stalled route may hand off the lead, but cannot commandeer a
        // player's position or replace a reserved cover, vault or aid step.
        bool FreeToRecover(Person p,float now)=>Valid(p)&&!p.directControlled&&!p.vaulting&&
            !p.Sheltered&&!p.stationKeeping&&!p.RaisingOrder&&p.collect==null&&!p.Shifting(now);
        void Orders(float now){
            if(script!=null&&routeIndex>=0&&arrivedAt>0&&now>=arrivedAt+.33f&&(!goal.field||goal.field.CurrentHQ==faction))script.Reached(this);
            if(firstField<0)firstField=now;
            if(!formed){
                int n=0;
                foreach(var p in members)if(Valid(p)&&p.ClearOfLanding)n++;
                if(n<Min(2,count)&&now-firstField<7.3f)return;
                formed=true;changeFile=now+3.5f;
            }
            if(goal.task==Directive.Attack&&(order==Instruction.Advance||order==Instruction.Hold))RefreshAttack(now);
            if(order!=Instruction.Advance)return;
            if(now<chooseRoute)return;
            if(footLeader!=null){
                FollowStep();
                if(order!=Instruction.Advance)return;
            }
            chooseRoute=now+(footLeader!=null&&footLeader.pace>.12f?.15f:.397f+.059f*((id+advances)%3));
            if(!Valid(guide)||goal.footOrder&&guide.directControlled||guide.stationKeeping||guide.collect!=null||Flat(guide.boots-center).sqrMagnitude>22*22)
                guide=Front();
            if(goal.footOrder&&guide.directControlled)return;
            V start=guide.point;SavePassage();
            V aim=GoalPosition(start,now);
            if(rolling&&RollOut(now))return;
            V d=Flat(aim-start);
            distanceLeft=d.magnitude;
            push=distanceLeft>.01f?d/distanceLeft:V.zero;
            if(line.sqrMagnitude<.91f)line=distanceLeft>1?d.normalized:chief.direction;
            // A parked target is an observation/attack instruction. The
            // squad has no reason to finish standing inside the vehicle.
            bool perimeter=goal.task==Directive.Defend&&goal.fixedPoint&&!goal.field&&!goal.target&&!(script!=null&&count==1);
            float range=goal.target&&!goal.field?Clamp(goal.target.maxRadius+23,26,74):perimeter?4.7f:2.86f;
            V end=aim;
            if(range>4&&!perimeter)end-=d.normalized*(range-1);
            // Route around obstructions as usual. Only form off the player's
            // shoulders once the guide has an open leg to the actual leader.
            bool following=footLeader!=null&&!working&&alarm<=now&&!rallyCrew&&pair?.Busy!=true;
            bool ranks=following&&distanceLeft<=14f&&Footing.Leg(start,aim,out _);
            if(ranks){
                if(route.Routing(now))route.Clear();
                heldUp=false;line=fileHeading;bound=footLeader.boots;
                moving=footLeader.pace>.12f||distanceLeft>6.5f;
                if(moving){arrivedAt=0;if(askedMove)MoveCall(guide,now);}
                else if(arrivedAt<=0)arrivedAt=now;
                FollowRanks();
            }else if(!following&&(distanceLeft<=range||arrivedAt>0&&distanceLeft<=range+5.5f)){
                moving=false;heldUp=false;
                if(arrivedAt<=0){
                    arrivedAt=now;
                    bool pin=goal.fixedPoint&&!goal.target&&!goal.field;
                    bound=pin&&Footing.Leg(start,aim,out var stable)?stable.ToGlobalPosition():start.ToGlobalPosition();
                    advances++;
                }
            }else{
                arrivedAt=0;
                V desired=GroundCourse(start,end,now);
                if(shoreOffset!=0)desired=ClearBeach(start,desired,now);
                // Only the lead route samples ahead, once per few strides.
                // Keep active detours, beach lanes and close manoeuvres intact.
                bool preview=now>=previewAfter&&!heldUp&&!route.Routing(now)&&shoreOffset==0&&
                    bendUntil<=now&&distanceLeft>15f&&goal.fixedPoint&&!goal.target&&!goal.field;
                if(preview)previewAfter=now+3.6f;
                if(!route.Steer(start,desired,13.6f,now,out var step,.78f,pair==null?guide:null,null,preview)){
                    if(!heldUp)blockAt=now;
                    heldUp=true;
                    if(now-blockAt>1.46f&&!route.pending&&now>route.next-.13f&&route.stops>1){
                        // Keep the clear pair moving even if the current
                        // guide cannot back out of a tight corner.
                        Person replacement=null;
                        float cost=float.PositiveInfinity;
                        foreach(var p in members){
                            if(p==guide||!FreeToRecover(p,now))continue;
                            V delta=Flat(end-p.point);
                            float v=delta.sqrMagnitude;
                            if(v<cost&&Footing.Leg(p.point,p.point+V.ClampMagnitude(delta,4.92f),out _)){
                                replacement=p;cost=v;
                            }
                        }
                        if(FreeToRecover(guide,now))guide.MakeSpace(desired,now);
                        if(replacement!=null){guide=replacement;route.Clear();}
                        roadAfter=now;blockAt=now;
                    }
                    chooseRoute=now+.148f;
                    if(!moving||distanceLeft>=14||route.pending)return;
                    step=end;
                }
                heldUp=false;
                if(following||!moving||Flat(start-bound.ToLocalPosition()).sqrMagnitude<4.6f*4.6f||
                        Flat(step-bound.ToLocalPosition()).sqrMagnitude>6*6){
                    V path=Flat(step-start);
                    if(pendingLine.sqrMagnitude>.5f||Flat(step-bound.ToLocalPosition()).sqrMagnitude>.41f)MarchAxis(path,now);
                    if(Flat(step-bound.ToLocalPosition()).sqrMagnitude>.03f)advances++;
                    bound=step.ToGlobalPosition();
                }
                moving=true;
                if(askedMove)MoveCall(guide,now);
            }
            bool contact=working||alarm>now;
            SignalTurn(now);
            Watch(now,contact);
            OpenOrder(now);
            if(pair!=null&&pair.Live&&!pair.Missing&&!pair.gun.directControlled){
                // A short explicit move is a relocation, even after the point man has stopped.
                var mark=rallyCrew?aim:bound.ToLocalPosition();
                V offset=Flat(mark-pair.gun.point);
                if(rallyCrew&&(now>=reformBy||offset.sqrMagnitude<4.86f*4.86f))rallyCrew=false;
                if(pair.Busy&&!pair.Walk&&!pair.depart&&!pair.gun.stores.changing&&
                    (rallyCrew||offset.sqrMagnitude>(moving?144f:81f)&&
                    (!pair.gun.Follows||now-pair.since>6.4f&&(!watching||watchFile==0)||offset.sqrMagnitude>39*39))){
                    V post=pair.center.ToLocalPosition();
                    float leg=Min(rallyCrew?32:10.4f,offset.magnitude-1.85f);
                    V hop=post+offset.normalized*leg;
                    if(!pair.CanFire||!pair.cart||!Footing.Leg(post,hop,out hop,.55f)||!pair.Toward(hop,now))
                        pair.Finish(now);
                }
            }
            V axis=new V(line.z,0,-line.x);
            if(moving&&!ranks&&wingLeader!=guide)OpenFile(axis);
            int j=-1;
            foreach(var p in members){
                j++;
                if(!Valid(p)||p.directControlled||p.vaulting||!p.ClearOfLanding||p.collect!=null||p.stationKeeping||p.Shifting(now)||p.RaisingOrder||p.Sheltered)continue;
                bool catching=Flat(p.boots-guide.boots).sqrMagnitude>(contact?25*25:13*13);
                bool gun=p.crew!=null&&p.crew.Live&&!p.crew.Missing;
                if(gun&&!moving&&p.crew.gun.holdGap>now&&!catching&&!rallyCrew)continue;
                int file=File(p,j);
                bool stays=contact&&watching&&(accepting||file==watchFile)&&
                    (p.Follows||alarm>now||gun&&pair.gun.Follows)&&timeAtPost(p,now);
                bool exposed=!watching&&file==firstFile&&alarm>now;
                if(moving&&contact&&!catching&&p.RoomToWork(now))continue;
                if(moving&&!catching&&!(gun&&rallyCrew)&&p.CoverLeg(now,stays,exposed,gun)){
                    p.WatchPost(now);continue;
                }
                if(ranks){
                    FollowPlace(p,j,now,catching);
                    continue;
                }
                // A short line through an opening broadens into an offset
                // fire team when the path opens back up.
                V offset=V.zero;
                if(p!=guide){
                    if(moving){
                        float skew=(id&1)==0?.51f:-.51f;
                        float spread=contact?3.92f:3.42f;
                        if(p==leftWing)offset=-axis*spread-line*(2.76f+skew);
                        else if(p==rightWing)offset=axis*spread-line*(2.76f-skew);
                        else offset=axis*skew-line*(contact?6.24f:5.72f);
                    }else{
                        float side=(j%2==0?-1:1)*(j<2?2.02f:4.18f);
                        offset=axis*side-line*(j<2?2.38f:4.7f);
                    }
                }
                if(gun&&rallyCrew&&p!=guide)offset=axis*(p==pair.hand?1.12f:-1.12f)-line*1.56f;
                if(!moving&&goal.fixedPoint&&!goal.field&&!goal.target){
                    // Collapse the travelling wedge into a compact section at the pin.
                    offset=count==1&&script!=null?V.zero:(j==0?line:j==1?axis:j==2?-line:-axis)*(j<2?1.89f:2.08f);
                }
                if(!moving&&arrivedAt>0&&goal.task==Directive.Defend&&goal.fixedPoint&&!goal.field&&!goal.target){
                    // Prefer a safe stopping place on this side of the point. Crossing a
                    // stationary teammate to fill a numbered slot used to trigger recovery loops.
                    V radial=Flat(p.boots-bound);
                    bool exact=count==1&&script!=null;
                    if(!rallyCrew&&p.TakePost(radial,exact,arrivedAt,now,line))continue;
                    if(!exact&&!gun&&radial.sqrMagnitude>1f)offset=radial.normalized*2.1f;
                }
                V dest=bound.ToLocalPosition()+offset;
                // A formation slot on the far side of a thin wall can have
                // plenty of space but still trap a trailing soldier. Close up
                // along the route until the file can safely open out again.
                if(offset.sqrMagnitude>.25f){
                    V pivot=bound.ToLocalPosition();
                    if(!Footing.Room(dest,.35f)||Physics.Linecast(pivot+V.up*.83f,dest+V.up*.83f,
                        PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore)){
                        var aft=-line*(1.4f+j*1.12f);
                        if(!Footing.Leg(pivot,pivot+aft,out dest)&&
                           !Footing.Leg(pivot,pivot-aft*.83f,out dest))dest=pivot;
                    }
                }
                if(p!=guide&&!contact&&trackSamples>1&&(moving||now-arrivedAt<4.5f)&&
                    (catching||moving&&Flat(p.boots-guide.boots).sqrMagnitude>7.3f*7.3f&&
                     Physics.Linecast(p.point+V.up*.86f,dest+V.up*.86f,PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore))&&
                    FollowCorner(p,out var relay)){
                    p.way?.Clear();
                    dest=relay;
                }
                if(!p.Passing(now)&&AheadOfFile(p,dest,contact,catching)){p.WatchPost(now);continue;}
                p.Travel(dest,now,catching,contact,moving);
            }
        }
        static bool timeAtPost(Person p,float now)=>now-p.lastPost<6.9f||now-p.lastPost>9.21f;
    }
    internal sealed partial class Person {
        internal bool movedClear;
        internal bool ClearOfLanding=>movedClear||(movedClear=time>7.85f||time>1.34f&&Flat(meeting-boots).sqrMagnitude<2.62f);
        internal bool RaisingOrder=>selectedTube!=null||pull>0;
        internal float lastPost=-100;
        internal bool advancing,regaining;
        internal Trail way;
        internal float marchSpeed=2.4f;
        internal int strides,stalls,lastPassage;
        float checkWalk=-1;
        internal float obstructedUntil;
        int failedChecks;
        GlobalPosition lastWalk;
        internal float onPost;
        internal bool TakePost(V radial,bool exact,float visit,float now,V course){
            float limit=exact?.58f:5.18f;
            if(radial.sqrMagnitude>limit*limit){
                // Leave space for braking or a short reaction to contact.
                if(onPost!=visit||radial.sqrMagnitude>(limit+1.4f)*(limit+1.4f)){
                    onPost=0;return false;
                }
            }
            if(onPost!=visit){
                if(!exact&&now<visit+3.5f&&TightPost())return false;
                onPost=visit;
                way?.Clear();
                if(!Follows&&now>=team.alarm&&watch<=0&&pace<.65f){
                    bearing=radial.sqrMagnitude>.6f?radial.normalized:course;
                    watch=2.88f;
                }
                if(role==Job.Scout)nextGlass=Max(nextGlass,now+3.9f+Sin(seed));
            }
            if(!CrossStep&&(advancing||regaining||!meeting.Equals(boots))&&now>=approachOver&&now>=clearOfEdge){
                meeting=boots;advancing=regaining=false;
            }
            return true;
        }
        internal void NewOrder(){
            onPost=0;
            flankUntil=0;flanking=null;
            if(collect!=null&&collect.tube!=TubeRole.None)team.RedirectRecovery(collect);
            LeavePost();ClearPlant();freeAfter=reactUntil=0;
            advancing=regaining=false;approachOver=0;
            obstructedUntil=0;failedChecks=0;
            waitForFile=squeezeUntil=passCheck=0;
            if(state!=State.Field)return;
            LeaveShelter(Time.time);
            if(!stationKeeping&&ClearOfLanding)meeting=boots;
            if(team.order==Instruction.Ride||team.order==Instruction.Recall){
                Unwatch();StandDown();
            }
            checkWalk=seekUntil=holdGap=0;way?.Clear();
        }
        internal void WatchPost(float now){
            if(now-lastPost>9.21f)lastPost=now;
            // Holding a firing position invalidates the prior walking sample.
            // Otherwise a planned pause counts as being stuck on the next order.
            meeting=boots;
            checkWalk=0;
            advancing=regaining=false;
        }
        // Crowd avoidance can push one walker inside the route solver's
        // preferred margin. Walk out along a free tangent before trying a
        // full-sized turn. Keep the body collision checks active throughout.
        internal int breakouts;
        // The route capsule can already touch a corner. Sweeps starting
        // inside the expanded planning radius may then ignore that corner.
        // Reject an escape that the actual first walking stride cannot take.
        bool CanStepAway(V v){
            V here=point;
            if(!Footing.Sweep(here,v,.472f,.274f,out _))return false;
            if(!Transport.Support(here+v*.102f+V.up*.495f,1.14f,out var at,out _)||
               at.y<=Datum.LocalSeaY+.015f||Abs(at.y-here.y)>.25f)return false;
            return OpenStride(v,.212f,true)>.118f;
        }
        internal bool MakeSpace(V goal,float now){
            V course=Flat(goal-point).normalized;
            V chosen=V.zero;
            float best=float.NegativeInfinity;
            V normal=V.zero;
            if(Physics.SphereCast(point+V.up*.72f,.135f,course,out var h,1.21f,ray,QueryTriggerInteraction.Ignore))
                normal=Flat(h.normal).normalized;
            for(int i=0;i<10;i++){
                V v=Q.Euler(0,36*(i+(breakouts&1)*.5f),0)*course;
                if(V.Dot(normal,v)<-.01f)continue;
                const float clearBonus=2.34f;
                float value=V.Dot(v,course)*.778f+V.Dot(v,normal)*1.03f;
                if(value+clearBonus<=best||!CanStepAway(v))continue;
                V at=point+v*1.92f;
                if(!Footing.Leg(point,at,out at,.254f)||!TerrainFit.Free(at,this,null,.94f)||!Footing.Room(at,.44f))continue;
                if(Footing.Leg(at,at+Flat(goal-at).normalized*4.12f,out _))value+=clearBonus;
                if(value>best){best=value;chosen=at;}
            }
            if(best==float.NegativeInfinity)return false;
            meeting=chosen.ToGlobalPosition();
            seekUntil=now+2.17f;checkWalk=now+3.84f;
            marchSpeed=2.07f;advancing=true;stepCheck=0;clearOfEdge=0;lastWalk=boots;
            way?.Clear();breakouts++;
            return true;
        }
        // Prefer room for a normal stride on an open transit leg. Keep the
        // original route available in doors, curves and obstructed alleys.
        V StandOff(V hop,float now){
            V from=point;
            V diff=Flat(hop-from);
            float length=diff.magnitude;
            if(length<3.48f||now<approachOver||stepGap<.18f&&pace>.32f||
                failedChecks>0||clearOfEdge>now||team.distanceLeft<6.4f)return hop;
            V dir=diff/length;
            V side=new V(dir.z,0,-dir.x);
            float lead=Min(length*.74f,4.8f);
            V spot=V.Lerp(from,hop,lead/length)+V.up*.874f;
            float want=1.414f+.139f*Sin(seed);
            const QueryTriggerInteraction skip=QueryTriggerInteraction.Ignore;
            int mask=PhysicsLayers.StaticsMask;
            bool a=Physics.Raycast(spot,side,out var right,want,mask,skip);
            bool b=Physics.Raycast(spot,-side,out var left,want,mask,skip);
            if(a==b)return hop;
            var wall=a?right:left;
            if(Abs(wall.normal.y)>.27f||Abs(V.Dot(wall.normal,dir))>.37f)return hop;
            float width=Min(1.02f,want-wall.distance);
            if(width<.106f)return hop;
            V lane=side*(a?-1:1);
            if(Physics.Raycast(spot,lane,want+width,mask,skip))return hop;
            // Validate both ends of the shifted leg. Do not force a second
            // correction at the next planning tick or squeeze another walker.
            V offset=hop+lane*width;
            if(!TerrainFit.Free(offset,this,null,.912f)||!Footing.Leg(from,offset,out V ok)||
                !Footing.Leg(ok,hop,out _))return hop;
            return ok;
        }
        internal void Travel(V goal,float now,bool regain,bool danger,bool go){
            if(go&&Passing(now))goal=outside.ToLocalPosition();
            if(go&&!regain&&squeezeUntil>now&&BypassPost(goal,now))return;
            if(!advancing||checkWalk<=0){checkWalk=now+1.8f;lastWalk=boots;}
            float distance=Flat(goal-point).magnitude;
            if(now>=checkWalk){
                if(distance>1.76f&&way?.pending!=true&&Flat(boots-lastWalk).sqrMagnitude<.317f){
                    stalls++;
                    if(++failedChecks>=3)obstructedUntil=now+2.14f;
                    if(MakeSpace(goal,now))return;
                    way?.Clear();
                    goal+=Q.Euler(0,90,0)*direction*((stalls%2==1?1:-1)*1.61f);
                }else if(distance<=1.76f||Flat(boots-lastWalk).sqrMagnitude>=.317f){
                    obstructedUntil=0;failedChecks=0;
                }
                lastWalk=boots;checkWalk=now+1.52f+Abs(Sin(seed))*.45f;
            }
            if(distance<.46f){
                if(advancing&&Flat(meeting-boots).sqrMagnitude>.83f)meeting=boots;
                advancing=regaining=false;
                return;
            }
            float maxStep=go?10.7f:7.5f;
            V hop;
            V from=point;
            bool routing=way!=null&&way.Routing(now);
            if(routing&&distance<=maxStep*1.4f&&Footing.Leg(from,goal,out hop)){
                way.Clear();
            }else{
                V direct=routing?goal:from+Flat(goal-from).normalized*Min(distance,maxStep);
                if(routing||!Footing.Leg(from,direct,out hop)){
                    if(way==null)way=new Trail();
                    if(!way.Steer(from,goal,maxStep,now,out hop,.57f,this,routing?(V?)null:direct))return;
                }
            }
            if(go&&!danger&&!regain&&fear<.066f&&van==null)hop=StandOff(hop,now);
            advancing=true;regaining=regain;
            float speed=regain?4.12f:danger?3.68f:2.92f;
            // Follow has to match a running human. Keep ordinary speeds in
            // cover, active detours, blocked lanes and close approaches.
            if(team.Following&&!danger&&distance>1.6f&&!routing&&way?.Routing(now)!=true&&
                fear<.12f&&failedChecks==0&&clearOfEdge<=now&&squeezeUntil<=now&&!Passing(now))
                speed=Max(speed,Lerp(3.3f,6.04f,InverseLerp(1.6f,4.15f,distance)));
            if(Armament.belt||crew!=null)speed*=.912f;
            marchSpeed=speed*(.977f+.071f*Sin(seed+strides*.25f))*(1-.162f*fear);
            if(Flat(hop-meeting.ToLocalPosition()).sqrMagnitude>3.4f)strides++;
            meeting=hop.ToGlobalPosition();
        }
    }
}
