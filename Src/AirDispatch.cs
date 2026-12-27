using System;
using UnityEngine;
using HarmonyLib;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal sealed partial class Deck {
        static readonly AccessTools.FieldRef<BayDoor,float> timer=AccessTools.FieldRefAccess<BayDoor,float>("openTimer");
        static readonly AccessTools.FieldRef<CargoRamp,Transform> planeMarker=AccessTools.FieldRefAccess<CargoRamp,Transform>("rampSurfaceNormal");
        static readonly AccessTools.FieldRef<UnitCargo,float> payload=AccessTools.FieldRefAccess<UnitCargo,float>("<currentMass>k__BackingField");
        internal Instruction order;
        internal Goal selected,brief;
        internal string status="SEATED";
        internal int queued,inTransit,sent;
        internal bool stopped,walkOut,allRequested;
        internal V normal,edge;
        internal float endZ,grade,signal;
        // Depart on the load deck. Keep the actual end of the ramp for
        // walking down to the ground, boarding and testing the landing zone.
        internal float LeaveZ=>roping?endZ+.101f:walkOut?endZ:endZ+(cabin==Cabin.Mercator?.412f:cabin==Cabin.Tarantula?.215f:.18f);
        Person firstOut;
        float followerDue;
        V reference;
        readonly float[] laneTime=new float[2];
        float pressed,lookAgain,decision,lastHint=-10,nextJump;
        bool lanesSet;
        internal bool streaming;
        int lastFrame=-5;
        double lastPoll;
        // UnitCargo.Fire is polled while pressed. A brief gap in the
        // weapon-manager polls must not turn a held release into a pause.
        bool Released(int frame)=>frame-lastFrame>1&&Time.unscaledTimeAsDouble-lastPoll>=.05;
        bool held,safe;
        internal string reason;
        float crossFall;
        Q treadRotation;
        float DeckY(V at)=>reference.y+(at.z-reference.z)*grade+(at.x-reference.x)*crossFall;
        internal float Hinge=>cabin==Cabin.Tarantula?cabin.sill+.09f:cabin.sill;
        internal V Project(V at,out Q rotation){
            if(shore)return shore.Project(at,out rotation);
            // Boot and hip samples serve different purposes at the threshold.
            // A sole uses the steel under it, not a blended height in midair.
            float w=cabin==Cabin.Tarantula?(at.z<Hinge?1:0):Person.E(.083f,-.101f,at.z-Hinge);
            at.y=w==0?cabin.deck:Lerp(cabin.deck,DeckY(at),w);
            rotation=w==0?Q.identity:w==1?treadRotation:Q.Slerp(Q.identity,treadRotation,w);
            return at;
        }
        internal V PelvisPath(V at){
            // Keep the body moving smoothly as weight transfers across the
            // VL-49's raised hinge, even if a foot is still on the lower floor.
            float w=cabin==Cabin.Tarantula?Person.E(.255f,-.547f,at.z-Hinge):Person.E(.24f,-.248f,at.z-Hinge);
            at.y=w==0?cabin.deck:Lerp(cabin.deck,DeckY(at),w);
            return at;
        }
        internal bool ReadRamp(){
            if(!ramp||!ramp.enabled||!ramp.IsOpen())return false;
            foreach(var d in station.bayDoors)if(!d||!d.IsOpen())return false;
            var marker=planeMarker(ramp);
            if(!marker)return false;
            Transform t=plane.transform;
            var tangent=t.InverseTransformDirection(marker.forward);
            if(tangent.y<.063f||tangent.z<.91f||Abs(tangent.x)>.11f)return false;
            // The stock marker tests whether the door is open. Its forward
            // axis is not precisely parallel to the walking surface. These
            // offsets are from the three stock meshes in marker space. Apply
            // them to the live hinge, including its small side-to-side tilt.
            bool jet=cabin==Cabin.Mercator,tilt=cabin==Cabin.Tarantula;
            V local=jet?new V(0,.9996994f,-.0245167f):tilt?new V(0,.9998828f,.0153149f):new V(0,.9999897f,-.0045577f);
            float depth=jet?-.027618f:tilt?.029274f:-.001804f;
            normal=t.InverseTransformDirection(marker.TransformDirection(local));
            if(normal.y<.85f)return false;
            grade=-normal.z/normal.y;
            crossFall=-normal.x/normal.y;
            treadRotation=Q.FromToRotation(V.up,normal);
            reference=t.InverseTransformPoint(marker.position)+normal*depth;
            endZ=cabin.sill-(cabin.run-(jet?.355f:.105f))*tangent.z;
            edge=Project(new V(0,0,endZ),out _);
            return true;
        }
        void KeepOpen(){
            if(disposed||!ramp||!plane||!live)return;
            // Extending the actual open timer avoids replaying the latch click
            // and restarting the door drive while people walk over the hinge.
            foreach(var d in station.bayDoors){
                if(!d)continue;
                if(d.enabled&&timer(d)>.01f)timer(d)=Max(timer(d),2.3f);
                else d.OpenDoor(Max(station.doorOpenDuration,2.3f));
            }
        }
        internal bool Grounded=>plane&&plane.rb&&plane.radarAlt<1.25f&&plane.IsLanded();
        // Use the same maximum step down as step up. The Mercator lip can be
        // over 64 cm high with an almost empty bay on a slightly crowned apron.
        internal const float StepHeight=.745f;
        bool CanGo(out string hold){
            hold=null;
            if(!ramp||floor.IsDetached()||plane.disabled)hold="Ramp unavailable";
            else if(!ReadRamp())hold="Opening ramp";
            else if(roping){hold=lowering!=null?lowering.Status(this):TailLine.Suitability(this)??"Lowering line";}
            else if(walkOut){
                if(!Grounded||plane.rb.linearVelocity.sqrMagnitude>2.56f)hold="Stop on ground";
                else if(plane.transform.up.y<.972f)hold="Uneven ground";
                else for(int k=0;k<cabin.lanes;k++){
                    V w=plane.transform.TransformPoint(edge+V.right*cabin.PathX(k)-V.forward*.34f);
                    if(!Transport.Support(w+V.up*.45f,.45f+StepHeight,out var p,out var n)||p.y>w.y+.12f||n.y<.86f||p.y<WaterManager.GetPositionOnWater(p).y+.045f||
                        Physics.CheckCapsule(p+V.up*.31f,p+V.up*1.32f,.264f,PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore)){
                        hold="Ramp obstructed";break;
                    }
                }
            }else{
                if(plane.transform.up.y<.9239f||plane.rb.angularVelocity.sqrMagnitude>.22f)hold="Level wings";
                else if(plane.rb.linearVelocity.y < -12f)hold="Reduce descent";
                else if(plane.radarAlt<88f)hold="Below drop height";
                else if((plane.rb.linearVelocity-plane.GetWindVelocity()).sqrMagnitude>132*132)hold="Slow for drop";
                else if(!ClearBelow())hold="Drop path blocked";
            }
            return hold==null;
        }
        bool ClearBelow(){
            var w=plane.transform.TransformPoint(edge);
            V velocity=plane.rb.GetPointVelocity(w);
            float clearance=84+Max(0,-velocity.y)*2.3f;
            if(w.y<WaterManager.GetPositionOnWater(w).y+clearance||Physics.Raycast(w,V.down,clearance,PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore))return false;
            for(int i=1;i<=2;i++){
                var next=w+new V(velocity.x,0,velocity.z)*(i*1.35f);
                if(!Transport.Support(next+V.up*2,Max(plane.radarAlt+150,500),out var land,out var slope)||
                    land.y<WaterManager.GetPositionOnWater(land).y+.02f||next.y-land.y<clearance||slope.y<.56f)return false;
            }
            return true;
        }
        // The two Mercator lanes must not release level with each other.
        // Successive jumpers also need separation during a slow pass.
        internal bool HasGap(float now)=>walkOut||now>=nextJump&&(!roping||lowering!=null&&lowering.Available);
        // For a short separation interval the other file can still walk
        // toward the edge. With a slow carrier, keep the planted waiting pose.
        internal bool ShortGap(float now)=>streaming&&nextJump>now&&nextJump-now<.49f;
        float JumpInterval(){
            V flow=plane.rb.linearVelocity-plane.GetWindVelocity();
            return Clamp(13.7f/Max(.48f,Person.Flat(flow).magnitude),.328f,18.7f);
        }
        // Pace the two files before the final stride. Choosing a leader once
        // prevents two nearly level jumpers from braking for each other.
        void SpaceFiles(float now){
            followerDue=0;
            if(!streaming||cabin.lanes<2||returning||stopped||!safe){firstOut=null;return;}
            if(firstOut==null||firstOut.on!=this||firstOut.state!=State.Ramp){
                firstOut=null;
                float mark=LeaveZ+3.65f;
                foreach(var p in seats){
                    if(p==null||p.on!=this||p.state!=State.Ramp||p.center.z>=mark)continue;
                    firstOut=p;mark=p.center.z;
                }
            }
            if(firstOut==null)return;
            float eta=Max(0,firstOut.center.z-LeaveZ)/Max(1.62f,firstOut.pace);
            followerDue=Max(nextJump,now+eta)+JumpInterval()+.027f;
        }
        internal float Approach(Person p,float now,float remaining,float speed){
            if(remaining>3.6f)return speed;
            float due=firstOut!=null&&p!=firstOut?followerDue:nextJump;
            if(due<=now||due-now>2.86f)return speed;
            return Min(speed,Max(0,remaining)/(due-now));
        }
        internal float LaunchLimit(Person p,float now){
            if(!streaming)return LeaveZ;
            float until=(firstOut!=null&&p!=firstOut?followerDue:nextJump)-now;
            // Even when re-forming after a hold, never park in the air.
            return LeaveZ+Clamp(until*1.23f,0,.78f);
        }
        internal void RememberExit(float now){
            firstOut=null;
            nextJump=now+(roping?1.23f:JumpInterval());
        }
        internal void Notify(string text,bool announce=true){
            if(status==text)return;
            status=text;
            if(!announce||!plane||!GameManager.IsLocalAircraft(plane)||Time.time-lastHint<.48f)return;
            lastHint=Time.time;
            AircraftActionsReport.i?.ReportText(text,2.3f);
        }
        internal void SwitchOrder(){
            if(returning)return;
            if(stopped&&queued+inTransit>0){StandDown();return;}
            order=(Instruction)(((int)order+1)%5);
            selected=Goal.Choose(plane);
            Notify(order==Instruction.Advance?"Advance · "+selected.Name:order==Instruction.Dispatch?"Deploy · "+aboard+" aboard":
                order==Instruction.Hold?"Hold position":order==Instruction.Ride?"Use nearby transport":"Recall to ramp");
        }
        internal void Trigger(){
            int frame=Time.frameCount;
            bool first=!held||(frame-lastFrame>2&&Released(frame));
            lastPoll=Time.unscaledTimeAsDouble;
            lastFrame=frame;
            if(first){
                pressed=Time.time;held=true;allRequested=false;
                Command();return;
            }
            if(!allRequested&&Time.time-pressed>.56f&&order==Instruction.Dispatch&&queued>0&&!stopped){
                allRequested=true;queued=Max(0,aboard-inTransit);
                if(lanesSet)PrepareFile();
                Notify("All teams · "+(queued+inTransit));
            }
        }
        internal void Command(){
            if(!live||!plane||disposed||station==null)return;
            if(returning)return;
            if(order==Instruction.Dispatch&&Receiving){Notify("Boarding · "+aboard+" aboard");return;}
            if(order!=Instruction.Dispatch){
                selected=Goal.Choose(plane);
                int moved=Flight.Order(this,order,selected);
                Notify(moved==0?"No available team":moved+(moved==1?" team · ":" teams · ")+order);return;
            }
            if(ServiceFreight())return;
            if(inTransit>0||queued>0){
                stopped=!stopped;
                if(!stopped){signal=Time.time;decision=0;}
                Notify(stopped?"Hold · Link guns to cancel":"Continue");return;
            }
            if(aboard==0){Notify("Deck clear");return;}
            selected=brief=Goal.Choose(plane);
            walkOut=Grounded;roping=HoverDrop;nextJump=roping?0:nextJump;signal=Time.time;decision=0;lanesSet=false;streaming=false;
            stopped=false;queued=Min(aboard,manifest.SeatsPerPass);
            KeepOpen();Notify((walkOut?"Unload ":roping?"Fast rope ":"Drop ")+queued+" · "+brief.Name);
        }
        void PrepareFile(){
            // A hold can resolve after the first person has already unbuckled
            // when the ramp was open before Fire. One team and slow runs keep
            // their normal spacing. The narrow single-aisle UH-90 cannot
            // overlap starts on opposite benches safely.
            if(!streaming&&!walkOut&&!roping&&allRequested&&queued+inTransit>8&&cabin!=Cabin.Ibis)
                streaming=Person.Flat(plane.rb.linearVelocity-plane.GetWindVelocity()).sqrMagnitude>36f*36f;
        }
        float NextStart(int index,float seed){
            if(!streaming)return (walkOut?1.21f:1.36f)+.1f*Sin(seed);
            // Crossing the aisle from the opposite bench takes longer than
            // joining from a row farther back. Subtract that row's walk time
            // from the signal gap, without changing anyone's stride.
            bool nextRow=index%cabin.Columns>=cabin.lanes;
            float delay=.838f+.046f*Sin(seed);
            if(nextRow)return delay-.84f*cabin.spacing/2.07f;
            // Share the aisle between the two sides of a row. A short turn
            // following a long one needs a later cue at the bench, otherwise
            // the second person can catch the leader halfway through rising.
            int mate=index+cabin.lanes;
            if(mate<seats.Length&&seats[mate]!=null){
                float lead=seats[index].RiseSeconds,moving=seats[mate].RiseSeconds;
                delay=Max(delay,lead+.215f-.66f*moving);
            }
            return delay;
        }
        internal void Operate(float now,float dt){
            if(held&&Released(Time.frameCount))held=false;
            if(!plane.networked||!plane.rb||plane.disabled||!ramp){
                ReleaseLine();
                if(reserved>0)Withdraw();
                return;
            }
            if(roping||lowering!=null)Lines(dt);
            if(reserved>0)ReturnFile(now);
            if(Flight.action)Flight.action.sound?.DeckMix(this,ramp.IsOpen()?1:queued+inTransit>0?Person.E(0,2.34f,now-signal):0);
            if(climbing>0)KeepOpen();
            bool dispatch=queued+inTransit>climbing;
            if(!dispatch&&Time.time>=lookAgain&&AirCargo.Selected(plane.weaponManager.currentWeaponStation)==this){
                lookAgain=now+.73f;selected=Goal.Choose(plane);
            }
            if(dispatch){
                KeepOpen();
                if(!returning&&now>=decision){
                    decision=now+.122f;
                    safe=CanGo(out reason);
                    if(!safe)Notify(reason);
                    else if(!stopped)Notify(walkOut?"Unload":roping?"Line clear":"Green light",now-signal<4);
                }
                if(!ReadRamp())safe=false;
                if(!returning&&!stopped&&safe&&queued>0){
                    if(!lanesSet){
                        lanesSet=true;
                        PrepareFile();
                        if(cabin.lanes>1)laneTime[1]=Max(laneTime[1],now+(walkOut?.166f:streaming?.416f:.826f));
                    }
                    for(int lane=0;lane<cabin.lanes&&queued>0;lane++){
                        if(now<laneTime[lane])continue;
                        for(int i=0;i<seats.Length;i++){
                            Person s=seats[i];
                            if(s==null||s.on!=this||s.state!=State.Seated||cabin.Lane(i)!=lane)continue;
                            if(!Room(i,lane))break;
                            laneTime[lane]=now+NextStart(i,s.seed);
                            // Both queues may be overdue after an interruption.
                            // Keep a little separation between the stand cues.
                            if(streaming&&cabin.lanes==2)
                                laneTime[1-lane]=Max(laneTime[1-lane],now+.086f);
                            s.team.Send(Instruction.Dispatch,this,brief);
                            s.StartExit();
                            inTransit++;queued--;break;
                        }
                    }
                }
            }
            if(streaming||firstOut!=null)SpaceFiles(now);
            for(int i=0;i<seats.Length;i++){
                var p=seats[i];
                if(p==null||p.on!=this||!p.rig.Root)continue;
                if(p.state==State.Seated)p.SitStill(now,sway);
                else if(p.state==State.Climb)p.ClimbAboard(now,dt);
                else if(returning||p.state==State.Board||p.state==State.Sit)p.WalkIn(now,dt);
                else p.OnDeck(now,dt,!stopped&&safe,WalkSpace(i));
            }
        }
        bool Room(int i,int lane){
            foreach(var p in seats){
                if(p==null||p.on!=this||p.state==State.Seated||cabin.Lane(p.slot)!=lane)continue;
                if(streaming){
                    // Keep a moving file. Only overlap the stand-up while
                    // the preceding row still has a clear route to the aisle.
                    if(p.state==State.Rise){
                        // A paused row has lost its stagger. Let its leading
                        // soldiers finish their turns before refilling behind.
                        if(p.WaitingToMerge||p.time<.729f&&p.slot/cabin.Columns==i/cabin.Columns)return false;
                    }else if(p.center.z>seats[i].rest.z-.89f&&(p.pace<.76f||p.center.z>seats[i].rest.z-.38f))return false;
                }else if(p.state==State.Rise||p.center.z>seats[i].rest.z-.89f)return false;
            }
            return true;
        }
        float WalkSpace(int index){
            int lane=cabin.Lane(index);
            var mover=seats[index];
            float room=HasGap(Time.time)||ShortGap(Time.time)?99:Max(0,mover.center.z-LeaveZ-.28f);
            foreach(var p in seats){
                if(p==null||p==mover||p.on!=this||p.state==State.Seated||cabin.Lane(p.slot)!=lane)continue;
                float distance=mover.center.z-p.center.z;
                if(distance>0)room=Min(room,distance);
            }
            return room;
        }
        internal void Payload(float outKg){
            float next=removed+outKg;
            if(Abs(next)<.004f)next=0;
            if(floor)floor.ModifyMass(removed-next);
            if(bay)payload(bay)=Max(0,bay.currentMass+removed-next);
            removed=next;
        }
        internal void Depart(Person p){
            if(p.on!=this||seats[p.slot]!=p)return;
            seats[p.slot]=null;Payload(p.Weight);aboard--;inTransit--;sent++;
            p.team.assigned=false;
            p.on=null;p.slot=-1;p.transferFrame=Time.frameCount;
            p.rig.Root.SetParent(Flight.action.transform,true);
            p.rig.InWorld();
            if(queued+inTransit==0)Notify("Clear · "+aboard+" aboard");
        }
    }
}
