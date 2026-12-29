using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
namespace AH16N {
    internal sealed partial class Transport {
        // Share the seated crew recordings. The airborne copy spatializes
        // them through the existing team sound pool, away from the intercom.
        internal static AudioClip FieldCall(bool port){PrepareRadio();return port?portLock:starboardLock;}
    }
    internal sealed partial class Sentry {
        internal static bool CoveredByOwl(FactionHQ hq,Unit target){
            if(assignments.TryGetValue(target,out var assigned)&&assigned&&assigned.unit&&
               !assigned.lost&&!assigned.unit.disabled&&assigned.unit.NetworkHQ==hq&&assigned.victim==target)return true;
            return flights.TryGetValue(target,out var v)&&v.team==hq&&v.round&&
                v.round.gameObject.activeInHierarchy&&!v.round.disabled;
        }
    }
}
namespace AH16N.Airborne {
    internal sealed partial class Flight {
        internal float nextCall;
        internal float CoverCall(Person p,float now){
            if(now<nextCall||sound==null)return now;
            bool left=(p.team.id&1)==0;
            var clip=Transport.FieldCall(left);
            if(!clip)return now;
            int was=sound.started;
            p.Foley(left?Noise.CallA:Noise.CallB,.64f,53f);
            if(sound.started==was)return now;
            nextCall=now+10f;
            return now+Min(1.2f,clip.length+.075f);
        }
    }
    internal sealed partial class Person {
        internal Candidate selectedTube;
        internal Missile tubeFlight;
        internal Contact tubeContact;
        internal float pull,launchRecoil,settleSight,holdHigh,readyAgain,blockedSince,calledAt,postureAt;
        float fieldTubeUntil;
        internal static float TubeCycle(TubeRole type)=>type==TubeRole.Stinger?3.10f:3.50f;
        internal float TubeUntil=>remainingTubes>0&&readyAgain==fieldTubeUntil&&Time.time<fieldTubeUntil?fieldTubeUntil:0;
        internal int tubeSent,tubePrevented,tubeReaches;
        internal V bore;
        bool manpad=>launcher==TubeRole.Stinger;
        bool Raising=>pull>.0001f||selectedTube!=null;
        bool TubeSteady=>directControlled?pace<=FieldMotor.TubeWalk+.01f:pace<.39f;
        bool TubeView(Candidate c,float now,bool raycast){
            if(c==null||!c.Valid(team.faction)||c.Covered(this,now)||!body||body.disabled||
                c.Endangers(team.faction,now))return false;
            var u=c.unit;
            V center=c.Point(),delta=center-Eye;
            float d=delta.sqrMagnitude;
            if(manpad){
                if(!c.flying||!AirArc.Inside(delta,directControlled)||!AirArc.Ground(delta)||!AirWatch.Hostile(body,u))return false;
            }else{
                if(!Sentry.CanEngage(u)&&!c.Emplacement(team,now)||d<Sentry.Minimum*Sentry.Minimum||d>Sentry.Radius*Sentry.Radius||
                   !team.faction.IsTargetPositionAccurate(u,75)||Sentry.CoveredByOwl(team.faction,u))return false;
                // Let the rifles work on a soft unarmed vehicle in reach.
                if(!directControlled&&c.tier<2&&!c.armed&&u!=assignedContact&&team.incoming!=c&&d<725*725)return false;
                if(delta.y*delta.y>.51f*(delta.x*delta.x+delta.z*delta.z))return false;
            }
            return !raycast||CanView(Eye,u,center);
        }
        internal void StandDown(){
            if(selectedTube!=null&&selectedTube.reserved==this)selectedTube.reserved=null;
            selectedTube=null;tubeContact=null;settleSight=0;calledAt=-1;blockedSince=-1;clearToFire=false;
        }
        internal bool ReviewTube(float now){
            bool free=remainingTubes>0&&now>=readyAgain&&!stores.changing&&!stationKeeping&&collect==null&&
                team.order!=Instruction.Ride&&team.order!=Instruction.Recall&&rig.HasTube;
            if(!free){
                if(selectedTube!=null)StandDown();
                return pull>0;
            }
            if(selectedTube!=null){
                var threat=team.incoming;
                if(selectedTube.equipment&&threat?.unit is GroundVehicle&&team.alarm>now&&
                    !(team.goal.directFire&&assignedContact==selectedTube.unit)){
                    foreach(var mark in team.memory){
                        if(mark.source!=threat||now-mark.updated>.473f||mark.confidence<.32f||!TubeView(threat,now,true))continue;
                        StandDown();break;
                    }
                }
            }
            if(selectedTube!=null){
                if(tubeContact.source==selectedTube&&now-tubeContact.updated<.638f&&TubeView(selectedTube,now,true)){
                    selectedTube.until=now+.85f;
                    return true;
                }
                StandDown();
            }
            if(pull>.15f||Shifting(now)||time<.37f||now<gapNext&&now>seekUntil)return pull>0;
            Contact best=null;float score=0;
            foreach(var c in team.memory){
                var x=c.source;
                if(x==null||x.flying!=manpad||now-c.updated>.473f||c.confidence<.32f||!TubeView(x,now,false))continue;
                float r=(x.location-boots).sqrMagnitude;
                float rank=1+(x==team.incoming&&team.alarm>now?(x.unit is GroundVehicle?10:6):0)+(assignedContact==x.unit?(team.goal.directFire?20:3):0)+(x.armed?1:0)+
                    Min(x.tier,6)*.23f-r/(manpad?14500000f:1650000f);
                if(rank>score&&CanView(Eye,x.unit,x.Point())){best=c;score=rank;}
            }
            if(best==null)return pull>0;
            if(!FindShot(best,now))return false;
            Unwatch();wantShoulder=false;
            // Stop on the current stride before bracing. A long launch is
            // intentional, not a failed attempt to walk to the last mark.
            WatchPost(now);
            selectedTube=best.source;selectedTube.reserved=this;selectedTube.until=now+.85f;
            tubeContact=best;postureAt=now;settleSight=0;calledAt=-1;blockedSince=-1;tubeReaches++;
            return true;
        }
        // Clearance includes other teams, intervening friendly vehicles and
        // the actual aircraft geometry, even while a late row is coming out.
        internal enum Gate:byte { Clear, Expired, Tracking, Wall, Blast, Friend, Behind, Lock, Sight }
        internal Gate refused;
        // Check the actual first segment of flight. A bounding sphere the
        // size of the whole transport spuriously covered clear firing lanes
        // alongside its wings and below the tail. OnlySolid sees the hull.
        Gate Departure(V from,V rear,V axis){
            var plane=team.origin;
            float reach=plane&&(plane.transform.position-from).sqrMagnitude<42*42?42:12;
            if(Physics.SphereCast(from,.164f,axis,out _,reach,PhysicsLayers.OnlySolid,QueryTriggerInteraction.Ignore))
                return Gate.Wall;
            if(Physics.SphereCast(rear,.173f,-axis,out var hit,2.04f,PhysicsLayers.OnlySolid,QueryTriggerInteraction.Ignore)&&
               !(hit.normal.y>.79f&&hit.distance>.885f))return Gate.Blast;
            var near=Flight.action.space.Near(from.ToGlobalPosition(),14);
            while(near.Take(out var p)){
                if(p==this||p.state==State.Gone||p.team.faction!=team.faction)continue;
                V relative=p.point+V.up*.781f-from;
                float along=V.Dot(relative,axis);
                if(along>-.14f&&along<12&&(relative-axis*along).sqrMagnitude<.88f)return Gate.Friend;
                if((p.point-rear).sqrMagnitude<11.6f&&p.rig.InRearPath(rear,-axis*2.28f,.325f))return Gate.Behind;
            }
            return Gate.Clear;
        }
        // Before taking the weapon off the sling, estimate the shoulder
        // frame from the candidate position. The real muzzle and rear cap
        // still have to pass the same checks immediately before discharge.
        bool FindShot(Contact c,float now){
            V toward=(c.source.Point()-Eye).normalized;
            V axis=V.RotateTowards(toward,V.up,(manpad?1.8f:14f)*Deg2Rad,0);
            Q q=Q.LookRotation(axis);
            V viewer=point+V.up*1.407f;
            V anchor=viewer+q*(manpad?new V(.188f,-.041f,.043f):new V(.247f,.147f,.069f));
            V muzzle=anchor+axis*(manpad?StingerArt.Muzzle:JavelinArt.Muzzle);
            V rear=anchor+axis*(manpad?StingerArt.Rear:JavelinArt.Rear);
            Gate obstruction=Departure(muzzle,rear,axis);
            if(obstruction==Gate.Clear)return true;
            refused=obstruction;
            if(now>=gapNext){
                bool moved=MoveForTube(c,now,muzzle,axis,rear);
                if(!moved)gapNext=now+.725f+.19f*Abs(Sin(seed));
            }
            readyAgain=now+.38f;
            return false;
        }
        bool MoveForTube(Contact c,float now,V muzzle,V axis,V rear){
            if(team.guardPost)return false;
            if(c==null||c.source==null||!c.source.Valid(team.faction)||now<gapNext||Shifting(now))return false;
            V forward=Flat(axis).normalized;
            if(forward.sqrMagnitude<.95f)return false;
            var lateral=new V(forward.z,0,-forward.x);
            V here=point;
            int sides=refused==Gate.Wall?20:10;
            for(int i=0;i<sides;i++){
                float step=1.97f+(i/2)*1.81f;
                int sign=((i+id+relocations)&1)==0?1:-1;
                bool high=manpad&&refused==Gate.Blast&&axis.y>.617f;
                V pos=high?here+step*(lateral*sign*.36f-forward):
                    here+step*(lateral*sign+forward*((i&2)==0?.34f:-.113f));
                if(!Footing.Leg(here,pos,out var found)||!TerrainFit.Free(found,this,null,1.63f))continue;
                V d=found-here;
                V sight=c.source.Point();
                if(!CanView(Eye+d,c.source.unit,sight))continue;
                V launch=muzzle+d,cap=rear+d,next=axis;
                if(high){
                    next=V.RotateTowards((sight-Eye-d).normalized,V.up,1.8f*Deg2Rad,0);
                    Q turn=Q.FromToRotation(axis,next);
                    launch=Eye+d+turn*(muzzle-Eye);
                    cap=Eye+d+turn*(rear-Eye);
                }
                if(Departure(launch,cap,next)!=Gate.Clear)continue;
                GoToGap(found,now);
                // Allow time to lower at the old position before walking.
                seekUntil+=1.5f;
                return true;
            }
            return false;
        }
        internal bool TubeStep(float now,float dt){
            if(!Raising)return false;
            if(selectedTube!=null&&(!selectedTube.Valid(team.faction)||team.order==Instruction.Recall||
               now-tubeContact.updated>.71f||selectedTube!=tubeContact.source||!directControlled&&now-postureAt>7))StandDown();
            bool active=selectedTube!=null;
            if(active){
                var dir=(selectedTube.Point()-Eye).normalized;
                V look=Flat(dir).normalized;
                if(!directControlled&&look.sqrMagnitude>.1f)facing=Q.RotateTowards(facing,Q.LookRotation(look),dt*153);
                V aim=V.RotateTowards(dir,V.up,(manpad?1.8f:14f)*Deg2Rad,0);
                if(pull<.002f)bore=aim;else bore=V.RotateTowards(bore,aim,dt*1.83f,0);
            }
            // Direct control already moved this soldier in WalkDirect.
            // Only autonomous crews brake and plant their feet here.
            if(!directControlled&&pace>0){
                Advance(V.zero,0,dt);
                if(!Shifting(now))meeting=boots;
            }
            watch=Max(0,watch-dt);fear=Max(0,fear-dt*.235f);
            bool held=now<holdHigh||active&&TubeSteady&&prone<.025f&&knee<.22f&&V.Dot(direction,Flat(bore).normalized)>.68f;
            float was=pull;
            pull=MoveTowards(pull,held?1:0,dt/(directControlled?(held?.89f:.72f):(held?1.48f:1.27f)));
            launchRecoil=MoveTowards(launchRecoil,0,dt*4.52f);
            if(was<.132f&&pull>=.132f||was>.79f&&pull<=.79f)Foley(Noise.Sling,.314f);
            if(was<.774f&&pull>=.774f)Foley(Noise.Handle,.32f);
            if(was>.41f&&pull<=.41f)Foley(Noise.Lock,.247f);
            if(pull>.999f&&active)settleSight+=dt;else settleSight=0;
            // At steep elevation stand tall and plant both feet before
            // raising the sight. Keep the same ground and teammate checks.
            float kneel=manpad?.232f*(1-E(.352f,.611f,bore.y)):.232f;
            tuck=MoveTowards(tuck,kneel,dt*1.71f);
            wantShoulder=false;
            return true;
        }
        internal void PresentTube(ref Posture p){
            if(pull<=0)return;
            var local=Q.Inverse(facing)*bore;
            int side=rig.tubeStyle;
            p.launch=new Rider.Move{idx=side,now=p.time,draw=pull,shock=launchRecoil,dismount=true,release=1,
                kneel=tuck,sight=local,vertical=V.up,walk=step,run=0};
            float aim=E(.248f,.894f,pull);
            float el=-Asin(Clamp(local.y,-.42f,.91f))*Rad2Deg;
            // The shoulder has to drop under the rear of a rising tube.
            // Opening the stance as it elevates preserves the eye relief
            // without driving the tube through the deltoid.
            float yaw=Clamp(Atan2(local.x,local.z)*Rad2Deg,-35,35);
            float slope=Clamp(-el,-10,68);
            p.pitch=Lerp(p.pitch,manpad?5-.50f*slope:7-.35f*slope,aim);
            p.twist=Lerp(p.twist,yaw*.84f+(manpad?5.5f-.35f*slope:19),aim);
            p.lean=Lerp(p.lean,manpad?-6-.087f*slope:16-.141f*slope,aim);
            p.line=aim;p.handheld*=1-aim;
            // Lean into the sight during the last part of the lift. Both the
            // shoulder and the eye follow the weapon as the elevation changes.
            p.cheek=(manpad?new V(.008f,-.022f,.011f):new V(-.018f,-.032f,.013f))*E(.491f,.949f,pull);
            p.eyeFrame=Q.LookRotation(local)*Q.Euler(0,0,manpad?-15.4f:-13.2f)*Rider.AtSight;
        }
        Gate LaunchGate(Candidate c,float now){
            if(!TubeView(c,now,true))return Gate.Expired;
            V muzzle=rig.TubeEnd,axis=rig.TubeLook*V.forward;
            if(!rig.SightedTube()||V.Angle(axis,c.Point()-muzzle)>=(manpad?3f:16f))return Gate.Tracking;
            var status=Departure(muzzle,rig.TubeRear,axis);
            return status==Gate.Clear&&manpad&&!AirWatch.SafeLock(rig,body,c.unit)?Gate.Lock:status;
        }
        internal void DischargeTube(float now){
            if(selectedTube==null||pull<.999f||settleSight<(manpad?.20f:.22f)||now<calledAt||now<readyAgain||
                !body||body.disabled||!body.IsServer||!Spawner.i||!rig.HasTube||now-blink<.19f)return;
            var c=selectedTube;Unit u=c.unit;
            V muzzle=rig.TubeEnd,axis=rig.TubeLook*V.forward;
            V path=u?c.Point()-muzzle:V.zero;
            Gate status=LaunchGate(c,now);
            if(status!=Gate.Clear){
                refused=status;
                tubePrevented++;settleSight=0;
                if(blockedSince<0)blockedSince=now;
                if(now-blockedSince>1.05f){
                    var old=tubeContact;StandDown();readyAgain=now+1.47f;
                    if(!directControlled&&status!=Gate.Tracking&&status!=Gate.Expired&&!MoveForTube(old,now,muzzle,axis,rig.TubeRear))TryOtherLane(old,now,false);
                }
                return;
            }
            if(manpad&&!directControlled&&calledAt<0){
                calledAt=Flight.action.CoverCall(this,now);
                if(calledAt>now)return;
            }
            var prefab=manpad?AirWatch.Round():Sentry.AntiTankRound();
            if(!prefab){StandDown();readyAgain=now+5;return;}
            var missile=manpad?AirWatch.Fire(rig,body,u,V.zero):JavelinFlight.Launch(prefab,rig,body,u,path.magnitude);
            StandDown();
            if(!missile){readyAgain=now+1.5f;return;}
            c.inbound=tubeFlight=missile;c.until=now+36;
            launchRecoil=1;holdHigh=now+.53f;
            stores.lastReport=now;remainingTubes--;tubeSent++;
            bool replace=directControlled&&remainingTubes>0;
            readyAgain=now+(replace?TubeCycle(launcher):8f);
            fieldTubeUntil=replace?readyAgain:0;
        }
    }
}
