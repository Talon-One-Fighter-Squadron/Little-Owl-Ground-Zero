using System;
using System.Collections.Generic;
using HarmonyLib;
using NuclearOption.MissionEditorScripts;
using NuclearOption.MissionEditorScripts.MultiSelect;
using NuclearOption.SavedMission;
using UnityEngine;
using UnityEngine.UI;

namespace AH16N.Airborne {
    internal static partial class AirCargo {
        // Bind only this hull. Leave the editor's inventory panel in charge of
        // selection, saving, multiple selection, undo and quantity controls.
        static void InstallShore(Action<Type,string,string,bool> hook){
            hook(typeof(InventoryInspector),"CreatePossibleSupplyList",nameof(DeckChoices),false);
            hook(typeof(InventoryInspector),"CreatePossibleSupplyList",nameof(DeckContents),true);
            hook(typeof(InventoryInspector),"RefreshUI",nameof(RefreshBerths),true);
            hook(typeof(UnitStorage),"CanFit",nameof(DeckSpace),false);
            hook(typeof(UnitStorage),"AddOrRemoveUnitEditor",nameof(ChangeBay),false);
            hook(typeof(UnitStorage),"CanStoreUnit",nameof(EmbarkSpace),true);
            hook(typeof(UnitStorage),"DeployUnits",nameof(UnloadBay),false);
            hook(typeof(UnitStorage),"HasFinishedDeploying",nameof(LastAshore),true);
            hook(typeof(LandingCraftAI),"SetDestination",nameof(BeachApproach),true);
            hook(typeof(LandingCraftAI),"Steer",nameof(BeachSpeed),true);
        }
        // The stock landing path ends at the waterline. The ship's generic
        // arrival radius can brake it before the cushion reaches land. Keep the
        // player's destination and the native unload, change only the final run.
        static void BeachApproach(LandingCraftAI __instance,Ship ___ship,UnitStorage ___unitStorage,
                                  ref Vector3 ___shoreDirection,ref GlobalPosition ___destination){
            if(__instance.state!=ShipAI.ShipAIState.landing||!AirNetwork.Authority||
               !___ship||!___ship.IsServer||!___ship.LocalSim||___ship.disabled||!___unitStorage||
               !HasParty(___unitStorage.GetStoredList())||Landing(___unitStorage)!=___ship)return;
            var command=___ship.UnitCommand.GetCommandCached();
            var start=___ship.transform.position;
            float sea=Datum.LocalSeaY;
            // An already lined-up craft near a landing beach should not turn
            // back out to the sea lane on the other side of its objective.
            if(command.FromPlayer){
                var axis=command.position.ToLocalPosition()-start;axis.y=0;
                float length=axis.magnitude;
                if(length>6f&&length<4200f){
                    axis/=length;
                    start.y=sea+.10f;
                    if(Vector3.Dot(___ship.transform.forward,axis)>.82f&&
                       Physics.Linecast(start,start+axis*Mathf.Min(length,116),out var strike,PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore)&&
                       SafeRun(strike.point,axis,sea)){
                        ___shoreDirection=axis;
                        ___destination=(strike.point+axis*(___ship.maxRadius+159f)).ToGlobalPosition();
                        return;
                    }
                }
            }
            if(___destination.y!=0f||___shoreDirection.sqrMagnitude<1)return;
            var original=Vector3.ProjectOnPlane(___shoreDirection,Vector3.up).normalized;
            if(SafeRun(___destination.ToLocalPosition(),original,sea))
                ___destination+=original*(___ship.maxRadius+159f);
        }
        static bool SafeRun(Vector3 entry,Vector3 forward,float sea){
            var side=Vector3.Cross(Vector3.up,forward)*4.9f;
            for(int z=6;z<=48;z+=7){
                float first=0;
                for(int x=-1;x<=1;x++){
                    if(!PathfindingAgent.RaycastTerrain(entry+forward*z+side*x,out var floor)||
                       floor.normal.y<.973f||floor.point.y<sea+.075f||floor.point.y>sea+1.2f+.166f*z)return false;
                    if(x<0)first=floor.point.y;
                    else if(Mathf.Abs(first-floor.point.y)>1.36f)return false;
                }
            }
            return true;
        }
        static void BeachSpeed(LandingCraftAI __instance,Ship ___ship,ShipInputs ___inputs,UnitStorage ___unitStorage,
                               float ___lastSteeringUpdate,GlobalPosition ___destination){
            // Work at the game's 5 Hz steering cadence. Only take throttle
            // away, never override the pilot's stop or collision avoidance.
            if(__instance.state!=ShipAI.ShipAIState.landing||___lastSteeringUpdate!=Time.timeSinceLevelLoad||
               !AirNetwork.Authority||!___ship||!___ship.IsServer||!___ship.LocalSim||
               !___unitStorage||___inputs.throttle<0f||!HasParty(___unitStorage.GetStoredList()))return;
            float remaining=(___destination-___ship.GlobalPosition()).magnitude-(___ship.maxRadius+159f);
            if(remaining>260f)return;
            float limit=Mathf.Sqrt(8.5f*8.5f+2.3f*Mathf.Max(0,remaining-30));
            ___inputs.throttle=Mathf.Min(___inputs.throttle,Mathf.Max(-.85f,.075f+(limit-___ship.speed)*.53f));
        }
        internal static Ship Landing(UnitStorage bay){
            if(!bay||!bay.UnitPart)return null;
            var unit=bay.GetUnit() as Ship;
            return unit&&unit.definition&&unit.definition.jsonKey==Cabin.Shore.key?unit:null;
        }
        static void DeckChoices(UnitStorage __0){
            if(GameManager.gameState==GameState.Editor&&Landing(__0))Register(Cabin.Shore);
        }
        static bool DeckSpace(UnitStorage __instance,UnitDefinition __0,ref bool __result){
            if(!IsPrivate(__0))return true;
            __result=Get(__0)?.cabin==Cabin.Shore&&Landing(__instance)&&
                (GameManager.gameState==GameState.Editor||AirNetwork.Playing);
            return false;
        }
        static bool IsShore(string id)=>id!=null&&id.StartsWith("LB_Air_LandingCraft1_",StringComparison.Ordinal);
        internal static bool HasParty(List<UnitCount> cargo){
            if(cargo!=null)foreach(var line in cargo)if(line.Count>0&&IsShore(line.UnitType))return true;
            return false;
        }
        // Four abreast per row. Once the ramp is down, leave the hinged
        // section empty. A civilian cargo-only mission keeps the stock limits.
        internal static int Room(UnitStorage bay,UnitDefinition add){
            var stored=bay.GetStoredList();
            return Room(bay,add,stored);
        }
        internal static int Room(UnitStorage bay,UnitDefinition add,List<UnitCount> stored){
            bool infantry=IsShore(add.jsonKey);
            if(!infantry&&!HasParty(stored))return int.MaxValue;
            float kg=bay.MassLimit,depth=15.84f;
            int rows=12;
            if(stored!=null)foreach(var item in stored){
                if(item.Count<=0)continue;
                if(!Encyclopedia.Lookup.TryGetValue(item.UnitType,out var def)||!def)return 0;
                bool troops=IsShore(item.UnitType);
                if(troops)rows-=item.Count;
                depth-=item.Count*(troops?Cabin.Shore.spacing:def.length+.56f);
                kg-=item.Count*def.mass;
            }
            if(rows<0||kg<0||depth<0)return 0;
            int slots=Mathf.FloorToInt(depth/(infantry?Cabin.Shore.spacing:Mathf.Max(.56f,add.length+.56f)));
            if(infantry)slots=Math.Min(rows,slots);
            return Math.Max(0,Math.Min(slots,Mathf.FloorToInt(kg/Mathf.Max(1,add.mass))));
        }
        static void DeckContents(UnitStorage __0,List<UnitDefinition> __result){
            if(!Landing(__0)||GameManager.gameState!=GameState.Editor)return;
            // IsAllowed can exclude a marker definition with no native type.
            // Append the six choices in kit order once, after stock entries.
            for(int i=__result.Count-1;i>=0;i--)if(IsPrivate(__result[i])||Room(__0,__result[i])==0)__result.RemoveAt(i);
            for(int i=0;i<6;i++){
                var plan=At(Cabin.Shore,4,(Detail)(i%3),i>=3);
                if(plan!=null&&Room(__0,plan.definition)>0)__result.Add(plan.definition);
            }
        }
        static readonly System.Reflection.FieldInfo berthText=AccessTools.Field(typeof(InventoryInspectorItem),"unitName");
        static readonly System.Reflection.FieldInfo addSeat=AccessTools.Field(typeof(InventoryInspectorItem),"addButton");
        static void RefreshBerths(MultiSelect<(SavedUnit saved,UnitStorage storage)> ___targets,List<InventoryInspectorItem> ___entries){
            if(___targets.Targets.Count==0||!Landing(___targets.Targets[0].storage))return;
            foreach(var item in ___entries){
                if(!item||!item.UnitDefinition||!(addSeat?.GetValue(item) is Button key))continue;
                var team=Get(item.UnitDefinition);
                if(team!=null&&team.cabin==Cabin.Shore&&berthText?.GetValue(item) is TMPro.TMP_Text title){
                    foreach(var line in ___targets.Targets[0].storage.GetStoredList()){
                        if(line.UnitType!=team.id)continue;
                        title.text=(line.Count*team.count)+" infantry   "+Manifest.NameOf(team.detail)+(team.armed?" + AT/AA":"");
                        break;
                    }
                }
                foreach(var target in ___targets.Targets)
                    if(Room(target.storage,item.UnitDefinition)<1){key.interactable=false;break;}
            }
        }
        static bool ChangeBay(UnitStorage __instance,UnitDefinition __1,int __2){
            if(__2<=0||!__1)return true;
            if(!Landing(__instance))return !IsPrivate(__1);
            return (!IsPrivate(__1)||IsShore(__1.jsonKey))&&Room(__instance,__1)>=__2;
        }
        static void EmbarkSpace(UnitStorage __instance,UnitDefinition __0,ref int __2,ref bool __result){
            if(!__result||!__0||!Landing(__instance))return;
            __2=Math.Min(__2,Room(__instance,__0));__result=__2>0;
        }
        static readonly AccessTools.FieldRef<UnitStorage,bool> deployingFlag=AccessTools.FieldRefAccess<UnitStorage,bool>("deployingUnits");
        internal static bool Busy(UnitStorage storage)=>deployingFlag(storage);
        static bool UnloadBay(UnitStorage __instance){
            if(Busy(__instance))return true;
            if(__instance.TryGetComponent<ShoreParty>(out var running)&&running.working)return false;
            var list=__instance.GetStoredList();
            if(!HasParty(list))return true;
            var vessel=Landing(__instance);
            if(!vessel||!vessel.IsServer||!vessel.LocalSim||vessel.disabled||!AirNetwork.Authority)return false;
            Register(Cabin.Shore);
            if(!Ready||!Encyclopedia.Lookup.ContainsKey(Transport.GuardId)){
                LittleOwl.Log.LogWarning("Landing craft retained infantry. Missing squad model or unit definition.");
                return false;
            }
            var party=running?running:__instance.gameObject.AddComponent<ShoreParty>();
            return party.Begin(vessel,__instance,list);
        }
        static void LastAshore(UnitStorage __instance,ref bool __result){
            if(__result&&__instance.TryGetComponent<ShoreParty>(out var group)&&group.working)__result=false;
        }
    }
}
