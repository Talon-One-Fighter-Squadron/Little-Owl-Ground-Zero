using System;
using NuclearOption.Networking;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;

namespace AH16N.Airborne {
    internal static partial class AirCargo {
        static void InstallSorties(Harmony patches,Action<Type,string,string,bool> hook){
            hook(typeof(Mission),"BeforeSave",nameof(ConfirmLandingZones),true);
            // This overload is used only for aircraft placed in a saved mission.
            var method=AccessTools.DeclaredMethod(typeof(Spawner),"TrySpawnAircraft",new[]{
                typeof(SavedAircraft),typeof(Player),typeof(Aircraft).MakeByRefType()});
            patches.Patch(method,prefix:new HarmonyMethod(typeof(AirCargo),nameof(BeforeSortie)),
                postfix:new HarmonyMethod(typeof(AirCargo),nameof(AfterSortie)));
            hook(typeof(Hangar),"SpawnAircraft",nameof(RegularHangar),false);
            hook(typeof(WeaponManager),"SelectAIAircraftWeapons",nameof(RegularPilot),true);
            hook(typeof(AIPilotLandingState),"LandingState_SearchAirbase",nameof(ArrivalField),false);
            hook(typeof(AIPilotLandingState),"StabilizedApproach",nameof(LeadFlare),false);
            hook(typeof(AIPilotTransportState),"ChooseTransportMode",nameof(PlaneArrival),false);
            hook(typeof(DynamicMap),"Maximize",nameof(OnFlightMap),true);
            hook(typeof(AirbaseMapIcon),"UpdateIcon",nameof(SizeMapBase),true);
            hook(typeof(DynamicMap),"Maximize",nameof(MapUnitPriority),true);
            hook(typeof(DynamicMap),"Minimize",nameof(RestoreMapPriority),true);
            hook(typeof(ExtraUiInput),"Update",nameof(InfantryInput),true);
            hook(typeof(AIHeloCombatState),"AssessHQTargets",nameof(GuardPriority),false);
            hook(typeof(AIHeloCombatState),"NoTarget",nameof(GuardStation),false);
            hook(typeof(AIHeloTransportState),"EjectionCheck",nameof(LoadingOnGround),false);
            hook(typeof(AIHeloTransportState),"FixedUpdateState",nameof(SkidCollective),true);
        }
        // Protect AI resupply from a preset that happens to contain troops.
        // No edits to the shared preset, editor, player or ordinary freight.
        static void RegularHangar(Player __0,ref Loadout __2){
            if(__0==null&&AirNetwork.Authority)StripAutomatic(ref __2);
        }
        static void RegularPilot(ref Loadout __result){
            if(AirNetwork.Authority)StripAutomatic(ref __result);
        }
        internal static void StripAutomatic(ref Loadout plan){
            if(plan==null)return;
            var mounts=plan.mounts;
            bool copied=false;
            for(int i=0;i<mounts.Count;i++){
                var station=mounts[i];
                var weapon=station.WeaponMount;
                if(!weapon)continue;
                if(weapon.jsonKey==Transport.Id||OldBench(weapon)){
                    if(!copied){plan=plan.Clone();copied=true;}
                    plan.mounts[i]=Loadout.Mount.Empty;
                    continue;
                }
                var list=station.CargoLoad?.CarriedUnits;
                if(list==null)continue;
                for(int j=list.Count-1;j>=0;j--){
                    if(list[j]?.StartsWith(Manifest.Prefix,StringComparison.Ordinal)!=true&&!RideKey(list[j]))continue;
                    if(!copied){plan=plan.Clone();copied=true;}
                    plan.mounts[i].CargoLoad.CarriedUnits.RemoveAt(j);
                }
            }
        }
        // Objects may have moved after the designer picked an LZ. Refresh
        // on the actual editor save, including Save As and test flight.
        static void ConfirmLandingZones(Mission __instance){
            if(GameManager.gameState!=GameState.Editor||__instance!=MissionManager.CurrentMission||__instance.aircraft==null)return;
            System.Collections.Generic.List<ZoneSurvey> sites=null;
            bool changed=false;
            foreach(var a in __instance.aircraft){
                if(a?.inventory?.StoredList==null||!SelectedParty(a))continue;
                var mark=DropMark.Read(a);
                if(mark.mode==Sortie.Automatic||a.type=="CargoJet1"&&mark.mode==Sortie.Land)continue;
                if(sites==null){Physics.SyncTransforms();sites=new System.Collections.Generic.List<ZoneSurvey>();}
                if(!ZoneSurvey.Plan(a,mark,sites,out var checkedMark)){
                    // Never store a stale green light. Retain the user's request
                    // so the editor can display it for correction.
                    checkedMark=new DropMark(mark.mode,mark.at,null,mark.elevated);
                    LittleOwl.Log.LogWarning("No safe deployment area for "+a.UniqueName+" near "+mark.at);
                }
                changed|=mark.elevated!=checkedMark.elevated||mark.at!=checkedMark.at||(mark.pads==null)!=(checkedMark.pads==null);
                DropMark.Write(a,checkedMark);
            }
            // A designer may have placed an obstacle after picking a zone.
            // Reflect the serialized coordinates in the open editor panel.
            if(changed)InfantryPanel.SitesChanged();
        }
        static bool SelectedParty(SavedAircraft a){
            var saved=a?.savedLoadout?.Selected;
            if(saved==null)return false;
            for(int i=0;i<saved.Count;i++){
                if(saved[i] is SavedWeaponMount w&&w.Key==Transport.Id)return a.type=="AH16N_LittleOwl";
                if(!(saved[i] is SavedCargoMount c)||c.Cargo==null)continue;
                foreach(var key in c.Cargo)
                    if(key?.StartsWith(Manifest.Prefix,StringComparison.Ordinal)==true)return Cabin.Find(a.type)!=null;
            }
            return false;
        }
        static void BeforeSortie(SavedAircraft __0,out bool __state){
            __state=AirNetwork.Authority&&SelectedParty(__0);
            if(__state)Register(Cabin.Find(__0.type)??Cabin.Ibis);
        }
        static void AfterSortie(SavedAircraft __0,Player __1,Aircraft __2,bool __result,bool __state){
            if(!__state||!__result||__1!=null||!__2||__0.playerControlled)return;
            var mark=DropMark.Read(__0);
            if(mark.mode==Sortie.Automatic||__2.GetComponent<SortiePilot>())return;
            var delivery=__2.gameObject.AddComponent<SortiePilot>();
            delivery.air=__2;delivery.mark=mark;delivery.saved=__0;
            if(delivery.isActiveAndEnabled)delivery.Begin();
        }
        static bool AssignedPilot(Aircraft a,Pilot p)=>a&&a.TryGetComponent<SortiePilot>(out var active)&&active.Owns(p);
        static bool ArrivalField(Aircraft ___aircraft,Pilot ___pilot,int ___landingMode,ref Airbase ___airbase,
            ref Airbase.Runway.RunwayUsage ___runwayUsage,ref float ___adjustedLandingSpeed){
            if(___landingMode!=0||!___aircraft||!___aircraft.TryGetComponent<SortiePilot>(out var task)||
               !task.RequestStrip(___pilot,ref ___airbase,ref ___runwayUsage,ref ___adjustedLandingSpeed))return true;
            return false;
        }
        // Only the editor's loaded Mercator at the end of a fixed runway.
        // Ease into the native vertical aim before its two-second flare
        // impulse. Keep the normal traffic pattern, steering, brakes,
        // suspension, abort checks and actual aircraft physics.
        static void LeadFlare(bool __0,Aircraft ___aircraft,Pilot ___pilot,Airbase.Runway.RunwayUsage ___runwayUsage,
            ref Vector3 ___glideslopeCorrection,ref float ___flareTweak){
            var a=___aircraft;
            if(__0||!a||a.radarAlt>42f||a.speed<48||!a.TryGetComponent<SortiePilot>(out var job)||
                !job.LandingCargo(___pilot)||___runwayUsage.Runway.GetVelocity().sqrMagnitude>.01f)return;
            var delta=___runwayUsage.GetTouchdownPoint()-a.GlobalPosition();
            float h=-delta.y-a.definition.spawnOffset.y;
            if(h>27||h< -2||delta.sqrMagnitude>610f*610f)return;
            Vector3 line=___runwayUsage.GetDirection().normalized;
            float range=Vector3.Dot(line,delta);
            if(range< -320||Vector3.Dot(line,a.transform.forward)<.94f)return;
            float d=200f+.2f*range;
            float speed=Mathf.Max(48,Vector3.Dot(a.rb.linearVelocity,line));
            float sink=Mathf.Clamp(.22f*h+1.17f,1.14f,speed*.06f);
            float pitch=a.transform.forward.y*Mathf.Rad2Deg;
            float rate=-Vector3.Dot(a.transform.right,a.rb.angularVelocity)*Mathf.Rad2Deg;
            float lead=Mathf.Min(1.41f,.25f*sink);
            float target=-sink+lead-.42f*(a.rb.linearVelocity.y+sink)-.34f*rate-.32f*Mathf.Max(0,pitch-3);
            float correction=d*(-.06f-Mathf.Clamp(target,-7f,.8f)/speed)+(.06f*range-h);
            float blend=Person.E(27f,17f,h);
            ___glideslopeCorrection.y=Mathf.Lerp(___glideslopeCorrection.y,Mathf.Clamp(correction,-21f,6f),blend);
            ___flareTweak=-.001f;
        }
        static bool PlaneArrival(Aircraft ___aircraft,Pilot ___pilot)=>!AssignedPilot(___aircraft,___pilot)&&
            (!___aircraft||!___aircraft.TryGetComponent<StripWait>(out var hold)||!hold.Tick(___pilot));
        static void SkidCollective(Aircraft ___aircraft,Pilot __0){
            if(___aircraft&&___aircraft.radarAlt<.74f&&___aircraft.speed<2.5f&&
                ___aircraft.TryGetComponent<SortiePilot>(out var delivery))delivery.SettleSkids(__0);
        }
        static bool LoadingOnGround(Aircraft ___aircraft,Pilot ___pilot,RotorShaft ___rotorShaft,float ___maxRPM){
            // A stationary helicopter outside the airbase network normally
            // ejects below five metres. A commanded touchdown can spend
            // several seconds there before the first passenger steps off.
            if(!___aircraft||___aircraft.speed>=1f||___aircraft.radarAlt>=5f||
               !___aircraft.TryGetComponent<SortiePilot>(out var job)||!job.OnFinal(___pilot))return true;
            // Retain all of the pilot's real emergency checks.
            return ___aircraft.partDamageTracker.GetDetachedRatio()>.12f||
                   ___rotorShaft!=null&&___rotorShaft.GetRPM()<___maxRPM*.1f||
                   WaterManager.IsUnderWater(___aircraft.cockpit.xform.position);
        }
    }
    internal sealed partial class Deck {
        internal static Deck Aboard(Aircraft a){
            for(int i=0;i<active.Count;i++){
                var deck=active[i];
                if(deck&&deck.live&&!deck.disposed&&deck.plane==a)return deck;
            }
            return null;
        }
    }
}
