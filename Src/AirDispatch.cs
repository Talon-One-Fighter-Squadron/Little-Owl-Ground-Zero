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
        // For a planned C-75 approach the team may line up before crossing
        // the shoreline. Both the release window and ClearBelow still gate
        // every actual jump. Player flights always use the normal controls.
        internal bool approachFile,overZone;
        bool releaseHeld;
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
            if(tangent.z<.91f||Abs(tangent.x)>.11f)return false;
            // On a low UH-90 touchdown the apron can support the deployed
            // panel nearly level. Never infer an open ramp just from slope.
            // Keep every door check above and the live CanGo exit probes.
            if(tangent.y<.063f&&(!medicalWalkOut||!Grounded||!walkOut||
               tangent.y<-.023f||Abs(stopAngle-RampDrive.at(ramp))>.24f))return false;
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
        // Set travel once per troop exchange, leaving the actual door
        // drive, suspension, damage and maximum step checks in control.
        static class RampDrive {
            internal static readonly AccessTools.FieldRef<BayDoor,float> speed=
                AccessTools.FieldRefAccess<BayDoor,float>("openSpeed");
            internal static readonly AccessTools.FieldRef<BayDoor,float> end=
                AccessTools.FieldRefAccess<BayDoor,float>("hingeAngle");
            internal static readonly AccessTools.FieldRef<CargoRamp,float> at=
                AccessTools.FieldRefAccess<CargoRamp,float>("currentAngle");
        }
        float factoryAngle,stopAngle,openingRate,landingRate;
        bool boardingStop,softStop,medicalWalkOut;
        void FootRamp(){
            if(softStop)return;
            bool jet=cabin==Cabin.Mercator;
            if(!boardingStop){
                if(!Grounded)return;
                boardingStop=true;
                factoryAngle=stopAngle=RampDrive.end(ramp);
                openingRate=RampDrive.speed(ramp);
                bool ibis=cabin==Cabin.Ibis;
                // Keep this for the whole file if the casualty exits first.
                medicalWalkOut=ibis&&walkOut&&!Receiving&&FieldMedical.Aboard(this);
                if(Abs(factoryAngle+(jet?28f:ibis?30f:33f))<.05f){
                    // The aft corners hit first on cross-slopes. Sample
                    // their fully extended positions in airframe space.
                    float low=10;
                    var hull=plane.transform;
                    for(int k=-1;k<=1;k+=2){
                        V corner=jet?new V(k*3.22f,-4.49f,-19.58f):ibis?
                            new V(k*.825f,-2.68f,-7.36f):new V(k*1.69f,-5.20f,-11.88f);
                        V heel=hull.TransformPoint(corner);
                        if(Transport.Support(heel+V.up*.47f,1.02f,out var ground,out _))
                            low=Min(low,heel.y-ground.y);
                    }
                    // The wider VL-49 can settle appreciably while its ramp opens.
                    // Only limit hinge travel. Footing still uses the live panel.
                    float lift=Clamp((jet?.065f:ibis?.117f:.165f)-low,0,jet?.23f:ibis?.135f:.409f);
                    if(lift>.008f){
                        stopAngle=factoryAngle+Rad2Deg*lift/cabin.run;
                        RampDrive.end(ramp)=stopAngle;
                    }
                }
            }
            // Start easing before a slow frame can use up all the clearance.
            float brake=Max(jet?6.8f:4.5f,openingRate*Min(.4f,Time.deltaTime*1.6f));
            if(Abs(stopAngle-RampDrive.at(ramp))>brake)return;
            softStop=true;
            landingRate=Min(openingRate,jet?2.45f:6.8f);
            RampDrive.speed(ramp)=landingRate;
        }
        void RestoreRampTravel(){
            if(!boardingStop)return;
            if(ramp){
                if(RampDrive.end(ramp)==stopAngle)RampDrive.end(ramp)=factoryAngle;
                if(softStop&&RampDrive.speed(ramp)==landingRate)RampDrive.speed(ramp)=openingRate;
            }
            boardingStop=softStop=medicalWalkOut=false;
        }
        void KeepOpen(){
            if(disposed||!ramp||!plane||!live)return;
            if((cabin==Cabin.Ibis||cabin==Cabin.Tarantula||cabin==Cabin.Mercator)&&
                (Receiving||walkOut&&queued+inTransit>0))FootRamp();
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
            // A fully deployed AI formation can reach a shoreline while
            // the crew are still filing down the ramp. Sample the far end
            // of the expected drift as well, only on an active jet run.
            int checks=approachFile&&overZone?3:2;
            for(int i=1;i<=checks;i++){
                var next=w+new V(velocity.x,0,velocity.z)*(i*1.35f);
                if(!Transport.Support(next+V.up*2,Max(plane.radarAlt+150,500),out var land,out var slope)||
                    land.y<WaterManager.GetPositionOnWater(land).y+.02f||next.y-land.y<clearance||slope.y<.56f)return false;
            }
            return true;
        }
        // The two Mercator lanes must not release level with each other.
        // Successive jumpers also need separation during a slow pass.
        internal bool HasGap(float now)=>!releaseHeld&&(walkOut||now>=nextJump&&(!roping||lowering!=null&&lowering.Available));
        // For a short separation interval the other file can still walk
        // toward the edge. With a slow carrier, keep the planted waiting pose.
        internal bool ShortGap(float now)=>!releaseHeld&&streaming&&nextJump>now&&nextJump-now<.49f;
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
            if(releaseHeld)return LeaveZ+.34f;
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
        internal void SwitchOrder()=>ChooseOrder(null);
        internal void ChooseOrder(Goal? reported){
            if(returning)return;
            if(stopped&&queued+inTransit>0){StandDown();return;}
            order=(Instruction)(((int)order+1)%5);
            selected=reported??Goal.Choose(plane);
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
                SendAll();
            }
        }
        internal bool SendAll(){
            if(personalExit!=null||order!=Instruction.Dispatch||queued<=0||stopped||allRequested||returning)return false;
            allRequested=true;queued=Max(0,DispatchCount-inTransit);
            if(lanesSet)PrepareFile();
            Notify("All teams · "+(queued+inTransit));
            return true;
        }
        internal void Command()=>PilotCommand(null);
        Team personalExit;
        internal bool PersonalExit(Team group){
            if(!CanReceive||station==null||!floor||floor.IsDetached()||lowering!=null||roping||approachFile)return false;
            personalExit=group;brief=default;
            walkOut=true;signal=Time.time;decision=0;lanesSet=streaming=stopped=allRequested=false;
            queued=group.LiveSeats();KeepOpen();
            return true;
        }
        internal void PilotCommand(Goal? reported){
            if(!live||!plane||disposed||station==null)return;
            if(OwlAboard&&order==Instruction.Dispatch){carriedOwl.Dispatch();return;}
            if(returning)return;
            if(order==Instruction.Dispatch&&Receiving){Notify("Boarding · "+aboard+" aboard");return;}
            if(order!=Instruction.Dispatch){
                selected=reported??Goal.Choose(plane);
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
            if(!Grounded&&FieldMedical.Aboard(this)){Notify("CASEVAC · land to unload");return;}
            personalExit=null;
            selected=brief=reported??Goal.Deploy(plane);
            walkOut=Grounded;roping=HoverDrop;nextJump=roping?0:nextJump;signal=Time.time;decision=0;lanesSet=false;streaming=false;
            stopped=false;queued=Min(DispatchCount,manifest.SeatsPerPass);
            if(queued==0){roping=false;Notify("Land to unload players");return;}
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
        // Keep the stand cue, seat turn and aisle stride in phase. Scale
        // only ground exchanges on the two enclosed helicopter ramps.
        internal const float HeloWalkScale=.84f;
        internal float RampTimeScale=>walkOut&&cabin.HeloRamp?HeloWalkScale:1f;
        float NextStart(int index,float seed){
            if(!streaming)return ((walkOut?1.21f:1.36f)+.1f*Sin(seed))*RampTimeScale;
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
        // An enclosed passenger is already attached to the moving floor.
        // Once uniforms have loaded, retain the last local pose outside a
        // close view. Check the camera once per bay, never once per rider.
        // Flight controls, requests, ramp traffic and sounds still tick.
        bool seatedReady;
        SeatSupply supplies;
        bool CabinInView(){
            var manager=CameraStateManager.i;
            var camera=manager?manager.mainCamera:null;
            if(!camera)return false;
            float radius=cabin.size.z+24f;
            float range=radius*Max(1f,52f/Max(1f,camera.fieldOfView));
            return (camera.transform.position-plane.transform.position).sqrMagnitude<=range*range;
        }
        internal void Operate(float now,float dt){
            if(held&&Released(Time.frameCount))held=false;
            bool waiting=PassengerBlocked;
            if(personalExit!=null){
                if(queued==0&&inTransit==0)personalExit=null;
                else if(!returning&&(now-signal>30f||(roping?CancelPersonalRope():
                        !Grounded||plane.rb.linearVelocity.sqrMagnitude>2.56f)))StandDown();
            }
            if(boardingStop&&(!plane.networked||!plane.rb||plane.disabled||!ramp||
                (!waiting&&!Receiving&&(!walkOut||queued+inTransit==0))||plane.radarAlt>1.5f))RestoreRampTravel();
            if(!plane.networked||!plane.rb||plane.disabled||!ramp){
                ReleaseLine();
                if(reserved>0)Withdraw();
                return;
            }
            if(freightNotice!=null)FinishFreight();
            if(roping||lowering!=null)Lines(dt);
            if(reserved>0)ReturnFile(now);
            if(Flight.action)Flight.action.sound?.DeckMix(this,ramp.IsOpen()?1:queued+inTransit>0?Person.E(0,2.34f,now-signal):0);
            if(climbing>0||waiting)KeepOpen();
            bool dispatch=queued+inTransit>climbing;
            if(!dispatch&&Time.time>=lookAgain&&AirCargo.Selected(plane.weaponManager.currentWeaponStation)==this){
                lookAgain=now+.73f;selected=Goal.Choose(plane);
            }
            if(dispatch){
                KeepOpen();
                if(!returning&&now>=decision){
                    decision=now+.122f;
                    safe=CanGo(out reason);
                    releaseHeld=approachFile&&(!overZone||!safe);
                    if(approachFile&&reason=="Drop path blocked")safe=true;
                    if(!safe)Notify(reason);
                    else if(releaseHeld)Notify("Stand by",false);
                    else if(!stopped)Notify(walkOut?"Unload":roping?"Fast rope ":"Green light",now-signal<4);
                }
                if(!ReadRamp())safe=false;
                if(!returning&&!stopped&&safe&&queued>0&&!waiting){
                    if(!lanesSet){
                        lanesSet=true;
                        PrepareFile();
                        if(cabin.lanes>1)laneTime[1]=Max(laneTime[1],now+(walkOut?.166f:streaming?.416f:.826f));
                    }
                    // A player already in the aisle still owns it. Wait for
                    // the landing and walking handoff before starting the file.
                    var first=walkOut?FirstExit():null;
                    bool notifying=first!=null&&first.state==State.Seated&&personalExit==null&&FieldPassenger.WaitForExit(first);
                    for(int lane=0;lane<cabin.lanes&&queued>0;lane++){
                        if(notifying||now<laneTime[lane])continue;
                        for(int i=0;i<seats.Length;i++){
                            Person s=seats[i];
                            if(s==null||s.on!=this||s.state!=State.Seated||cabin.Lane(i)!=lane)continue;
                            if(personalExit!=null&&s.team!=personalExit)continue;
                            if(first!=null&&s!=first||!walkOut&&PassengerRope.KeepSeat(s))continue;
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
            bool resting=queued==0&&inTransit==0&&!Receiving&&!returning&&!roping&&lowering==null;
            if(supplies.needed){
                if(aboard==0)supplies=default;
                else supplies.Tick(now,plane,this,null,resting&&Grounded&&plane.rb.linearVelocity.sqrMagnitude<.185f);
            }
            if(resting&&seatedReady&&(aboard==0||(!ramp.IsOpen()&&!CabinInView())))return;
            seatedReady=resting;
            for(int i=0;i<seats.Length;i++){
                var p=seats[i];
                if(p==null||p.on!=this||!p.rig.Root)continue;
                if(p.state==State.Seated){
                    p.SitStill(now,sway);
                    if(p.rig.UniformPending)seatedReady=false;
                }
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
            if(supplies.needed)supplies.Changed(null);
            seats[p.slot]=null;Payload(p.Weight);aboard--;inTransit--;sent++;
            p.team.assigned=false;
            p.on=null;p.slot=-1;p.transferFrame=Time.frameCount;
            p.rig.Root.SetParent(Flight.action.transform,true);
            // The local aircraft has its own depth pass. Keep the rider
            // there through the step, jump or first metres of fast rope,
            // so the ramp cannot paint over someone in front of it.
            p.nearRamp=GameManager.IsLocalAircraft(plane);
            if(!p.nearRamp)p.rig.InWorld();
            if(queued+inTransit==0)Notify("Clear · "+aboard+" aboard");
        }
    }
}
