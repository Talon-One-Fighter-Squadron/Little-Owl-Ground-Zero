using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using P=UnityEngine.Vector2;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal static partial class FieldGunner {
        static readonly Dictionary<Turret,Seat> turrets=new Dictionary<Turret,Seat>(4);
        static readonly Dictionary<Gun,Seat> guns=new Dictionary<Gun,Seat>(4);
        // A partial belt belongs to this physical gun even after handoff.
        // Never keep a gun, seat, aircraft or player alive to remember it.
        static readonly ConditionalWeakTable<Gun,object> served=new ConditionalWeakTable<Gun,object>();
        static readonly object feedMark=new object();
        static readonly RaycastHit[] impacts=new RaycastHit[32];
        static readonly Collider[] breech=new Collider[12];
        static AccessTools.FieldRef<Turret,Weapon> safetyWeapon;
        static AccessTools.FieldRef<Turret,FiringCone[]> firingCones;
        static AccessTools.FieldRef<Turret,bool> manual,disabled,stowed;
        static AccessTools.FieldRef<Turret,float> traverse,elevation,traverseRate,elevationRate;
        static AccessTools.FieldRef<Weapon,Hardpoint> hardpoint;
        static AccessTools.FieldRef<Weapon,WeaponMount> mount;
        static AccessTools.FieldRef<Weapon,float> lastFired;
        static AccessTools.FieldRef<Gun,Transform[]> muzzles;
        static AccessTools.FieldRef<Gun,MissileDefinition> guided;
        static AccessTools.FieldRef<Gun,BulletSim> simulation;
        static AccessTools.FieldRef<BulletSim,List<BulletSim.Bullet>> rounds;
        static AccessTools.FieldRef<Gun,float> fireInterval,queued,reload;
        static AccessTools.FieldRef<Gun,int> ticks,loaded,magazines,capacity;
        static Action<Turret,V> slew;
        static Action<Gun,float> replay;
        static Gun authorized;
        internal static void Install(Harmony patch){
            try{
                safetyWeapon=AccessTools.FieldRefAccess<Turret,Weapon>("aimSafetyWeapon");
                firingCones=AccessTools.FieldRefAccess<Turret,FiringCone[]>("firingCones");
                manual=AccessTools.FieldRefAccess<Turret,bool>("manual");
                disabled=AccessTools.FieldRefAccess<Turret,bool>("disabled");
                stowed=AccessTools.FieldRefAccess<Turret,bool>("stowed");
                traverse=AccessTools.FieldRefAccess<Turret,float>("traverseAngle");
                elevation=AccessTools.FieldRefAccess<Turret,float>("elevationAngle");
                traverseRate=AccessTools.FieldRefAccess<Turret,float>("traverseRate");
                elevationRate=AccessTools.FieldRefAccess<Turret,float>("elevationRate");
                hardpoint=AccessTools.FieldRefAccess<Weapon,Hardpoint>("hardpoint");
                mount=AccessTools.FieldRefAccess<Weapon,WeaponMount>("mount");
                lastFired=AccessTools.FieldRefAccess<Weapon,float>("lastFired");
                muzzles=AccessTools.FieldRefAccess<Gun,Transform[]>("muzzles");
                guided=AccessTools.FieldRefAccess<Gun,MissileDefinition>("guidedProjectile");
                simulation=AccessTools.FieldRefAccess<Gun,BulletSim>("bulletSim");
                effects=AccessTools.FieldRefAccess<BulletSim,ParticleEffectManager.PrefabEffect[]>("impactEffects");
                rounds=AccessTools.FieldRefAccess<BulletSim,List<BulletSim.Bullet>>("bullets");
                fireInterval=AccessTools.FieldRefAccess<Gun,float>("fireInterval");
                queued=AccessTools.FieldRefAccess<Gun,float>("queuedBullets");
                ticks=AccessTools.FieldRefAccess<Gun,int>("ticksSinceTriggerPull");
                loaded=AccessTools.FieldRefAccess<Gun,int>("bulletsLoaded");
                capacity=AccessTools.FieldRefAccess<Gun,int>("magazineCapacity");
                magazines=AccessTools.FieldRefAccess<Gun,int>("magazines");
                reload=AccessTools.FieldRefAccess<Gun,float>("timeUntilReload");
                slew=(Action<Turret,V>)AccessTools.DeclaredMethod(typeof(Turret),"AimTurret",new[]{typeof(V)}).CreateDelegate(typeof(Action<Turret,V>));
                replay=(Action<Gun,float>)AccessTools.DeclaredMethod(typeof(Gun),"SpawnBullet",new[]{typeof(float)}).CreateDelegate(typeof(Action<Gun,float>));
                HarmonyMethod Hook(string name)=>new HarmonyMethod(typeof(FieldGunner),name);
                patch.Patch(AccessTools.DeclaredMethod(typeof(Turret),"FixedUpdate"),prefix:Hook(nameof(AimStation)));
                patch.Patch(AccessTools.DeclaredMethod(typeof(Turret),"SetManual"),prefix:Hook(nameof(PilotSwitch)));
                patch.Patch(AccessTools.DeclaredMethod(typeof(Gun),"Fire"),prefix:Hook(nameof(Trigger)));
                patch.Patch(AccessTools.DeclaredMethod(typeof(Gun),"RemoteSingleFire"),prefix:Hook(nameof(Trigger)));
                patch.Patch(AccessTools.DeclaredMethod(typeof(Gun),"FixedUpdate"),prefix:Hook(nameof(Safety)),postfix:Hook(nameof(RestoreClock)));
                patch.Patch(AccessTools.DeclaredMethod(typeof(Gun),"SpawnBullet"),postfix:Hook(nameof(Discharged)));
                patch.Patch(AccessTools.DeclaredMethod(typeof(Gun),"GetCurrentAmmo"),postfix:Hook(nameof(FeedTotal)));
                patch.Patch(AccessTools.DeclaredMethod(typeof(Gun),"Rearm"),postfix:Hook(nameof(FeedRearmed)));
                patch.Patch(AccessTools.DeclaredMethod(typeof(Gun),"RebuildAmmoState"),prefix:Hook(nameof(FeedBeforeSync)),postfix:Hook(nameof(FeedAfterSync)));
                patch.Patch(AccessTools.DeclaredMethod(typeof(WeaponStation),"Rearm"),postfix:Hook(nameof(FeedStation)));
                installed=true;
            }catch(Exception ex){LittleOwl.Log.LogWarning("Ibis window controls unavailable: "+ex);}
        }
        static void Stop(Gun gun){
            ticks(gun)=2;queued(gun)=0;
        }
        static bool CanReload(Seat s){
            var g=s.gun;
            int n=loaded(g);
            return n>0&&n<capacity(g)&&n<g.ammo&&reload(g)<=0;
        }
        static void BeginReload(Seat s){
            if(!s.Valid||!CanReload(s))return;
            var g=s.gun;
            // Let the native empty-belt path own the timer, sound and reload
            // flag. Keep the partially spent belt in the total round count.
            Stop(g);s.trigger=false;
            loaded(g)=0;
            magazines(g)=GunnerRules.Belts(g.ammo,0,capacity(g),false);
            g.enabled=true;s.gate=Gate.Reload;
        }
        static void Bind(Seat s){
            if(s.linked)return;
            var g=s.gun;var t=s.turret;
            if(s.friendly&&!served.TryGetValue(g,out _)){
                served.Add(g,feedMark);
                CountReserve(g);
            }
            s.previousAuthority=g.ForceServerAuthority;s.restoreManual=manual(t);
            t.SetManual(true);
            s.yawRate=traverseRate(t);s.pitchRate=elevationRate(t);
            s.previous=s.Angles;s.velocity=s.stepIn=s.stepOut=default;
            // Do not flip authority for rounds already in flight. BulletSim
            // snapshots it on creation and self-retires when its rounds finish.
            if(!g.ForceServerAuthority){simulation(g)=null;g.ForceServerAuthority=true;}
            g.Safety=true;Stop(g);
            guns.Add(g,s);turrets.Add(t,s);s.linked=true;
        }
        static void Unbind(Seat s){
            if(!s.linked)return;
            var g=s.gun;var t=s.turret;
            guns.Remove(g);turrets.Remove(t);s.linked=false;
            s.stock?.Release();s.stock=null;
            if(g){
                Stop(g);
                g.Safety=true;
                // Never rebuild the clip from the total or cancel a timer.
                // The pilot inherits the same feed and native reload clock.
                if(!s.previousAuthority){simulation(g)=null;g.ForceServerAuthority=false;}
            }
            // Return the turret to whichever mode the pilot most recently
            // selected. A detached or damaged turret must never be revived.
            if(t&&s.Valid)t.SetManual(s.restoreManual);
            if(s.figure!=null&&s.figure.Exists){
                var obj=s.figure.Root.gameObject;
                obj.SetActive(false);UnityEngine.Object.Destroy(obj);
            }
            s.figure=null;
        }
        static bool PilotSwitch(Turret __instance,bool __0){
            if(turrets.Count==0||!turrets.TryGetValue(__instance,out var s))return true;
            s.restoreManual=__0;return false;
        }
        static bool Trigger(Gun __instance)=>guns.Count==0||ReferenceEquals(authorized,__instance)||!guns.ContainsKey(__instance);
        static V Direction(Seat s,P aim)=>s.pivot.rotation*Q.Euler(aim.y,aim.x,0)*V.forward;
        static void Steer(Seat s){
            var p=s.previous=s.Angles;
            float dt=Time.fixedDeltaTime;
            float response=1-Exp(-dt*(s.fit==Fit.Grenade?34:43));
            if(s.yawRate<=0||s.pitchRate<=0){s.velocity=s.stepIn=s.stepOut=default;return;}
            s.stepIn=s.stepOut;
            float gain=GunnerRules.Gain((s.aim.x-p.x)/s.yawRate,(s.aim.y-p.y)/s.pitchRate);
            float yaw=GunnerRules.Drive(p.x,s.aim.x,gain,dt,response,ref s.velocity.x);
            float pitch=GunnerRules.Drive(p.y,s.aim.y,gain,dt,response,ref s.velocity.y);
            var next=new P(GunnerRules.Traverse(yaw,pitch,s.side),pitch);
            var forward=Direction(s,next);
            slew(s.turret,forward);
            var actual=s.Angles;
            // SignedAngle loses sub-degree precision near zero. Reconcile
            // only round-off within the native cone and per-axis speed caps.
            if(actual!=next&&(next-actual).sqrMagnitude<.0016f&&
               Abs(next.x-p.x)<=s.yawRate*dt+.00001f&&Abs(next.y-p.y)<=s.pitchRate*dt+.00001f&&
               FiringConeChecker.VectorWithinFiringCones(s.cones,forward,out _)){
                traverse(s.turret)=next.x;elevation(s.turret)=next.y;
                s.turret.transform.localRotation=Q.Euler(0,next.x,0);
                s.barrel.localRotation=Q.Euler(next.y,0,0);
                actual=next;
            }
            var travel=actual-p;
            s.stepOut=dt*s.velocity;
            if(travel.x*s.stepOut.x<=0)s.stepOut.x=0;
            if(travel.y*s.stepOut.y<=0)s.stepOut.y=0;
        }
        static bool AimStation(Turret __instance){
            if(turrets.Count==0||!turrets.TryGetValue(__instance,out var s))return true;
            if(!s.Valid)return false;
            if(!AirNetwork.Authority){
                // Visual followers interpolate actual joints. The local player
                // can predict the native slew, never a shot or an ammo debit.
                if(s==mine)Steer(s);
                else {
                    var angles=P.MoveTowards(s.Angles,s.reported,Time.fixedDeltaTime*72);
                    traverse(__instance)=angles.x;elevation(__instance)=angles.y;
                    __instance.transform.localRotation=Q.Euler(0,angles.x,0);
                    s.barrel.localRotation=Q.Euler(angles.y,0,0);
                }
                return false;
            }
            Steer(s);
            var gun=s.gun;
            var state=Check(s);
            if(!s.trigger||state!=Gate.Ready||s.gate!=Gate.Structure)s.gate=state;
            if(state!=Gate.Ready||!s.trigger||!s.hasAim)return false;
            // Never call WeaponStation.Fire: a twin station fans that request
            // out to *both* windows and broadcasts an aircraft-wide fire bit.
            // AimTurret interlocks AI fire until its requested vector settles.
            // For this occupied window only, fire along the checked physical bore.
            bool oldSafety=gun.Safety;
            if(!__instance.IsOnTarget())gun.Safety=false;
            authorized=gun;
            try{gun.Fire(s.air,null,s.air.rb.linearVelocity,s.station,default);}
            finally{authorized=null;gun.Safety=oldSafety;}
            return false;
        }
        static Gate Check(Seat s){
            if(!s.hasAim||s.station.SafetyIsOn(s.air))return Gate.Safe;
            if(s.gun.ammo<=0)return Gate.Empty;
            if(s.gun.GetAmmoLoaded()<=0||reload(s.gun)>0)return Gate.Reload;
            if(s.gun.Safety&&s.turret.IsOnTarget())return Gate.Safe;
            if(!FiringConeChecker.VectorWithinFiringCones(
                s.cones,s.muzzle.forward,out _))return Gate.Traverse;
            return Gate.Ready;
        }
        internal static bool WindowRound(Unit owner,WeaponInfo info,BulletSim.Bullet round){
            if(guns.Count==0||!(owner is Aircraft))return false;
            foreach(var entry in guns){
                var s=entry.Value;
                if(!ReferenceEquals(s.air,owner)||s.fit!=Fit.Heavy||!ReferenceEquals(s.gun.info,info))continue;
                var sim=simulation(s.gun);
                if(sim&&rounds(sim).Contains(round))return true;
            }
            return false;
        }
        static bool OwnCollider(Aircraft a,Collider collider){
            if(!collider)return false;
            return collider.attachedRigidbody==a.rb||collider.transform.IsChildOf(a.transform)||
                collider.TryGetComponent<IDamageable>(out var hit)&&hit.GetUnit()==a;
        }
        static bool ClearBore(Seat s){
            var a=s.air;
            var dir=s.muzzle.forward;
            // Project back from the actual muzzle. It is 46 mm above the
            // barrel pivot on both fits. Use the same line as BulletSim.
            var origin=s.muzzle.position-dir*(V.Dot(s.muzzle.position-s.barrel.position,dir)-.04f);
            V relative=a.transform.InverseTransformDirection(dir);
            if(!GunnerRules.OwnWindow(a.transform.InverseTransformPoint(s.muzzle.position).x*s.side,
                relative.x*s.side,relative.y))return false;
            // A cast starting inside a collider cannot see that collider. Test
            // the origin too, including pylons added after the original fit.
            int mask=~(int)PhysicsLayers.ExclusionZonesMask;
            int n=Physics.OverlapSphereNonAlloc(origin,.042f,breech,mask,QueryTriggerInteraction.Ignore);
            bool blocked=n==breech.Length;
            for(int i=0;i<n;i++){
                if(OwnCollider(a,breech[i]))blocked=true;
                breech[i]=null;
            }
            if(blocked)return false;
            n=Physics.SphereCastNonAlloc(origin,.055f,dir,impacts,15f,mask,QueryTriggerInteraction.Ignore);
            if(n==impacts.Length)return false;
            // Require actual clearance from the muzzle to very near objects.
            // Reuse the existing cast, allowing extra room for grenade blast.
            float near=V.Dot(s.muzzle.position-origin,dir)+(s.fit==Fit.Grenade?12f:5f);
            for(int i=0;i<n;i++)
                if(impacts[i].distance<near||OwnCollider(a,impacts[i].collider))return false;
            return true;
        }
        static void Safety(Gun __instance,out float __state){
            __state=float.NaN;
            if(guns.Count==0||!guns.TryGetValue(__instance,out var s))return;
            var g=__instance;
            float now=Time.unscaledTime;
            // FixedUpdate order differs between host and remote aircraft. Gate
            // the actual discharge step too, including queued or stale inputs.
            if(!AirNetwork.Authority||!s.hasAim||!s.trigger||!s.Valid||
               !GunnerRules.CanFire(now-s.lastInput,s.trigger,true,!g.Safety||!s.turret.IsOnTarget(),Check(s)==Gate.Ready)){
                Stop(g);return;
            }
            // Skip the expensive ownership and geometry queries between
            // discharges. Native FixedUpdate either primes a cold gun or adds
            // dt * rpm * .01667. Use a conservative bound for that increment.
            float interval=fireInterval(g);
            ticks(g)=0;
            if(Time.timeSinceLevelLoad-lastFired(g)<=interval&&
               queued(g)+Time.fixedDeltaTime*1.01f/interval<1)return;
            if(!Live(s)||!Present(s,now)){Stop(g);return;}
            if(!ClearBore(s)){s.gate=Gate.Structure;Stop(g);return;}
            // TrackFiringState uses the shared station's clock to stop the
            // pilot's independent bursts. Keep crew cadence on the gun itself.
            __state=s.station.LastFiredTime;
            s.gate=Gate.Firing;
        }
        static void RestoreClock(Gun __instance,float __state){
            if(!float.IsNaN(__state)&&guns.TryGetValue(__instance,out var s))s.station.LastFiredTime=__state;
            // The stock loader always inserts a full belt. The last belt
            // after a tactical reload may have fewer rounds than capacity.
            if(loaded(__instance)>__instance.ammo&&served.TryGetValue(__instance,out _))
                loaded(__instance)=Max(0,__instance.ammo);
        }
        static void CountReserve(Gun g){
            int clip=Clamp(loaded(g),0,Max(0,g.ammo));
            loaded(g)=clip;
            magazines(g)=GunnerRules.Belts(g.ammo,clip,capacity(g),reload(g)>0);
            if(clip==0&&g.ammo>0)g.enabled=true;
        }
        static void FeedTotal(Gun __instance,ref int __result){
            if(__result!=__instance.ammo&&served.TryGetValue(__instance,out _))__result=__instance.ammo;
        }
        static void FeedRearmed(Gun __instance){
            if(served.TryGetValue(__instance,out _))CountReserve(__instance);
        }
        static void FeedStation(WeaponStation __instance){
            // Native station rearm clears the indicator for both windows.
            foreach(var w in __instance.Weapons)
                if(w is Gun g&&g&&reload(g)>0&&served.TryGetValue(g,out _)){
                    __instance.Reloading=true;
                    __instance.Updated();
                    return;
                }
        }
        static void FeedBeforeSync(Gun __instance,int __0,out int __state){
            __state=served.TryGetValue(__instance,out _)?
                GunnerRules.SyncedClip(__instance.ammo,loaded(__instance),__0,capacity(__instance),reload(__instance)>0):-1;
        }
        static void FeedAfterSync(Gun __instance,int __state){
            if(__state<0)return;
            // The native method already applied the full hardpoint mass delta.
            loaded(__instance)=__state;
            CountReserve(__instance);
        }
        static void Discharged(Gun __instance){
            if(!AirNetwork.Authority||guns.Count==0||!guns.TryGetValue(__instance,out var s))return;
            s.shots++;s.lastShot=Time.unscaledTime;
            if(__instance.Rearmable&&__instance.ammo-1==FloorToInt(__instance.GetFullAmmo()*__instance.RequestRearmLevel))
                s.air.RequestRearm();
        }
        // Run the native recoil, case ejection, sound and visual-only tracer
        // exactly for reported discharges. No client queues a live shot.
        static void Play(Seat s,int shots){
            var g=s.gun;
            if(shots<=0||!g||!g.ForceServerAuthority||AirNetwork.Authority)return;
            s.lastShot=Time.unscaledTime;
            Stop(g);g.enabled=true;
            for(int i=0;i<shots;i++){
                replay(g,0);
                // SpawnBullet already adjusted the corresponding pylon mass.
                // Account for it before reconciling the authoritative total.
                if(s.friendly&&g.ammo>0)g.ammo--;
                else s.point.ModifyMass(g.info.massPerRound); // No hostile ammunition data.
            }
            lastFired(g)=Time.timeSinceLevelLoad;
        }
        static void AlignAmmo(Seat s,int ammo,int clip,float remaining){
            var g=s.gun;
            if(!s.linked||!g||AirNetwork.Authority||ammo>g.GetFullAmmo()||clip>capacity(g)||clip>ammo)return;
            if(g.ammo==ammo&&loaded(g)==clip&&(reload(g)>0)==(remaining>0)&&Abs(reload(g)-remaining)<.12f&&
               magazines(g)==GunnerRules.Belts(ammo,clip,capacity(g),remaining>0))return;
            if(g.ammo!=ammo)g.RebuildAmmoState(ammo);
            loaded(g)=clip;
            reload(g)=remaining;
            CountReserve(g);
            if(remaining>0){Stop(g);g.enabled=true;}
            RefreshStation(s);
        }
        static void RefreshStation(Seat s){
            s.station.Reloading=false;
            foreach(var weapon in s.station.Weapons)if(weapon&&weapon.GetReloadProgress()>0)s.station.Reloading=true;
            s.station.AccountAmmo();s.station.Updated();
        }
    }
}
