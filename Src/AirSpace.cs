using System;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
namespace AH16N.Airborne {
    // One world-space index for crowd steering, destination reservations and
    // friend checks. Index the start of the simulation step so the order in
    // which people happen to appear on the roster cannot dictate priority.
    internal sealed class Spacing {
        const float side=3.5f;
        const int mask=1023;
        readonly Person[] bin=new Person[mask+1];
        int count;
        static int Key(int x,int z)=>unchecked((x*73856093^z*19349663)&mask);
        internal void Fill(System.Collections.Generic.List<Person> roster){
            if(count>0)Array.Clear(bin,0,bin.Length);
            count=0;
            for(int i=0;i<roster.Count;i++){
                var p=roster[i];
                if(p.on||!p.capturing&&!p.EvacWalking||p.state==State.Gone)continue;
                p.sample=p.boots;
                p.cellX=FloorToInt(p.sample.x/side);p.cellZ=FloorToInt(p.sample.z/side);
                int key=Key(p.cellX,p.cellZ);
                p.adjacent=bin[key];bin[key]=p;count++;
            }
        }
        internal Query Near(GlobalPosition center,float radius)=>new Query(this,center,radius);
        internal struct Query {
            readonly Spacing index;
            readonly int start,last,end;
            int x,z;
            Person next;
            internal Query(Spacing s,GlobalPosition center,float radius){
                index=s;
                x=start=FloorToInt((center.x-radius)/side);
                z=FloorToInt((center.z-radius)/side);
                last=FloorToInt((center.x+radius)/side);
                end=FloorToInt((center.z+radius)/side);
                next=s.bin[Key(start,z)];
            }
            internal bool Take(out Person person){
                while(z<=end){
                    while(next!=null){
                        var tmp=next;next=tmp.adjacent;
                        if(tmp.cellX==x&&tmp.cellZ==z){person=tmp;return true;}
                    }
                    if(++x>last){x=start;z++;}
                    if(z<=end)next=index.bin[Key(x,z)];
                }
                person=null;return false;
            }
        }
    }
    internal sealed partial class Flight {
        internal readonly Spacing space=new Spacing();
    }
    internal sealed partial class Person {
        internal Person adjacent;
        internal GlobalPosition sample;
        internal int cellX,cellZ;
        internal V travelDir;
        float steer;
        int fileRow,fileLane,fileSeats;
        void SplitLane(Deck deck){
            fileRow=slot/2;fileSeats=deck.seats.Length;
            fileLane=deck.cabin.lanes>1?(deck.cabin.Lane(slot)==0?1:-1):((slot&1)==0?1:-1);
        }
        V beachRun;
        V ClearLane(){
            if(beachRun.z>0){
                V first=facing*beachRun;
                beachRun=default;
                // The landing fan describes open ground. Limit it to the first
                // real obstacle so the regular route planner takes over before
                // someone walks into a parapet. A single cast per passenger.
                float length=first.magnitude;
                V line=first/length;
                if(!Footing.Sweep(point,line,length,.335f,out var room,out var hit)&&
                   hit.normal.y<.66f&&room>1.05f)
                    return line*Max(.42f,room-1.08f);
                return first;
            }
            // Far positions leave first. Every file peels outward so that the
            // next pair never has to run through the backs of a waiting pair.
            int radial=fileRow%6,ring=fileRow/6;
            float width=fileSeats>12?3.1f:2.47f;
            float sweep=ring==0?0:ring*1.31f;
            float x=width+(5-radial)*1.385f+sweep;
            float z=3.92f+radial*1.69f+(fileSeats>12?4-ring:0)*2.13f;
            // When defending the landing site, clear the rear ramp sideways.
            // The open-field fan otherwise sends the last file past its post
            // and back. Keep each file on its assigned side with staggered exits.
            if(state==State.StepDown&&team!=null&&team.order==Instruction.Advance&&
                team.goal.task==Directive.Defend&&team.goal.fixedPoint&&!team.goal.field&&!team.goal.target){
                V back=team.goal.marker-boots;
                if(Abs(back.y)<1.5f&&back.sqrMagnitude<18f*18f&&V.Dot(back,direction)<0&&
                    Cabin.Find(team.origin)==Cabin.Tarantula){
                    float flank=V.Dot(team.deploymentSlot,facing*V.right);
                    float stagger=fileLane*.47f;
                    if(Abs(flank)>2f)fileLane=flank>0?1:-1;
                    x=4.25f+(5-radial)*.45f+stagger;
                    z=1.16f+(fileRow%2)*1.25f+((fileSeats>12&&ring==0)?.8f:0)-stagger;
                }
            }
            return facing*new V(x*fileLane,0,z);
        }
        bool closeStep;
        // Clamp only the inward component of the final, turned stride. A
        // predicted steering vector alone cannot stop two mid-turn crossings.
        internal float OpenStride(V axis,float stride,bool forced=false){
            if(!forced&&!closeStep||stride<=.00001f||!capturing&&!EvacWalking||!Flight.action)return stride;
            var scan=Flight.action.space.Near(boots,1.44f);
            while(scan.Take(out var other)){
                if(other==this||!other.capturing&&!other.EvacWalking||other.on||other.state==State.Gone)continue;
                V dif=other.boots-boots;
                if(other.prone>.024f){
                    V axisOther=other.direction;
                    dif-=axisOther*Clamp(V.Dot(dif,axisOther),-.68f,.68f)*other.prone;
                }
                if(Abs(dif.y)>.73f)continue;
                dif.y=0;
                float ahead=V.Dot(dif,axis);
                if(ahead<=.0001f)continue;
                float clear=other.stationKeeping&&stationKeeping&&other.crew==crew?.581f:
                    other.stationKeeping||stationKeeping?.711f:.646f;
                float room=dif.sqrMagnitude-clear*clear;
                if(room<2*ahead*stride)stride=Max(0,room/(2*ahead));
            }
            return stride;
        }
        // Once at someone's shoulder, a forward component of even a few
        // millimetres holds the whole step. Keep a side until we pass the hip.
        float squeezeUntil;
        float checkRank,slotWait;
        internal int closedRanks;
        // A trailing member can reach a slot while the guide is still
        // covering the approach. Don't hold an empty lane for the whole
        // bound if there's neither a shot nor a deployable position.
        bool CloseUp(float now){
            // A squad alarm is not the same as a direct hit. A packed
            // gun can keep up after the first reaction if the fire lets up.
            bool pinned=now<reactUntil&&(crew==null||fear>.14f||now<stirAt+1.16f);
            bool busy=pace>.24f||pinned||fear>.21f||team.distanceLeft<11f||
                now<waitForFile||now<seekUntil||team.order!=Instruction.Advance||
                Follows&&(crew==null||crew.gun!=this||!crew.Live||crew.Missing);
            if(busy){slotWait=0;return false;}
            if(slotWait<=0){slotWait=now+1.29f+.83f*Abs(Sin(seed));return false;}
            if(now<slotWait)return false;
            V to=team.bound-boots;
            float lead=V.Dot(to,team.push);
            if(V.Dot(team.line,team.push)<.08f)return false;
            if(lead>-.08f&&V.Dot(to,team.line)>.64f)return true;
            // A full support site at the corner shouldn't pin both members
            // to their slot. Allow one more stride onto the open shoulder
            // while the guide catches up, without peeling off downrange.
            return crew!=null&&crew.Live&&!crew.Missing&&now<crew.gun.occupiedUntil&&
                lead>-1.95f&&to.sqrMagnitude<7.25f*7.25f;
        }
        internal int clearances;
        // Crossing files cannot open if the first pair stops shoulder to
        // shoulder. Only a slower member with space to move can clear a lane.
        // Keep true cover, active weapons, direct orders and handoffs intact.
        internal bool RoomToWork(float now){
            if(pace>.24f)slotWait=0;
            if(now<checkRank||pace>1.39f||managedKnee||stores.changing||crew!=null&&crew.Busy||
               time<1.32f||CrossStep||ride||van!=null||approachOver>now||Passing(now)||
               team.goal.directFire||team.distanceLeft<8f||team.rallyCrew||team.heldUp||
               now-blink<.29f||fear>.44f||!capturing)return false;
            checkRank=now+.69f+.291f*Abs(Sin(seed));
            bool closeUp=CloseUp(now);
            // Count pressure in this lane, even across different squads.
            // Don't ask everyone in a bunch to move at the same time.
            bool checkFile=(pace<.4f||now<compressedUntil)&&now>=reactUntil&&team.push.sqrMagnitude>.91f;
            var q=Flight.action.space.Near(boots,checkFile?3.14f:1.56f);
            V apart=V.zero;
            int nearby=0,behind=0,traffic=0;
            bool leader=true;
            bool edge=false;
            V forward=team.line;
            if(forward.sqrMagnitude<.8f)return false;
            while(q.Take(out var other)){
                if(other==this||other.state!=State.Field||other.team==null||team.faction!=other.team.faction)continue;
                V d=boots-other.sample;
                if(Abs(d.y)>.68f)continue;
                d.y=0;float r=d.sqrMagnitude;
                if(r<.00001f)continue;
                if(checkFile&&r<9.82f){
                    float along=V.Dot(d,team.push);
                    float width=r-along*along;
                    if(width<4.9f&&other.capturing){
                        traffic++;
                        if(along>.21f&&other.team.moving&&!other.stationKeeping&&!other.Sheltered)behind++;
                        // A stationary guard may be at the side of the gap.
                        if(width<1.96f&&(along<-.24f||Abs(along)<=.24f&&other.id<id))leader=false;
                    }
                }
                if(r>=2.25f)continue;
                float front=V.Dot(d,forward);
                if(r<1.28f&&(front>.10f||other.stationKeeping||other.Sheltered||
                   Abs(front)<=.10f&&other.id<id))edge=true;
                apart+=d*(1f/Max(.24f,r)-.4f);
                nearby++;
            }
            bool queued=now<waitForFile;
            bool clearLane=leader&&behind>0&&(behind>=2||traffic>=3);
            // At a busy gap let someone on a flank use open ground.
            // Act once per plan. Don't divert anyone already through.
            bool flank=!leader&&traffic>=3&&now<compressedUntil&&now>=reactUntil;
            if(flank&&!closeUp&&Flight.action.CanFit()&&SpreadFile(now))return true;
            if(!closeUp&&!clearLane&&((!edge&&!queued)||nearby==0)||!Flight.action.CanFit())return false;
            V right=new V(forward.z,0,-forward.x);
            float sign=V.Dot(apart,right)>=0?1f:-1f;
            V at=point;
            bool pinched=queued&&apart.sqrMagnitude>.47f;
            int first=clearLane?-2:closeUp?-5:0;
            int end=first==-5?-2:pinched?7:queued?5:3;
            for(int i=first;i<end;i++){
                // A file at a corner may have no diagonal gap at all.
                // Use the empty shoulder instead of retrying the same V.
                V d=i==-5?team.push*3.26f+V.ClampMagnitude(apart,.49f):
                    i<-2?forward*1.76f+right*(i==-4?sign:-sign)*1.86f:
                    i==-2?team.push*3.86f+V.ClampMagnitude(apart,.62f):
                    i==-1?forward*3.33f+right*sign*1.06f:
                    i==0?forward*1.91f+V.ClampMagnitude(apart,1.43f):
                    i<3?forward*(i==1?1.12f:1.63f)+right*(i==1?sign:-sign)*1.86f:
                    i<5?right*(i==3?sign:-sign)*1.93f-forward*.24f:
                    ReleaseShoulder(apart,i==5?1f:-1f);
                if(d.sqrMagnitude<1.32f||V.Dot(d,team.push)<(i<5?-.48f:-1.23f)||!ClearApproach(d)||
                   !TerrainFit.Free(at+d,this,null,i<-2?1.24f:i<5?1.49f:1.16f)||!Footing.Leg(at,at+d,out var next,.31f))continue;
                // Reserve the foot position for one deliberate move. If a
                // nearby contact is still visible, step across facing it.
                if(i<-2)closedRanks++;
                slotWait=0;
                meeting=next.ToGlobalPosition();advancing=true;regaining=false;
                marchSpeed=2.32f;checkWalk=0;finishPost=0;
                seekUntil=now+.74f+Min(1.41f,d.magnitude*.41f);
                if(i<0){
                    // Keep making ground under normal fire control once clear.
                    // Do not snap back to a slot on the previous side of a wall.
                    seekUntil=now+2.61f;
                    walkUntil=seekUntil+1.35f;
                    throughUntil=seekUntil;
                    if(V.Dot(forward,team.push)>.52f)way?.Clear();
                }else{
                    KeepBearing(d);
                    walkUntil=seekUntil+.42f;
                }
                checkRank=seekUntil+1.97f;
                waitForFile=squeezeUntil=passCheck=0;
                clearances++;
                return true;
            }
            return false;
        }
        // Split a bunched approach on the side where the route continues.
        bool SpreadFile(float now){
            V axis=team.push,right=new V(axis.z,0,-axis.x);
            V reach=team.bound-boots;
            float drift=V.Dot(reach,right);
            if(Abs(drift)<.59f||V.Dot(reach,axis)<.18f||V.Dot(axis,team.line)<.28f)return false;
            right*=Sign(drift);
            V at=point;
            for(int i=0;i<2;i++){
                V step=right*(i==0?2.36f:1.88f)+axis*(i==0?2.14f:.91f);
                if(!ClearApproach(step)||!TerrainFit.Free(at+step,this,null,1.47f)||
                   !Footing.Leg(at,at+step,out var target,.33f))continue;
                meeting=target.ToGlobalPosition();advancing=true;regaining=false;
                marchSpeed=2.24f;checkWalk=finishPost=slotWait=0;
                throughUntil=seekUntil=now+(i==0?2.0f:1.58f);
                KeepBearing(step);
                walkUntil=seekUntil+1.28f;
                checkRank=seekUntil+1.84f;
                compressedUntil=waitForFile=squeezeUntil=passCheck=0;
                clearances++;
                return true;
            }
            return false;
        }
        // In a closed corner the two free tangents can both lie behind
        // the file. Peel off by one step without walking through the shooter.
        static V ReleaseShoulder(V pressure,float sign){
            V away=pressure.normalized;
            return new V(away.z,0,-away.x)*(1.48f*sign)+away*.214f;
        }
        // An adjustment for somebody else's shoulder does not reverse our
        // line of march. Keep a sighted target or the previous bearing for
        // this step only, even if a friendly crosses our view halfway.
        float sideUntil,throughUntil;
        V sideBearing;
        void KeepBearing(V d){
            V bearing=Follows?Flat(track.last-boots).normalized:direction;
            if(!Follows&&V.Dot(team.push,bearing)<.35f&&V.Dot(team.push,team.line)>.35f)
                bearing=team.push;
            if(bearing.sqrMagnitude<.81f||d.sqrMagnitude>8.42f)return;
            sideBearing=bearing;
            sideUntil=freeAfter=seekUntil;
        }
        float passCheck,waitForFile;
        internal int bypasses,queueStops;
        // Reconsider the aisle at planning rate only after encountering a
        // planted shoulder. Do not invalidate the whole squad's path.
        bool BypassPost(V goal,float now){
            if(squeezeUntil<=now||pace>1.22f||stationKeeping||ride||van!=null||
               CrossStep||Sheltered||managedKnee||collect!=null||Passing(now)||approachOver>now||
               way!=null&&way.pending||team.distanceLeft<5f||!team.moving)return false;
            bool waiting=waitForFile>now;
            if(now<passCheck){
                if(waiting)WatchPost(now);
                return waiting;
            }
            V delta=Flat(goal-point);
            if(delta.sqrMagnitude<.16f){if(waiting)WatchPost(now);return waiting;}
            V axis=delta.normalized;
            if(ClearApproach(axis*Min(2.15f,delta.magnitude))){
                waitForFile=0;
                return false;
            }
            passCheck=now+.64f+.16f*Abs(Sin(seed));
            V right=new V(axis.z,0,-axis.x);
            float side=passUntil>now?passSign:Abs(steer)>.22f?Sign(steer):id%2==0?1:-1;
            V at=point;
            // Repeated blockage at a bend usually means the local slot
            // is on the wrong side of a file. Prefer the team's actual route.
            if(waiting&&team.push.sqrMagnitude>.8f&&V.Dot(team.push,axis)>-.38f){
                axis=team.push;
                right=new V(axis.z,0,-axis.x);
            }
            for(int i=0;i<(waiting?5:2);i++){
                V offset=i>=3?right*(i==3?side:-side)*1.64f-axis*.29f:
                    i==2?axis*2.41f:axis*(waiting?1.73f:1.16f)+right*(i==0?side:-side)*1.61f;
                if(team.Pushing&&V.Dot(offset,team.push)<-.58f)continue;
                if(!waiting&&V.Dot(direction,offset)<-.78f&&V.Dot(team.line,offset)<.3f)continue;
                if(!ClearApproach(offset)||!TerrainFit.Free(at+offset,this,null,.94f)||
                   !Footing.Leg(at,at+offset,out var step,.31f))continue;
                meeting=step.ToGlobalPosition();
                advancing=true;marchSpeed=2.13f;
                seekUntil=now+(waiting?1.42f:1.13f);waitForFile=squeezeUntil=0;
                KeepBearing(offset);
                checkWalk=0;bypasses++;
                return true;
            }
            // Both paths are occupied. Turn to the contact and cover the file.
            waitForFile=squeezeUntil=now+1.77f;
            WatchPost(now);queueStops++;
            return true;
        }
        int passingId;
        float passSign,passUntil,compressedUntil;
        // A passing turn may point at somebody who was originally beside
        // or behind us. Honor both shoulders before turning into the gap.
        // The hard stride test still has the last word on actual clearance.
        static bool Alongside(V forward,ref V heading,V a,V b){
            float first=V.Dot(a,heading),second=V.Dot(b,heading);
            if(first<=0f&&second<=0f)return true;
            if(second>first){V tmp=a;a=b;b=tmp;}
            V tangent=new V(a.z,0,-a.x);
            float preferSide=V.Dot(tangent,forward);
            if((Abs(preferSide)>.13f?preferSide:V.Dot(tangent,heading))<0f)tangent=-tangent;
            V escape=tangent-a*.095f;
            if(V.Dot(escape,b)>.0001f){
                // Both edges occupied. Take the outside arc if it still
                // makes headway, otherwise plant the feet for the crossing.
                escape=-(a+b);
                if(escape.sqrMagnitude<.0036f||V.Dot(escape,forward)<.012f||
                   V.Dot(escape,a)>0||V.Dot(escape,b)>0)return false;
            }
            if(V.Dot(escape,forward)<-.155f)return false;
            heading=escape.normalized;
            return true;
        }
        void Avoid(ref V heading,ref float speed,float dt,float now){
            closeStep=false;
            if(!Flight.action||!capturing&&!EvacWalking)return;
            V forward=heading.sqrMagnitude>.0001f?heading:direction;
            var query=Flight.action.space.Near(boots,2.48f);
            float lateral=0,brake=1,closest=1.72f;
            int file=0;
            float frontSpace=2.48f;
            Person planted=null;
            V shoulder=default,nearA=default,nearB=default;
            float gapA=.530f,gapB=.530f;
            bool room=state==State.Field&&advancing&&pace>.26f&&stepGap>.85f&&!ride&&van==null&&
                      !stationKeeping&&collect==null&&!CrossStep&&!Sheltered&&!regaining&&!managedKnee&&
                      team!=null&&team.Pushing&&team.distanceLeft>13f&&(way==null||!way.pending);
            V right=new V(forward.z,0,-forward.x),motion=forward*speed;
            while(query.Take(out var other)){
                if(other==this)continue;
                // Reject the outer part of each grid cell before constructing
                // velocity vectors. Prone silhouettes still extend past the hips.
                float x=other.sample.x-boots.x,z=other.sample.z-boots.z;
                if(stationKeeping&&other.stationKeeping&&other.crew==crew&&Flat(other.sample-boots).sqrMagnitude>.36f&&
                    Flat(meeting-boots).sqrMagnitude<2)continue;
                if(other.prone>.024f){
                    V delta=other.sample-boots;
                    var facingOther=other.direction;
                    delta-=facingOther*Clamp(V.Dot(delta,facingOther),-.68f,.68f)*other.prone;
                    if(Abs(delta.y)>.85f)continue;
                    x=delta.x;z=delta.z;
                }else if(Abs(other.sample.y-boots.y)>.85f)continue;
                // Cull distant cell members first. Keep the engine's vector
                // arithmetic at the contact and avoidance thresholds.
                float dist=x*x+z*z;
                if(dist>6.15f)continue;
                V deltaFlat=new V(x,0,z);
                if(dist<1.56f)closeStep=true;
                if(dist<gapB){
                    if(dist<gapA){gapB=gapA;nearB=nearA;gapA=dist;nearA=deltaFlat;}
                    else {gapB=dist;nearB=deltaFlat;}
                }
                float ahead=V.Dot(deltaFlat,forward);
                if(ahead<-.08f&&!room)continue;
                float off=V.Dot(deltaFlat,right);
                // Anticipate a queue while there is still room to brake.
                // Only the rear slows. Side-by-side walkers and the first
                // soldier through the opening keep their original pace.
                if(ahead>.22f&&Abs(off)<1.46f&&other.state==State.Field&&
                    other.team!=null&&other.team.faction==team.faction){
                    file++;
                    if(Abs(off)<.98f)frontSpace=Min(frontSpace,ahead);
                }
                if(dist<closest&&ahead>.015f&&other.pace<.18f&&Abs(off)<.86f&&
                    state==State.Field&&speed>.24f&&!stationKeeping&&!ride&&van==null&&
                    !CrossStep&&collect==null&&!managedKnee&&approachOver<=now){
                    closest=dist;planted=other;shoulder=deltaFlat;
                    if(dist<1.12f&&advancing&&ahead>.15f&&Abs(off)<.68f)
                        squeezeUntil=now+.57f;
                }
                // Share the existing neighbour query. Ease apart while moving
                // together in the open. Keep the close-contact brake, doorway
                // and boarding rules independent of this wider preference.
                if(room&&dist<5.76f&&ahead>-.85f&&other.team!=null&&other.team.faction==team.faction&&
                   other.advancing&&other.pace>.26f&&V.Dot(forward,other.travelDir)>.73f){
                    float weight=1-E(1.26f,5.76f,dist);
                    float away=Abs(off)>.08f?(off>0?-1:1):(id<other.id?-1:1);
                    lateral+=away*weight*.62f*(ahead<0?.57f:1f);
                    if(ahead>.2f&&Abs(off)<.94f)brake=Min(brake,1f-.23f*weight);
                }
                // Favor one side of a planted weapon, using the same local
                // walk query as normal contact avoidance. Both crew members
                // steer passers around one point, never through the two legs.
                if(other.stationKeeping&&other.crew!=null&&other.crew.Busy&&other.crew!=crew&&
                   !stationKeeping&&!ride&&van==null&&!CrossStep&&other.team.faction==team.faction){
                    var post=other.crew;
                    if(!post.Walk&&!post.depart&&post.gun==other){
                        V gap=post.center-boots;
                        float lead=V.Dot(gap,forward),sideGap=V.Dot(gap,right);
                        if(lead>-.26f&&lead<3.15f&&Abs(sideGap)<2.28f){
                            float edge=Abs(sideGap)<.12f?(id%2==0?-1:1):sideGap>.0f?-1:1;
                            float weight=(1-E(.57f,2.28f,Abs(sideGap)))*(1-E(1.53f,3.15f,lead));
                            lateral+=edge*weight*1.48f;
                            if(lead>.32f)brake=Min(brake,1-.38f*weight);
                        }
                    }
                }
                if(ahead<-.08f)continue;
                V relative=motion-other.travelDir*other.pace;
                // A receding or parallel neighbour has crossing time zero.
                // Queue and formation steering above still use that neighbour.
                float closing=V.Dot(deltaFlat,relative);
                if(closing<=0&&dist>1.18f)continue;
                float crossing=Clamp(closing/Max(.01f,relative.sqrMagnitude),0,.49f);
                float clearance=(deltaFlat-relative*crossing).sqrMagnitude;
                if(clearance>1.18f)continue;
                float tension=1-E(.21f,1.18f,clearance);
                float give=1-E(.59f,2.47f,ahead);
                float side=Abs(off)<.097f?1:off>0?-1:1;
                lateral+=side*give*tension*1.63f;
                if(Abs(off)<.69f&&ahead>.08f&&ahead>Abs(off)*.65f){
                    float priority=other.id<id?.23f:.04f;
                    brake=Min(brake,E(.47f+priority,.94f+priority,Sqrt(dist))+.19f*Abs(off));
                }
            }
            if(file>=2&&frontSpace<2.38f&&advancing&&state==State.Field&&
               !ride&&van==null&&!regaining&&!stationKeeping&&!CrossStep&&!Sheltered&&
               collect==null&&team.moving&&team.distanceLeft>8f&&approachOver<=now){
                // Leave another stride in front. A physical obstruction
                // still uses the existing shoulder and capsule checks below.
                brake=Min(brake,.29f+.71f*E(.92f,2.38f,frontSpace));
                compressedUntil=now+.63f;
            }
            steer=MoveTowards(steer,Clamp(lateral,-1.6f,1.6f),dt*5.38f);
            if(Abs(steer)>.01f&&speed>.035f)heading=(forward+right*steer).normalized;
            if(planted!=null){
                if(passUntil<now||passingId!=planted.id){
                    float off=V.Dot(shoulder,right);
                    passSign=Abs(off)>.064f?(off>0?-1:1):Abs(steer)>.17f?Sign(steer):id<planted.id?-1:1;
                    passingId=planted.id;
                }
                passUntil=now+.54f;
                V normal=shoulder.normalized;
                V slide=new V(normal.z*passSign,0,-normal.x*passSign);
                float weight=1-E(.69f,1.72f,closest);
                V escape=slide-normal*.123f;
                if(V.Dot(heading,normal)>-.08f&&V.Dot(escape,forward)>-.34f){
                    heading=V.Lerp(heading,escape,weight).normalized;
                    brake=Max(brake,.43f*weight);
                }
            }
            if(gapA<.530f&&state==State.Field&&speed>.18f&&!stationKeeping&&
               !ride&&van==null&&!CrossStep&&!managedKnee&&collect==null&&!Sheltered&&
               approachOver<=now){
                if(!Alongside(forward,ref heading,nearA,nearB)){
                    if(advancing)squeezeUntil=now+.57f;
                    speed=0;
                    return;
                }
                if(V.Dot(heading,forward)>.15f)brake=Max(brake,.32f);
            }
            speed*=Max(brake,Abs(steer)>.72f?.186f:0);
        }
    }
}
