using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using NuclearOption.SavedMission;

namespace AH16N.Airborne {
    internal static partial class AirCargo {
        internal static void InstallRideCargo(Harmony h){
            HarmonyMethod Bind(string name)=>new HarmonyMethod(typeof(AirCargo),name);
            var deployment=AccessTools.DeclaredMethod(typeof(UnitCargo),"ServerDeployWhenDoorsOpen")?
                .GetCustomAttribute<AsyncStateMachineAttribute>()?.StateMachineType;
            var advance=deployment==null?null:AccessTools.DeclaredMethod(deployment,"MoveNext");
            if(advance==null){DisableRideCargo("cargo release");return;}
            h.Patch(advance,transpiler:Bind(nameof(RideDeployment)));
            h.Patch(AccessTools.DeclaredMethod(typeof(UnitCargo),"SpawnFromLoadout"),transpiler:Bind(nameof(RidePacking)));
            h.Patch(AccessTools.DeclaredMethod(typeof(CargoLoad),"AvailableFromHQ"),transpiler:Bind(nameof(RideInventory)));
            h.Patch(AccessTools.DeclaredMethod(typeof(WeaponManager),"ReturnWeapons"),transpiler:Bind(nameof(RideReturns)));
            h.Patch(AccessTools.DeclaredMethod(typeof(CargoManagerUI),"NeedAirbaseSupplyCheck"),prefix:Bind(nameof(RideSupply)));
            h.Patch(AccessTools.DeclaredMethod(typeof(WeaponChecker),"VetLoadout"),prefix:Bind(nameof(RideAircraft)));
            h.Patch(AccessTools.DeclaredMethod(typeof(WeaponChecker),"VetCargo"),prefix:Bind(nameof(RideCheck)),postfix:Bind(nameof(RideMass)));
            h.Patch(AccessTools.DeclaredMethod(typeof(UnitCargo),"TryAddUnit"),prefix:Bind(nameof(RideFits)));
            h.Patch(AccessTools.DeclaredMethod(typeof(WeaponManager),"GetCurrentValue"),postfix:Bind(nameof(RideValue)));
            h.Patch(AccessTools.DeclaredMethod(typeof(WeaponChecker),"GetLoadoutFullValue"),postfix:Bind(nameof(RideFullValue)));
            h.Patch(AccessTools.DeclaredMethod(typeof(Spawner),"SpawnUnit"),postfix:Bind(nameof(RideReleased)));
        }
        // Keep the stock loader, editor events, saved key order and supply
        // accounting. Only substitute the reads that differ for a ride.
        static bool rideUnavailable;
        static void DisableRideCargo(string hook){
            rideUnavailable=true;
            LittleOwl.Log.LogWarning("Unrecognized "+hook+" routine. Aircraft freight passengers disabled.");
        }
        static readonly MethodInfo rideLookup=AccessTools.DeclaredMethod(typeof(Dictionary<string,UnitDefinition>),"TryGetValue");
        static IEnumerable<CodeInstruction> ReplaceRideRead(IEnumerable<CodeInstruction> body,MethodInfo read,string helper){
            var code=new List<CodeInstruction>(body);
            CodeInstruction access=null;
            foreach(var op in code)if(read!=null&&op.Calls(read)){
                if(access!=null){DisableRideCargo(helper);return code;}
                access=op;
            }
            if(access==null){DisableRideCargo(helper);return code;}
            access.opcode=OpCodes.Call;
            access.operand=AccessTools.DeclaredMethod(typeof(AirCargo),helper);
            return code;
        }
        static IEnumerable<CodeInstruction> RideDeployment(IEnumerable<CodeInstruction> instructions)=>
            ReplaceRideRead(instructions,AccessTools.PropertyGetter(typeof(List<CarriedUnit>),"Count"),nameof(DeployableFreight));
        static IEnumerable<CodeInstruction> RidePacking(IEnumerable<CodeInstruction> instructions)=>
            ReplaceRideRead(instructions,rideLookup,nameof(PackDefinition));
        static IEnumerable<CodeInstruction> RideInventory(IEnumerable<CodeInstruction> instructions)=>
            ReplaceRideRead(instructions,rideLookup,nameof(SupplyDefinition));
        static IEnumerable<CodeInstruction> RideReturns(IEnumerable<CodeInstruction> instructions)=>
            ReplaceRideRead(instructions,AccessTools.DeclaredMethod(typeof(UnitCargo),"GetCargoDefinitions"),nameof(RemainingFreight));
        // Check the actual rear item after the doors open and pending clears,
        // immediately before the server broadcasts the drop and spends ammo.
        // Match CarriedUnit.Deploy's altitude threshold and the stock tie order.
        static int DeployableFreight(List<CarriedUnit> items){
            int n=items.Count;
            if(n==0||rides.Count==0)return n;
            CarriedUnit rear=null;
            float z=float.MaxValue;
            foreach(var item in items){
                if(!item)continue;
                float at=item.transform.localPosition.z;
                if(at<z){rear=item;z=at;}
            }
            if(rear&&RideOf(rear.GetDefinition())!=null&&rear.GetUnit() is Aircraft a&&a&&a.IsServer&&
               a.radarAlt>5f&&!rear.GetDefinition().IsAirdroppable)return 0;
            return n;
        }
        static bool PackDefinition(Dictionary<string,UnitDefinition> source,string key,out UnitDefinition item)=>
            RideKey(key)?ResolveRide(key,out item):source.TryGetValue(key,out item);
        static bool SupplyDefinition(Dictionary<string,UnitDefinition> source,string key,out UnitDefinition item){
            if(!RideKey(key))return source.TryGetValue(key,out item);
            if(!ResolveRide(key,out item))return false;
            item=RideBase(item);
            return true;
        }
        static void RideSupply(ref UnitDefinition __0){
            if(rides.Count!=0)__0=RideBase(__0);
        }
        static List<UnitDefinition> RemainingFreight(UnitCargo bay){
            var booked=bay.GetCargoDefinitions();
            if(rides.Count!=0)foreach(var d in booked)if(RideOf(d)!=null){
                // cargoUnits is the original loadout, even after a drop.
                // Refund only vehicles still physically present on this rack.
                var items=physical(bay);
                var remaining=new List<UnitDefinition>(items.Count);
                foreach(var unit in items)if(unit)remaining.Add(RideBase(unit.GetDefinition()));
                return remaining;
            }
            return booked;
        }
        // VetCargo only receives dimensions. Reject a copied cargo key on
        // the wrong aircraft or station before any supply can be reserved.
        static void RideAircraft(AircraftDefinition __0,Loadout __1){
            var mounts=__1?.mounts;
            if(mounts==null)return;
            var cabin=__0?Cabin.Find(__0.jsonKey):null;
            for(int i=0;i<mounts.Count;i++){
                if(cabin!=null&&cabin.slot==i)continue;
                var list=mounts[i].CargoLoad?.CarriedUnits;
                if(list==null)continue;
                for(int j=list.Count-1;j>=0;j--)if(RideKey(list[j]))list.RemoveAt(j);
            }
        }
        // Give the original checker the depot identity and complete price.
        // Keep the native packer and pending reservations untouched on failure.
        static bool RideCheck(CargoLimits cargo,ref float costPerUnit,ref string carriedUnit,float cargoMass,
                              ref string failReason,ref int failCost,ref bool __result,out float __state){
            __state=0;
            if(!RideKey(carriedUnit))return true;
            if(!AirNetwork.Authority||Cabin.Find(cargo)==null||!ResolveRide(carriedUnit,out var item)||
               !item.IsAllowed(MissionManager.AllowEventContent)||item.mass>cargo.massLimit-cargoMass){
                failReason="Invalid infantry vehicle or above payload limit";failCost=1;__result=false;return false;
            }
            var r=RideOf(item);
            carriedUnit=r.stock.jsonKey;
            costPerUnit+=r.price;
            __state=r.kg;
            return true;
        }
        static void RideMass(float __state,bool __result,ref float cargoMass){
            if(__result&&__state!=0)cargoMass+=__state;
        }
        static bool RideFits(UnitCargo __instance,UnitDefinition unit,ref bool __result){
            if(!unit||!RideKey(unit.jsonKey))return true;
            var c=Cabin.Find(__instance.CargoLimits);
            if(CanPack&&c!=null&&Cabin.Find(__instance.GetAircraft())==c&&RideOf(unit)!=null&&
                unit.IsAllowed(MissionManager.AllowEventContent))return true;
            __result=false;return false;
        }
        static void RideValue(WeaponManager __instance,bool includeCargo,ref float __result){
            if(includeCargo&&rides.Count!=0)RideCost(__instance,false,ref __result);
        }
        static void RideFullValue(WeaponManager weaponManager,bool includeCargo,ref float __result){
            if(includeCargo&&rides.Count!=0)RideCost(weaponManager,true,ref __result);
        }
        static void RideCost(WeaponManager manager,bool full,ref float amount){
            if(!manager||!Ready||manager.hardpointSets==null)return;
            foreach(var set in manager.hardpointSets){
                if(set.mount.MountType!=MountType.Cargo||set.hardpoints.Count==0)continue;
                var root=set.hardpoints[0].GetSpawnedPrefab();
                if(!root||!root.TryGetComponent<UnitCargo>(out var bay))continue;
                var booked=bay.GetCargoDefinitions();
                var live=physical(bay);
                if(booked==null||live==null)continue;
                int count=full?booked.Count:live.Count;
                float passengers=0;
                for(int i=0;i<count;i++){
                    var d=full?booked[i]:live[i]?live[i].GetDefinition():null;
                    var r=RideOf(d);
                    if(r!=null)passengers+=r.price;
                }
                if(passengers<=0)continue;
                amount+=passengers;
                // Adjust already handles the native round count for a mixed
                // bay with a cabin rack. Freight-only previews can have zero
                // displayed ammo until the native station is re-created.
                var mount=set.mount.WeaponMount;
                if(Loaded(bay)==null&&mount&&mount.info)
                    amount+=(count-(full?mount.ammo:bay.ammo))*mount.info.costPerRound;
            }
        }
        // The game's CarriedUnit.Deploy supplies this exact definition to
        // SpawnUnit, which creates the stock vehicle from its original prefab.
        // No scan, proximity matching, second release or client-side spawn.
        static void RideReleased(UnitDefinition __0,Unit __4,Unit __result){
            if(rides.Count==0||!(__result is GroundVehicle car)||!(__4 is Aircraft plane)||
               !plane||!car||!AirNetwork.Authority||!Ready||!car.IsServer||car.disabled)return;
            var r=RideOf(__0);
            if(r==null||car.definition!=r.stock||car.NetworkHQ!=plane.NetworkHQ||
               !RideCount(r.seats,RideSeats(r.stock))||car.GetComponent<EditorDispatch>())return;
            var cabin=Cabin.Find(plane);
            if(cabin==null)return;
            foreach(var station in plane.weaponStations){
                if(!station.Cargo)continue;
                foreach(var weapon in station.Weapons){
                    if(!(weapon is UnitCargo bay)||!bay||Cabin.Find(bay.CargoLimits)!=cabin)continue;
                    var load=rolling(bay);
                    if(!load||load.GetDefinition()!=r.item)continue;
                    var dispatch=car.gameObject.AddComponent<EditorDispatch>();
                    dispatch.car=car;dispatch.seats=r.seats;dispatch.kit=r.kit;dispatch.auto=false;
                    return;
                }
            }
        }
    }
}
