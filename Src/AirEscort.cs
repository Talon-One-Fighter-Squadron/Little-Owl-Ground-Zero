using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal static partial class AirCargo {
        // No component searches or new work queues on normal combat pilots.
        static bool GuardPriority(AIHeloCombatState __instance)=>!AirEscort.Assigned(__instance);
        static bool GuardStation(AIHeloCombatState __instance)=>!AirEscort.Patrol(__instance);
    }
    internal sealed class AirEscort:MonoBehaviour {
        static readonly Dictionary<AIHeloCombatState,AirEscort> active=new Dictionary<AIHeloCombatState,AirEscort>(4);
        static readonly AccessTools.FieldRef<AIHeloCombatState,Unit> current=
            AccessTools.FieldRefAccess<AIHeloCombatState,Unit>("currentTarget");
        static readonly AccessTools.FieldRef<AIHeloCombatState,float> clearance=
            AccessTools.FieldRefAccess<AIHeloCombatState,float>("desiredHeight");
        static readonly AccessTools.FieldRef<AIHeloCombatState,float> noContact=
            AccessTools.FieldRefAccess<AIHeloCombatState,float>("timeWithoutTarget");
        static readonly System.Action<AIHeloCombatState> sight=AccessTools.MethodDelegate<System.Action<AIHeloCombatState>>(
            AccessTools.Method(typeof(AIHeloCombatState),"CheckLoS"));
        static readonly System.Action<AIHeloCombatState> choose=AccessTools.MethodDelegate<System.Action<AIHeloCombatState>>(
            AccessTools.Method(typeof(AIHeloCombatState),"ChooseCombatMode"));
        internal static bool Assigned(AIHeloCombatState pilot)=>active.Count!=0&&active.ContainsKey(pilot);
        internal static bool Patrol(AIHeloCombatState state){
            if(active.Count==0||!active.TryGetValue(state,out var e)||!e||!e.air||e.air.Player!=null)return false;
            SortiePilot.aim(state)=e.waypoint;
            return true;
        }
        Aircraft air;
        Pilot pilot;
        AIHeloCombatState combat;
        FactionHQ side;
        Team team;
        GroundVehicle vehicle;
        Unit locked;
        internal GlobalPosition anchor;
        GlobalPosition waypoint;
        internal string label;
        float turn,lookAt,climbUntil;
        V divertSide;
        bool returning;
        internal int probes,diverts,searches;
        internal static bool Pin(Aircraft a,FactionHQ hq,Team detail,GroundVehicle car,out string note){
            note="Select a friendly AI helicopter";
            if(!AirCargo.FriendlyPilot(a,hq))return false;
            if(a.GetComponent<SortiePilot>()){note="Release active flight first";return false;}
            note="Select one friendly ground unit";
            if((detail==null)==(!car)||detail!=null&&(detail.faction!=hq||!detail.Released)||
               car&&(car.NetworkHQ!=hq||car.disabled||car.IsSlung()))return false;
            var d=AirCargo.LiftDeck(a);
            if(d&&(d.Receiving||d.queued>0||d.inTransit>0||d.returning||d.owl&&d.owl.active)){
                note="Wait for boarding to finish";return false;
            }
            bool armed=false;
            foreach(var s in a.weaponStations){
                if(Weapon(s)){armed=true;break;}
            }
            if(!armed){note="No suitable weapons";return false;}
            bool found=a.TryGetComponent<AirEscort>(out var e);
            if(!found){
                e=a.gameObject.AddComponent<AirEscort>();
                e.air=a;e.side=hq;e.pilot=a.pilots[0];e.combat=e.pilot.AIHeloCombatState;
                e.turn=(a.GetInstanceID()&1)==0?1:-1;
            }
            e.team=detail;e.vehicle=car;e.lookAt=0;
            e.label="Cover · "+(car?car.definition.code:"Team "+detail.Callsign);
            if(!e.Locate()){e.Release();return false;}
            if(!found)e.StartCoroutine(e.Follow());
            note=e.label;return true;
        }
        static bool Weapon(WeaponStation s){
            if(s==null||s.Ammo<=0||s.Cargo)return false;
            var w=s.WeaponInfo;
            return w!=null&&(w.gun||w.missile)&&!w.nuclear&&!w.jammer&&!w.troops&&!w.bomb&&w.targetRequirements.maxRange>0;
        }
        bool Locate(){
            var v=vehicle;
            if(team!=null){
                if(team.faction!=side||team.LiveSeats()==0)return false;
                v=team.truck?.mount;
                if(!v){
                    V sum=V.zero;int n=0;
                    foreach(var p in team.members){
                        if(p==null||p.on||p.state!=State.Field||!p.body||p.body.disabled)continue;
                        sum+=p.point;n++;
                    }
                    if(n==0)return false;
                    anchor=(sum/n).ToGlobalPosition();return true;
                }
            }
            if(!v||v.disabled||v.NetworkHQ!=side||v.IsSlung())return false;
            anchor=v.GlobalPosition();return true;
        }
        // Track the supported unit, not a permanently fixed map location.
        // Supply waypoints only in the pilot's idle mode. The game's attack,
        // break-off, missile evasion, fuel and flight controls stay active.
        void Station(float now){
            var at=air.GlobalPosition();
            var offset=Person.Flat(at-anchor);
            float distance=offset.magnitude;
            var away=distance>1?offset/distance:Person.Flat(air.transform.forward).normalized;
            var sideways=new V(-away.z,0,away.x)*turn;
            float radius=Cabin.Find(air)==Cabin.Tarantula?315:215;
            V travel=(sideways+away*Clamp((radius-distance)/97,-4,1.6f)).normalized;
            if(distance>radius+400)travel=-away;
            if(distance>975)returning=true;
            else if(distance<570)returning=false;
            var velocity=Person.Flat(air.rb.linearVelocity);
            var ahead=velocity.sqrMagnitude>144?velocity.normalized:travel;
            float reach=Clamp(velocity.magnitude*4.2f,115,390);
            probes++;
            if(Physics.SphereCast(air.transform.position,Max(7,air.maxRadius*.72f),ahead,
               out var hit,reach,PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore)){
                // Keep a consistent side until the rotor disk is clear.
                V slide=V.Cross(V.up,hit.normal);
                bool fresh=now>=climbUntil;
                if(V.Dot(slide,fresh?travel:divertSide)<0)slide=-slide;
                if(fresh&&current(combat))lookAt=now;
                divertSide=slide+Person.Flat(hit.normal)*.54f;
                climbUntil=now+2.4f;diverts++;
            }
            if(now<climbUntil)
                travel=(travel*.36f+divertSide*Clamp01((climbUntil-now)*1.2f)).normalized;
            // Native helicopter terrain warnings require a steering destination
            // over 500 m away. The orbit radius is independent of that distance.
            waypoint=at+travel*Clamp(distance,540,2600);
            float minimum=now<climbUntil?122:distance>640?76:54;
            clearance(combat)=Max(minimum,MoveTowards(clearance(combat),minimum,6));
            if(current(combat)==null)SortiePilot.aim(combat)=waypoint;
        }
        void Look(float now){
            lookAt=now+1.82f+(air.GetInstanceID()&7)*.041f;
            if(air.weaponManager.currentWeaponStation?.SalvoInProgress==true)return;
            searches++;
            Unit best=null;WeaponStation tool=null;float score=0;
            var at=air.GlobalPosition();
            if(!returning&&now>=climbUntil)foreach(var row in side.trackingDatabase){
                var track=row.Value;
                if(track==null)continue;
                var known=track.GetPosition();
                var d=known-anchor;
                if(d.sqrMagnitude>2000*2000||!track.TryGetUnit(out var enemy)||!enemy||enemy.disabled||
                   enemy.NetworkHQ==side||!enemy.NetworkHQ||!enemy.NetworkHQ.faction||
                   FactionHelper.EmptyOrNoFactionOrNeutral(enemy.NetworkHQ.faction.factionName)||
                   !side.IsTargetPositionAccurate(enemy,75))continue;
                if(!(enemy is GroundVehicle||enemy is Aircraft||enemy is Building b&&Candidate.Weapon(b)))continue;
                float range=(known-at).magnitude;
                foreach(var s in air.weaponStations){
                    if(!Weapon(s))continue;
                    var req=s.WeaponInfo.targetRequirements;
                    if(range<req.minRange||range>req.maxRange*1.45f)continue;
                    var hit=CombatAI.AnalyzeTarget(s,air,track,out bool busy,0,range,1.6f);
                    if(busy||hit.opportunity<=0)continue;
                    float weight=hit.opportunity*(1+hit.threat)*(enemy==locked?1.55f:1)/(1+d.sqrMagnitude*.000003f);
                    if(weight<=score)continue;
                    best=enemy;score=weight;tool=s;
                }
            }
            if(searches>1&&ReferenceEquals(best,locked)&&ReferenceEquals(current(combat),best)&&(!best||air.weaponManager.currentWeaponStation==tool))return;
            locked=best;current(combat)=best;
            air.weaponManager.ClearTargetList();
            if(best){
                pilot.flightInfo.EnemyContact=true;
                air.weaponManager.currentWeaponStation=tool;
                air.weaponManager.AddTargetList(best);
            }
            choose(combat);
            if(best&&pilot.currentState==combat){sight(combat);choose(combat);}
        }
        IEnumerator Follow(){
            var wait=new WaitForSeconds(.37f);
            float until=Time.time+75;
            if(air.IsLanded())pilot.SwitchState(pilot.AIHeloTakeoffState);
            while(AirCargo.FriendlyPilot(air,side)&&pilot.currentState==pilot.AIHeloTakeoffState&&Time.time<until)yield return wait;
            if(!AirCargo.FriendlyPilot(air,side)||pilot.currentState==pilot.AIHeloTakeoffState||!Locate()){Release();yield break;}
            active[combat]=this;
            pilot.SwitchState(combat);
            while(AirCargo.FriendlyPilot(air,side)&&air.pilots[0]==pilot&&pilot.currentState==combat&&Locate()){
                float now=Time.time;
                Station(now);
                if(now>=lookAt)Look(now);
                yield return wait;
            }
            Release();
        }
        void End(){
            if(combat==null||!active.TryGetValue(combat,out var e)||e!=this)return;
            active.Remove(combat);
            if(!air||!pilot||pilot.currentState!=combat||air.Player!=null)return;
            noContact(combat)=0;
            if(!ReferenceEquals(locked,null)&&ReferenceEquals(current(combat),locked)){
                current(combat)=null;air.weaponManager.ClearTargetList();choose(combat);
            }
        }
        void OnDestroy()=>End();
        internal void Release(){
            StopAllCoroutines();End();Destroy(this);
        }
    }
}
