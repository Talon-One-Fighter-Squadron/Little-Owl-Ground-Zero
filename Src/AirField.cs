using System;
using UnityEngine;
using NuclearOption.Networking;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal sealed partial class Person {
        internal Container body;
        // Keep the native scan cadence, sight radius, target signature, line
        // tests and HQ reporting. Specialists can also follow a jet on a pass.
        static readonly System.Reflection.FieldInfo trackSpeed=HarmonyLib.AccessTools.Field(typeof(TargetDetector),"maxSpeed");
        TargetDetector lookout;
        internal bool capturing;
        Transform proxy;
        internal GlobalPosition boots,meeting;
        internal float fallSpeed,distance;
        internal int landings;
        internal V point=>boots.ToLocalPosition();
        internal V direction=>facing*V.forward;
        internal static V Flat(V p){p.y=0;return p;}

        internal bool Claim(Unit a,V pos){
            if(body||!a||!a.IsServer)return false;
            if(!Encyclopedia.Lookup.TryGetValue(Transport.GuardId,out var definition))return false;
            Flight.creating=true;
            try{
                bodyHull=null;hullLevel=-1;
            body=Spawner.i.SpawnUnit(definition,pos,rig.Root.rotation,V.zero,a,(a as Aircraft)?.Player) as Container;
            }finally{Flight.creating=false;}
            return BindFootBody();
        }
        bool BindFootBody(){
            if(!body)return false;
            proxy=body.transform;
            lookout=body.GetComponent<TargetDetector>();
            if(lookout&&(role==Job.Scout||launcher==TubeRole.Stinger))
                trackSpeed?.SetValue(lookout,235f);
            Flight.AddBody(this);extraVisibility=0;
            if(health<1){var hp=body.GetComponent<UnitPart>();if(hp)hp.hitPoints=Min(hp.hitPoints,health*100);}
            Transform sample=body.transform.Find("LB_Rider");
            if(sample)sample.gameObject.SetActive(false);
            if(body.rb){
                if(!body.rb.isKinematic){body.rb.linearVelocity=V.zero;body.rb.angularVelocity=V.zero;}
                body.rb.useGravity=false;body.rb.isKinematic=true;
                // This body represents a walker. A cargo pallet's separate proximity
                // trigger wakes its buoyancy and wind simulation when a neighbour
                // enters. Keep the damage box, parts and optical scanner untouched.
                if(body.IsHost){
                    var wake=body.GetComponentInChildren<CollisionTriggerZone>(true);
                    if(wake&&wake.TryGetComponent<SphereCollider>(out var sensor)&&sensor.isTrigger)
                        sensor.enabled=false;
                    body.CheckRadarAlt();
                    body.Networkkinematic=true;
                }
            }
            return true;
        }
        internal void Capture(bool active){
            if(active&&FieldMedical.Wounded(this))active=false;
            if(capturing==active)return;
            if(body&&body.IsServer)body.ModifyCaptureStrength(active?1:-1);
            if(lookout)lookout.activated=active&&lookout.IsOperational();
            capturing=active;
        }
        void Retire(){
            Capture(false);
            Flight.RemoveBody(this);
            Unwatch();
            proxy=null;
            if(!body)return;
            var hp=body.GetComponent<UnitPart>();if(hp)health=Min(health,Clamp01(hp.hitPoints*.01f));
            simulation=null;
            var col=body.GetComponent<BoxCollider>();if(col)col.enabled=false;
            if(body.IsServer)body.ServerObjectManager.Destroy(body.gameObject);
            lookout=null;body=null;
        }
        internal void DropOut(V force){
            ClearDoorView();
            if(state==State.Field||state==State.Landing)Flight.action?.sound?.Say(this,Airborne.Report.Lost,Time.time);
            Capture(false);
            Flight.RemoveBody(this);
            Unwatch();
            if(body&&!body.disabled){
                var part=body.GetComponent<UnitPart>();
                if(part)part.TakeDamage(0,0,1,0,220,PersistentID.None);
            }
            if(rig.Root){
                var pair=crew;
                bool atGun=pair!=null&&state==State.Field&&stationKeeping&&pair.stand!=null&&pair.elapsed>.705f;
                if(AirNetwork.Host)AirNetwork.Fell(this,force,atGun?pair:null);
                if(collect!=null&&collect.tube!=TubeRole.None)collect.AbandonTube(Time.time);
                Flight.action?.LeaveTube(this);
                if(pair!=null)pair.Lost(this);
                rig.Root.SetParent(null,true);
                var rest=rig.Root.gameObject.AddComponent<LastPose>();
                rest.Begin(rig,id,body?body.transform:rig.Root,force);
                if(atGun)rest.ReleaseStation(pair.heading,pair.gun==this);
            }
            if(chute!=null)chute.Remove();
            state=State.Gone;health=0;
        }
        internal void Outside(float now,float dt){
            if(!body||body.disabled||health<=0){rig.FillPose();DropOut(direction*(pace*.8f));return;}
            time+=dt;
            if(van!=null&&state!=State.Field){RideAlong(now);return;}
            if(state==State.FastRope){DownLine(now,dt);return;}
            if(state==State.LineClear){OffLine(now);return;}
            if(state==State.StepDown){ExitStep(now);return;}
            if(state==State.Freefall||state==State.Canopy){Falling(now,dt);return;}
            if(state==State.Clearing||state==State.Landing){Settle(now,dt);return;}
            if(state==State.Field){
                if(directControlled&&!FieldMedical.Wounded(this)&&FieldControl.Drive(this,now,dt))return;
                March(now,dt);
            }
        }
        void Ground(V floor,V move,float speed){
            fallSpeed=speed;relax=0;
            Foley(speed>0?Noise.Touch:Noise.Dirt0,speed>0?.534f:.404f,39f,true);
            if(speed>11.5f||floor.y<WaterManager.GetPositionOnWater(floor).y+.005f){
                DropOut(move+V.down*Clamp(speed,.1f,8));return;
            }
            float fan=(id%2==0?1:-1)*(31f+9f*(id%4));
            boots=floor.ToGlobalPosition();
            V clearDir=Q.Euler(0,fan,0)*direction;
            if(speed>0&&Flat(move).sqrMagnitude>.55f)
                clearDir=Q.Euler(0,(id%2==0?1:-1)*(78f+Abs(Sin(seed))*12),0)*direction;
            meeting=boots+(speed>0?clearDir*(6.5f+(id%3)*1.55f):ClearLane());
            state=State.Landing;
            time=0;knee=0;onPost=0;ResetPost();
            landings++;
            groundContact=boots;
            movedClear=advancing=regaining=false;
            passUntil=skirtUntil=skirtCheck=clearOfEdge=stepCheck=0;
            // Carry the leg that reached out from the sill into the plant.
            // On a parachute landing use the same stagger as final approach.
            Feet(boots.AsVector3(),facing,speed>0?.095f:.104f,speed>0?.078f:-takeFoot*.132f);
            lastFoot=speed>0?1:-takeFoot;
            arrival=rig.Root.position-floor;
            arrivalQ=rig.Root.rotation;
            Capture(true);
            Flight.action.activeGround=true;
            runout=speed>0?Flat(move).magnitude:0;
            pace=speed>0?Min(3.28f,runout):Max(1.22f,pace);
            lastSpeed=pace;
            if(speed>0&&Transport.Support(floor+V.up*.36f,.79f,out _,out var normal)){
                V tilt=Q.Inverse(facing)*normal;
                slopeAlong=Clamp(tilt.z,-.52f,.52f);
                slopeAcross=Clamp(tilt.x,-.52f,.52f);
            }else slopeAlong=slopeAcross=0;
        }
        GlobalPosition groundContact;
        float runout,slopeAlong,slopeAcross,relax;
        V arrival;
        Q arrivalQ;
        GlobalPosition exitHip,exitFloor;
        float stepSpan;
        Posture priorFall;
        void Dismount(V floor,V heading,Q yaw){
            exitHip=rig.Root.position.ToGlobalPosition();
            arrivalQ=yaw;
            float gap=Max(0,exitHip.y-floor.GlobalY()-.766f);
            stepSpan=Clamp(Sqrt(2*gap/9.81f)+.065f,.212f,.478f);
            V ahead=floor+heading*stepSpan*Max(1.22f,pace);
            if(Transport.Support(ahead+.48f*V.up,1.35f,out var lower,out _))floor=lower;
            exitFloor=floor.ToGlobalPosition();
            facing=Q.LookRotation(heading);
            time=0;state=State.StepDown;
        }
        void ExitStep(float now){
            float t=Clamp01(time/stepSpan);
            V hip=exitHip.ToLocalPosition();
            V stepTo=exitFloor.ToLocalPosition();
            var p=priorDeck;
            float drop=hip.y-stepTo.y-.718f;
            V pos=V.Lerp(hip,stepTo,t);
            pos.y=hip.y-drop*t*t;
            float commit=E(.13f,.94f,t);
            p.time=now+seed;p.pitch+=7*commit;p.nod+=5*Sin(PI*t);
            float knee=Sin(PI*t);
            float reach=Ease(t);
            p.footL=V.Lerp(p.footL,new V(-.104f,-.615f,takeFoot*.132f),reach)+V.up*(takeFoot<0?.116f:.039f)*knee;
            p.footR=V.Lerp(p.footR,new V(.104f,-.615f,-takeFoot*.132f),reach)+V.up*(takeFoot>0?.116f:.039f)*knee;
            p.rotL=Q.Slerp(p.rotL,Q.Euler(0,-7,0),reach);p.rotR=Q.Slerp(p.rotR,Q.Euler(0,7,0),reach);
            rig.Place(pos,Q.Slerp(arrivalQ,facing,t));rig.AirPose(ref p);
            SyncBody(pos);
            if(t>=1)Ground(stepTo,direction,0);
        }
        void Settle(float now,float dt){
            bool walk=fallSpeed<=0;
            float duration=walk?.332f:1.91f+.09f*Sin(seed);
            float u=Min(1,time/duration);
            if(chute!=null)chute.Gather(groundContact.ToLocalPosition(),u,wind);
            if(!walk){
                Once(11,u>.084f,Noise.Scrape,.327f);
                Once(12,u>.124f,Noise.Grass,.216f,48f);
                Once(13,u>.294f,Noise.Release,.347f);
                Once(14,u>.594f,Noise.Sling,.315f);
            }
            if(walk){
                Advance(direction,1.66f,dt);
                PoseWalk(now,dt,.32f*(1-E(.23f,1,u))+.135f*Sin(PI*u),0);
            }else{
                // Absorb the vertical impulse first. Start clearing the lines
                // while regaining height, and keep the drift under the feet.
                float breeze=E(.38f,3.14f,runout);
                float weight=Clamp(.83f+.18f*breeze+.12f*Abs(slopeAlong),.78f,1.08f);
                float compress=Clamp01(time/(.182f+.033f*weight));
                float sink=(2-compress)*compress*(1-E(.112f,.569f,u));
                float gather=E(.105f,.439f,u);
                float moveOut=E(.248f,.883f,u);
                float recover=E(.73f,1,u);
                V aim=Flat(meeting-boots);
                V target=V.Slerp(direction,aim.normalized,E(.226f,.888f,u)*.73f);
                float run=Min(runout,3.28f)*(1-.78f*gather);
                Advance(target,Max(run,2.03f*moveOut),dt);
                float focus=1-E(.56f,.994f,u);
                var p=new Posture{
                    time=now+seed,pitch=Lerp(priorFall.pitch,3+sink*(29+9*breeze-8*slopeAlong),E(0,.127f,u)),
                    lean=sink*(8*Sin(seed)+11*slopeAcross),
                    nod=Lerp(priorFall.nod,2+1.4f*Sin(seed+now*2.22f)+20*E(.213f,.433f,u)*(1-E(.49f,.79f,u)),E(0,.21f,u)),
                    look=Lerp(priorFall.look,Lerp(5*Sin(.87f*now+seed),22*Sin(seed+5*u),focus),E(0,.286f,u)),
                    twist=5*Sin(seed+now*1.732f)*recover,
                    release=E(.139f,.296f,u)*(1-E(.46f,.63f,u)),
                    secure=1-E(.536f,.924f,u),straps=1-E(.363f,.618f,u),
                    rightGoal=new V(.062f,.256f,.245f),rightFacing=Q.Euler(31,-43,4)
                };
                float height=Lerp(arrival.y,WalkHeight(pace,0),E(0,.365f,u))-.313f*weight*sink;
                WalkFeet(ref p,boots.AsVector3(),facing,direction,dt,pace,ref height);
                float release=E(0,.126f,u);
                p.release=Max(p.release,1-release);p.brace=1-release;
                p.rightGoal=V.Lerp(priorFall.rightGoal,p.rightGoal,release);
                p.rightFacing=Q.Slerp(priorFall.rightFacing,p.rightFacing,release);
                p.leftGoal=priorFall.leftGoal;p.leftFacing=priorFall.leftFacing;
                rig.Place(point+V.up*height,Q.Slerp(arrivalQ,facing,E(0,.24f,u)));
                rig.AirPose(ref p);
            }
            if(u>=1){
                ClearDoorView();
                state=State.Field;time=0;
                if(chute!=null){chute.Leave(now);chute=null;}
            }else if(u>.38f)state=State.Clearing;
            SyncBody(point+V.up*.645f);
        }
        void SyncBody(V p){
            Transform t=proxy;
            if(t){
                // A moving body always needs its position pushed to the game.
                if(pace>.001f){t.SetPositionAndRotation(p,facing);return;}
                t.GetPositionAndRotation(out var old,out var yaw);
                if(!old.Equals(p)||!yaw.Equals(facing))t.SetPositionAndRotation(p,facing);
            }
        }
        float stepCheck,stepGap,clearOfEdge;
        V awayEdge;
        // At an inside corner the last bit of turn momentum can leave a walker
        // closer to a wall than the path probe. Take one deliberate step out
        // before resuming the route. Only run the extra probe on a blocked foot.
        void ClearEdge(V start,V travel){
            if(Time.time<clearOfEdge||approachOver>Time.time)return;
            if(!Physics.SphereCast(start+V.up*.329f,.131f,travel,out var hit,.62f,
                PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore)||hit.normal.y>.69f)return;
            var dir=Flat(hit.normal);
            if(dir.sqrMagnitude<.67f)return;
            awayEdge=dir.normalized;clearOfEdge=Time.time+.716f;
        }
        // Hold the chosen shoulder for a short arc around the obstacle. Use
        // the normal already returned by the stride cast, never a fresh fan.
        V skirt,skirtFace;
        float skirtUntil,skirtCheck;
        internal int bends,feels,jam,held;
        void Skirt(V at,V dir,RaycastHit hit,float now){
            if(skirtCheck>now||skirtUntil>now||hit.normal.y>.64f||hit.normal.y<-.59f||
               state!=State.Field||CrossStep||Sheltered||van!=null||ride||stationKeeping||
               collect!=null||approachOver>now||hullUntil>now||managedKnee||hit.rigidbody)return;
            V normal=Flat(hit.normal).normalized;
            float into=V.Dot(dir,normal);
            if(into>-.23f)return;
            V leg=Flat(meeting-boots);
            if(leg.sqrMagnitude<.34f||V.Dot(leg,normal)>-.13f)return;
            skirtCheck=now+.39f;
            V tangent=new V(normal.z,0,-normal.x);
            float bias=V.Dot(leg.normalized,tangent);
            if(Abs(bias)<.26f){
                float offset=V.Dot(at-hit.collider.bounds.center,tangent);
                if(Abs(offset)>.12f)bias=offset;
                else if(Abs(steer)>.11f)bias=steer*V.Dot(tangent,new V(dir.z,0,-dir.x));
            }
            if(bias<0)tangent=-tangent;
            for(int choice=0;choice<2;choice++){
                V along=tangent*(choice==0?1:-1)+normal*.195f;
                feels++;
                if(!Footing.Leg(at,at+along*1.16f,out _,.269f))continue;
                skirt=along.normalized;skirtFace=normal;
                skirtUntil=now+.84f;clearOfEdge=0;bends++;
                return;
            }
        }
        V lastAhead;
        internal int checkedSteps,halts;
        internal void Advance(V heading,float speed,float dt,bool sidestep=false){
            float clock=Time.time;
            if(pace<=0&&(speed<=0||speed<=.085f&&clearOfEdge<=clock)){
                closeStep=false;
                steer=MoveTowards(steer,0,dt*5.38f);
                return;
            }
            V start=point;
            Avoid(ref heading,ref speed,dt,clock);
            bool alongHull=hullUntil>0&&hullUntil>clock;
            if(alongHull)ClearHull(ref heading,ref speed);
            if(skirtUntil>clock){
                if(alongHull||ride||van!=null||stationKeeping||CrossStep||Sheltered||approachOver>clock||
                   heading.sqrMagnitude<.1f||V.Dot(heading,skirtFace)>.02f||V.Dot(heading,skirt)<-.58f)skirtUntil=0;
                else{
                    float blend=E(0,.205f,skirtUntil-clock);
                    heading=V.Lerp(heading,skirt,blend).normalized;
                    speed=Min(speed,1.96f);
                }
            }
            if(clearOfEdge>clock&&heading.sqrMagnitude>.001f&&approachOver<clock){
                float gap=V.Dot(awayEdge,heading);
                if(gap<.53f)heading=(heading+awayEdge*(.53f-gap)).normalized;
                speed=Min(1.61f,Max(.38f,speed));
            }
            if(!sidestep&&heading.sqrMagnitude>.001f&&speed>=.09f){
                if(V.Dot(heading,direction)<.45f)speed=Min(speed,.56f);
                Q desiredFacing=Q.LookRotation(heading);
                float angle=dt*(speed>2?205:158);
                // With a normalized heading, dot >= .99999 is within .513 degrees.
                // In that case RotateTowards would only return the destination.
                facing=angle>=.54f&&Abs(Q.Dot(facing,desiredFacing))>=.99999f?
                    desiredFacing:Q.RotateTowards(facing,desiredFacing,angle);
            }
            pace=MoveTowards(pace,speed>.085f?speed:0,dt*(speed>pace?3.27f:6.81f));
            if(pace<.001f)return;
            if(sidestep&&heading.sqrMagnitude>.01f)travelDir=heading.normalized;
            else if(!CrossStep||travelDir.sqrMagnitude<.01f)travelDir=direction;
            if(hullUntil>0&&hullUntil>clock)GlideAroundHull(ref travelDir);
            float travel=OpenStride(travelDir,pace*dt);
            if(travel<pace*dt){if(travel<.00002f)held++;pace=travel/Max(.0001f,dt);}
            if(state==State.Field||state==State.Approaching){
                // Refresh on a change of heading and as the reserved step
                // expires. Retain the unspent portion between render frames.
                if(stepCheck<=0||V.Dot(lastAhead,travelDir)<(stepGap<.26f?.997f:.968f)||stepGap<travel+.012f){
                    lastAhead=travelDir;
                    stepCheck=.117f+.022f*Sin(seed);
                    checkedSteps++;
                    if(!Footing.Sweep(start,travelDir,.71f+pace*pace*.081f,.274f,out stepGap,out var hit)&&
                       stepGap<.46f+.245f*pace&&speed>.18f)Skirt(start,travelDir,hit,clock);
                }
                if(stepGap<.49f&&approachOver>0&&TakeStep(start,pace))return;
            stepCheck-=dt;
                if(stepGap<.075f+pace*pace*.074f)pace=Max(0,pace-11.2f*dt);
                travel=Min(pace*dt,Max(0,stepGap-.015f));
                if(travel<=.00002f){if(stepGap<.126f){jam++;if(skirtUntil<=clock)ClearEdge(start,travelDir);}pace=0;halts++;return;}
                stepGap-=travel;
            }
            V p=start+travelDir*travel;
            if(strideSpan.Find(p,travelDir,travel,state==State.Field,stepGap,out var ground)&&ground.y>Datum.LocalSeaY+.015f){
                if(state==State.Field&&Abs(ground.y-start.y)>.248f+travel*.57f){pace=0;halts++;return;}
                boots=ground.ToGlobalPosition();distance+=travel;
            }else pace=0;
        }
        float fieldLook;
        void PoseWalk(float now,float dt,float crouch,float look){
            // Orders and cover changes can change the desired look in a single tick.
            // Only smooth the free glance. The aimed pose still follows the optic.
            fieldLook=MoveTowards(fieldLook,look,dt*151f);
            if(relax!=1)relax=MoveTowards(relax,1,dt*(1.07f+.095f*Sin(seed)));
            float drop=state==State.Field&&pace<.29f&&crouch>.4f&&(stationKeeping||collect!=null)?
                E(.4f,.78f,crouch)*(stationKeeping?1-E(.028f,.173f,crew.rolling):1):0;
            float h=WalkHeight(pace,crouch);
            if(drop!=0||knee!=0||upperSet!=0||prone!=0||managedKnee||
               stancePlan!=FiringPose.Free||state!=State.Field)
                WeightTransfer(dt,ref drop,ref h,crouch);
            var p=new Posture{
                time=now+seed,look=fieldLook+5*Sin(.87f*now+seed),nod=2+1.4f*Sin(seed+now*2.22f),
                pitch=3+crouch*21,twist=5*Sin(seed+now*1.732f),trail=Ease(relax)
            };
            if(!LockedFeet(ref p,ref h)){
                // Keep decision, sight, firing, animation transitions and turret dependencies
                // synchronous. A settled carry pose has no work left after the step itself.
                var pass=refreshing?null:Flight.action.fieldSolves;
                if(pass!=null&&(state!=State.Field||cacheFooting||pace<=.11f||ride||van!=null||
                   stationKeeping||collect!=null||selectedTube!=null||pull>0||ready>0||knee!=0||managedKnee||
                   hullLevel>0||prone>0||lean!=0||Signalling(now)||FieldMedical.Busy(this)||
                   Sheltered||coverBlend>0||raiseBlend>0||turnIntoCover!=0||stores.changing||
                   wantShoulder||punch>0||settle>0||response!=0||shouldering>0))pass=null;
                V move=stationKeeping||CrossStep||now<freeAfter?travelDir:direction;
                float visualStep=dt;
                if(CombineStep(ref p,h,move,ref visualStep,pass))return;
                if(WalkFeet(ref p,boots.AsVector3(),facing,move,visualStep,pace,ref h,pass:pass))return;
                if(cacheFooting)SaveFeet(ref p,h);
            }
            if(state==State.Field&&(Sheltered||coverBlend>0||raiseBlend>0||turnIntoCover!=0))GuardPose(ref p,dt,now);
            if(state==State.Field){
                if(ready!=0||shouldering!=0||wantShoulder||stores.changing||response!=0||punch!=0||settle!=0)
                    ActionPose(ref p,h,dt);
                if(stationKeeping)CrewPose(ref p,h,dt);else if(collect!=null)RecoverPose(ref p,h);
            }
            if(state==State.Field&&collect==null&&Signalling(now))SignalPose(ref p,now,dt);
            if(pull>0)PresentTube(ref p);
            if(prone>0)LowPose(ref p,ref h);
            if(assisting!=null)FieldMedical.AssistPose(this,ref p,h,now);
            else if(injury!=null)InjuredPose(ref p,now,ref h);
            if(managedKnee||hullLevel>0)FitPost();
            if(lean!=0){
                if(!directControlled&&state==State.Field&&(Sheltered||coverBlend>0)){
                    // Load the outside knee with the hips between the soles.
                    // Leave both planted goals to the ordinary leg solver.
                    float edgeWeight=guardAmount;
                    p.shift.x+=.041f*lean*edgeWeight;
                    p.shift.z+=.03f*Abs(lean)*edgeWeight;
                    p.pitch+=5.4f*Abs(lean)*edgeWeight;
                    p.lean-=6.2f*lean;
                }else p.lean-=12.6f*lean;
                if(directControlled){
                    // The pelvis shares the reach. Preserve planted feet below.
                    p.shift.x+=.101f*lean;
                    p.shift.y-=.018f*lean*lean;
                }
            }
            if(ride||van!=null)priorDeck=p;
            V center=point+V.up*h;
            if(p.shift.z!=0||p.shift.x!=0){
                p.footL-=p.shift;p.footR-=p.shift;
                center+=facing*p.shift;
            }
            bool passive=state==State.Field&&focus==null&&!ride&&van==null&&collect==null&&
                !stationKeeping&&selectedTube==null&&pull<=0&&ready<=0&&knee<=.001f&&
                !stores.changing&&p.observe<=0&&p.shoulder<=0&&p.launch.draw<=0&&p.secure<=0;
            // Knee stamps use the posed shin before the end of the frame.
            // Only nearby contact stamps read the knee joint before the end of
            // this frame. The eye and weapon stay current for the firing checks.
            bool immediate=refreshing||stationKeeping||collect!=null||van!=null||ride||state!=State.Field||
                knee>.362f&&Flight.action.contacts!=null&&Flight.action.contacts.Shade(point)>.01f;
            // Firing reads the muzzle and eye immediately. On all other frames a
            // visible soldier can finish the complete rig on the pose workers.
            // Keep the same-frame barrier before any camera or next scan runs.
            bool workerSafe=selectedTube==null&&pull<=0&&
                (focus==null||!observe||!wantShoulder||ready<.998f||now<actAt||now<restUntil||now<gripFire);
            var visualFacing=facing;
            if(injury!=null&&towEnd>now&&!EvacWalking&&!injury.basket){
                float left=TowRemaining(now);
                center+=towOffset*left;
                visualFacing=Q.Slerp(facing,towTurn,left);
            }
            rig.FieldPose(ref p,center,visualFacing,passive,immediate?null:Flight.action.fieldSolves,workerSafe);
        }
        void March(float now,float dt){
            if(injury!=null){PatientStep(now,dt);return;}
            if(assisting!=null&&!directControlled){AssistStep(now,dt);return;}
            stores.Tick(this,dt);
            Eject(now);
            if(vaulting||collect!=null||stationKeeping||ride||van!=null)coastDebt=0;
            else if(Cruise(now,ref dt))return;
            if(vaulting){
                Vault(now,dt);return;
            }
            if(collect!=null){
                Collect(now,dt);
                SyncBody(point+V.up*.645f);
                return;
            }
            if(stationKeeping&&crew!=null&&(crew.Live||crew.WaitAtRest)){
                ToStation(now,dt);
                SyncBody(point+V.up*.645f);
                return;
            }
            FieldStep(now,dt);
            if(vaulting){Vault(now,dt);return;}
            Motion(now,dt);
            if(selectedTube!=null)DischargeTube(now);
            if(focus!=null)FireAfterPose(now);
            SyncBody(point+V.up*.645f);
        }
    }
}
