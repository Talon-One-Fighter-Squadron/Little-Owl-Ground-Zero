using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
using Note=AH16N.Airborne.FieldControl.Msg;

namespace AH16N.Airborne {
    internal sealed partial class Person {
        bool clearToFire;
        internal bool DirectLock=>selectedTube!=null&&clearToFire&&pull>=.999f&&settleSight>=(manpad?.20f:.22f);
        Note GateHint(Gate g)=>g==Gate.Blast||g==Gate.Behind?Note.Back:
            g==Gate.Friend||g==Gate.Wall?Note.Front:g==Gate.Expired?Note.Obscured:Note.Locks;

        // Keep one private optical observation on the controlling motor.
        // It never contributes contacts to the squad or reveals hidden units.
        void DirectTube(FieldMotor m,float now,float dt,V look,bool aim){
            bool allowed=aim&&remainingTubes>0&&rig.HasTube&&now>=readyAgain&&knee<.26f&&TubeSteady;
            if(selectedTube!=null&&(!allowed||!selectedTube.Valid(team.faction)||
               V.Dot((selectedTube.Point()-DirectEye).normalized,look)<.9816f))StandDown();
            if(selectedTube==null)m.tubeFire=0;
            bool inspect=allowed&&now>=m.sightNext;
            if(!aim)m.sightNext=0;
            if(inspect){
                m.sightNext=now+.105f;
                if(selectedTube!=null){
                    if(!TubeView(selectedTube,now,true))StandDown();
                    else {selectedTube.until=now+.85f;tubeContact.updated=now;}
                }
                if(selectedTube==null){
                    var eye=DirectEye;
                    Candidate best=null;float score=.9945f;
                    // A visible vehicle under the reticle wins even when the
                    // rotating squad scan is busy looking in another direction.
                    float max=manpad?AirArc.PlayerRadius:Sentry.Radius;
                    if(Physics.Raycast(eye,look,out var h,max+100,ray,QueryTriggerInteraction.Ignore)&&
                       h.collider.TryGetComponent<IDamageable>(out var part)){
                        var c=Flight.action.world.For(part.GetUnit());
                        if(c!=null&&c.flying==manpad&&c.Valid(team.faction)){
                            if(!manpad&&h.distance<Sentry.Minimum-4)m.Tell(Note.TooClose,.16f);
                            else if(h.distance>max)m.Tell(Note.TooFar,.16f);
                            else if(V.Dot(look,(c.Point()-eye).normalized)>.9816f&&TubeView(c,now,true))best=c;
                        }
                    }
                    bool directHit=best!=null;
                    if(!directHit)foreach(var contact in team.memory){
                        var c=contact.source;
                        if(c==null||c.flying!=manpad||now-contact.updated>.48f||contact.confidence<.32f||!c.Valid(team.faction))continue;
                        float dot=V.Dot(look,(c.Point()-eye).normalized);
                        if(dot<=score||!TubeView(c,now,true))continue;
                        score=dot;best=c;
                    }
                    // Outside AI search range the squad has no contact to offer.
                    // Use the existing airborne index privately and require the
                    // same sight cone, identification and unobstructed view.
                    if(!directHit&&manpad){
                        var sky=Flight.action.world.AirborneUnits;
                        for(int i=0;i<sky.Count;i++){
                            var c=sky[i];
                            if(!c.Valid(team.faction))continue;
                            V delta=c.Point()-eye;
                            float sq=delta.sqrMagnitude;
                            if(sq<=AirArc.Radius*AirArc.Radius||sq>max*max)continue;
                            float dot=V.Dot(look,delta.normalized);
                            if(dot<=score||!TubeView(c,now,true))continue;
                            score=dot;best=c;
                        }
                    }
                    if(best!=null){
                        m.tubeFire=0;
                        selectedTube=best;best.reserved=this;best.until=now+.85f;
                        tubeContact=m.tracked??(m.tracked=new Contact());
                        tubeContact.source=best;tubeContact.updated=postureAt=now;
                        settleSight=0;calledAt=blockedSince=-1;clearToFire=false;tubeReaches++;
                    }
                }
            }
            if(aim&&!allowed&&TubeUntil<=0&&remainingTubes>0)m.Tell(knee>=.26f?Note.Raise:
                now<readyAgain?Note.Cooling:Note.Still,.14f);
            if(Raising)TubeStep(now,dt);
            if(selectedTube==null||pull<.999f||settleSight<(manpad?.20f:.22f)){
                clearToFire=false;return;
            }
            // Check again at launch. This preview only runs while settled.
            if(inspect||!clearToFire&&refused==Gate.Clear){
                refused=LaunchGate(selectedTube,now);
                clearToFire=refused==Gate.Clear;
                if(!clearToFire){m.Tell(GateHint(refused),.15f);m.tubeFire=0;}
            }
        }
        void DirectShot(FieldMotor m,FootIntent c,float now,V line){
            if(!body||!body.IsServer||body.disabled||stores.held||stores.changing||now<gripFire)return;
            if(stores.Filled==0){m.Tell(Note.Empty);return;}
            if(stores.hot){m.Tell(Note.Cooling);return;}
            bool crewGun=role==Job.Cannon||role==Job.Gunner;
            if(crewGun&&(!Deployed||!crew.Live)){
                m.Tell(crew!=null&&crew.Live?Note.Carry:Note.Partner);return;
            }
            if(m.close)return;
            var a=Armament;
            V origin=DirectEye,at=Nose;
            float range=FieldMotor.Ray(this,origin,line,a.max,out var hit);
            if(range<Max(.75f,a.lob||a.fuse?a.min:0)){m.Tell(Note.Cover,.21f);return;}
            var axis=(origin+line*range-at).normalized;
            // A sightline above a parapet is not enough. Verify the real bore
            // and the short segment between it and the eye before spending a round.
            V gap=at-origin;
            if(V.Dot(axis,line)<.84f||crewGun&&V.Dot(Vector,line)<.974f||
               FieldMotor.Ray(this,origin,gap.normalized,gap.magnitude,out _)<gap.magnitude-.008f||
               (a.lob||a.fuse)&&Protected(at,axis,4.8f)){
                m.Tell(Note.Cover,.19f);return;
            }
            Unit near=null;
            if(hit.collider&&hit.collider.TryGetComponent<IDamageable>(out var part)){
                var u=part.GetUnit();
                // Direct small arms can fire across a friendly sightline.
                // Retain native hits, wall clearance and explosive safeguards.
                if((a.lob||a.fuse)&&u&&u.NetworkHQ==team.faction){
                    string key=u is Aircraft&&u.definition?u.definition.jsonKey:null;
                    if(key!="UtilityHelo1"&&key!="AttackHelo1"&&key!=LittleOwl.Key&&key!="QuadVTOL1"){
                        m.Tell(Note.Cover,.22f);return;
                    }
                }
                if(a.fuse&&u&&AirWatch.Airborne(u))near=u;
            }
            float factor=(c.Has(FieldBits.Aim)?.4f:1.12f)*(1+.5f*pace+stores.heat*.7f)*(1-.45f*knee);
            V dispersion=new V(Sin(4.73f*stores.shots+seed),Cos(2.11f*stores.shots+seed),0);
            EmitRound(a,Flight.action.arsenal,near,now,at,axis*a.velocity+c.Turn*dispersion*(a.spread*factor));
        }
    }
}
