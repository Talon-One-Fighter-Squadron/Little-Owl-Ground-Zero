using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal sealed partial class Flight {
        internal Arsenal arsenal;
        void Arm(){
            if(arsenal!=null)return;
            arsenal=new Arsenal(transform);
        }
    }
    internal sealed partial class Person {
        internal BulletSim simulation;
        internal int ceaseMuzzle,ceaseBody,ceaseFriendly,ceasePath;
        internal float reportAt=-1,caseAt=-1,lastCue,gripFire;
        internal V lastBurst;
        internal bool Deployed=>crew!=null&&crew.CanFire&&crew.gun==this;
        internal Arm Armament=>Flight.action.arsenal.Get(role);
        internal V Eye{
            get{
                // Looking through the optic, test what this eye can see. A lower
                // neck probe can falsely hide the target before SafeLine runs.
                if(ready>=.999f&&pull<=.001f&&wantShoulder&&!stores.changing)
                    return rig.SightRoot.TransformPoint(rig.AimEye);
                return rig.SightRoot.TransformPoint(rig.AirBone(2))+direction*.127f+V.up*.037f;
            }
        }
        internal const int ray=(1<<0)|(1<<6)|(1<<11)|(1<<4)|(1<<14);
        internal static bool Hits(RaycastHit hit,Unit allowed){
            if(!allowed||!hit.collider)return false;
            if(hit.rigidbody&&hit.rigidbody==allowed.rb)return true;
            if(hit.collider.TryGetComponent<IDamageable>(out var part)){
                var owner=part.GetUnit();
                if(owner)return owner==allowed;
            }
            if(hit.rigidbody&&hit.rigidbody.TryGetComponent<UnitPart>(out var mount))
                return !mount.IsDetached()&&mount.parentUnit==allowed;
            // An attached store can have an independent rigidbody without a
            // damage component on its collider. Resolve only its own aircraft.
            var t=hit.collider.transform;
            return t.IsChildOf(allowed.transform)&&t.GetComponentInParent<Unit>()==allowed;
        }
        internal bool Protected(V start,V axis,float reach){
            var near=Flight.action.space.Near(boots,5.4f);
            while(near.Take(out var p)){
                if(p==this||p.team.faction!=team.faction)continue;
                V at=p.point-start;float t=V.Dot(axis,at+V.up*.749f);
                if(t<-.18f||t>reach+.6f)continue;
                V delta=at-axis*Max(t,0);
                if(delta.y<.163f&&delta.y>-(1.558f-p.knee*.41f)&&delta.x*delta.x+delta.z*delta.z<.183f)return true;
            }
            return false;
        }
        // Check the intended sightline and the actual shot. A stray round
        // may land short of an unobstructed target. Never use a line test
        // as a hit predictor to reject misses.
        // The eye ray alone is insufficient next to a window or a wing.
        internal bool SafeLine(V muzzle,V axis,Unit target,float distance,Arm gun){
            var grip=rig.kit.weapon;
            var breech=grip.TransformPoint(new V(0,.107f,.067f));
            if(Physics.Linecast(breech,muzzle,out var own,ray,QueryTriggerInteraction.Ignore)&&!Hits(own,body)){
                ceaseBody++;return false;
            }
            if(Protected(breech,axis,5.6f)){
                ceaseFriendly++;return false;
            }
            if(Physics.SphereCast(muzzle,.039f,axis,out var hit,Min(distance,5.6f),ray,QueryTriggerInteraction.Ignore)&&!Hits(hit,target)){
                ceaseMuzzle++;return false;
            }
            return FlightPath(muzzle,Vector,target,distance,gun,false)&&FlightPath(muzzle,axis,target,distance,gun,true);
        }
        bool FlightPath(V muzzle,V axis,Unit target,float distance,Arm gun,bool stray){
            float time=gun.TimeTo(distance);
            int slices=gun.lob?Clamp(CeilToInt(time*4.4f),3,15):time>.56f?3:time>.235f?2:1;
            V p=muzzle;
            for(int i=1;i<=slices;i++){
                float s=(float)i/slices;
                float t=gun.TimeTo(distance*s);
                V next=muzzle+axis*(distance*s)-V.up*(gun.gravity*t*(t+Time.fixedDeltaTime)*(.5f-gun.drag*t*.16f));
                if(Physics.Linecast(p,next,out var hit,ray,QueryTriggerInteraction.Ignore)){
                    if(Hits(hit,target))return true;
                    if(stray&&hit.collider.gameObject.layer==PhysicsLayers.Statics&&hit.normal.y>.6f&&
                        (hit.point-muzzle).sqrMagnitude>Max(81,distance*distance*.145f))return true;
                    ceasePath++;return false;
                }
                p=next;
            }
            return true;
        }
        internal void Eject(float now){
            if(caseAt>=0&&now>=caseAt){
                caseAt=-1;
                Foley(role==Job.Cannon?Noise.Shell:Noise.Brass,.118f,13,true);
            }
        }
        internal void Report(Arm a,float now,V position){
            int n=stores.shots+id*13;
            // Odd shots come from the left bore. The wire preserves parity
            // even when the sequence wraps. Keep pitch variation per soldier.
            int side=(stores.shots+1)&1;
            Noise shot=role==Job.Marksman?Noise.Heron:role==Job.Grenadier?Noise.Clove:
                role==Job.Cannon?(side==0?Noise.Condor:Noise.Condor2):
                role==Job.Gunner?(Noise)((int)Noise.Burst0+n%4):(Noise)((int)Noise.Small0+n%4);
            var sound=Flight.action.sound;
            bool strong=a.belt||role==Job.Marksman;
            int variation=n*47;
            // A close perspective replaces its world report. The short action
            // and feed are in that same clip, even on the replicated shot path.
            bool section=a.belt||a.lob;
            bool personal=ReferenceEquals(this,FieldControl.local)&&FieldView.Active;
            if(personal){
                if(role==Job.Automatic)shot=(Noise)((int)Noise.Kestrel0+n%4);
                else if(role==Job.Marksman)shot=(Noise)((int)Noise.HeronNear0+(n&1));
                else if(section)shot=(Noise)(role==Job.Gunner?(int)Noise.Peregrine0+n%4:
                    role==Job.Cannon?(int)Noise.CondorNear0+side:(int)Noise.CloveNear0+(n&1));
                float level=role==Job.Automatic?.66f:role==Job.Marksman?.76f:role==Job.Cannon?.78f:
                    role==Job.Gunner?.72f:role==Job.Grenadier?.70f:.69f;
                sound.Cue(shot,null,position,level,420,variation,true,true);
            }
            else sound.Cue(shot,null,position,strong?.78f:a.lob?.69f:.544f,strong?705:a.lob?360:420,variation,true);
            if(!personal&&!section&&now>lastCue){
                lastCue=now+.41f;
                sound.Cue(a.light?Noise.KiteBolt:Noise.KestrelBolt,rig.SightRoot,position,.147f,18,variation);
            }
            // The revolver keeps the spent shell in the cylinder until the reload.
            if(!a.lob&&caseAt<0)caseAt=now+(role==Job.Marksman?.66f:.273f)+Abs(Sin(n))*.145f;
        }
        internal bool Discharge(Unit target,float now,float scatter){
            if(!body||!body.IsServer||body.disabled||!target||target.disabled||
                !target.NetworkHQ||target.NetworkHQ==team.faction||state!=State.Field||
                !Flight.action||stores.held||stores.changing||stores.Filled==0||
                now<gripFire||ready<.982f||crew!=null&&stationKeeping&&!Deployed)return false;
            var bank=Flight.action.arsenal;
            Arm a=bank.Get(role);
            if(a.fuse&&!Deployed)return false;
            V at=Nose,dir=Vector;
            float dist=V.Distance(at,target.transform.position);
            if(dist<a.min||dist>a.max)return false;
            // Sample once and check the path of the very shot we will add.
            // Only the game sim controls motion, fusing, damage and impacts.
            V dispersion=new V(Sin(4.73f*stores.shots+seed),Cos(2.11f*stores.shots+seed),0);
            float drift=.271f+.729f*Abs(Sin(8.9371f*stores.shots-seed*4.271f));
            V travel=dir*a.velocity+rig.kit.weapon.rotation*dispersion*(a.spread*scatter*drift*team.spreadFactor);
            if(!SafeLine(at,travel.normalized,target,dist,a))return false;
            return EmitRound(a,bank,target,now,at,travel);
        }
        bool EmitRound(Arm a,Arsenal bank,Unit target,float now,V at,V travel){
            if(!simulation)simulation=BulletSim.Create(body,a.template,null);
            if(!simulation||!stores.Use(now))return false;
            bool trace=stores.shots%a.every==1%a.every;
            Unit near=a.fuse&&target&&AirWatch.Airborne(target)?target:null;
            bank.emitter.SetPositionAndRotation(at,Q.LookRotation(travel));
            simulation.AddBullet(bank.emitter,travel,0,a.timeOut,trace,a.light?.055f:a.lob?.098f:a.fuse?.127f:.082f,a.color,0,near);
            if(ReferenceEquals(this,FieldControl.local))FieldControl.SeeRound(simulation,at);
            bank.fired++;bank.light.Start(this,a);
            if(AirNetwork.Host)AirNetwork.Gunshot(this,at,travel,trace);
            lastBurst=at;reportAt=now;
            // Offset the two cycles. Both triggers still go through the same
            // line, ammo and heat checks, including when released mid-pair.
            float stagger=role==Job.Cannon?((stores.shots&1)==1?-.030f:.030f):0;
            gripFire=now+a.gap+stagger-.0011f;
            punch=Deployed?(role==Job.Cannon?1.09f:.519f):role==Job.Marksman?1:a.light?.37f:.826f;
            settle=Sin(stores.shots*4.12f+seed)*punch;
            Report(a,now,at);
            return true;
        }
    }
}
