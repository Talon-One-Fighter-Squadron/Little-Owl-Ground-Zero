using Mirage;
using NuclearOption.Networking;
using NuclearOption.SavedMission;
using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace AH16N.Airborne {
    internal static partial class AirNetwork {
        // Resolve the seat owner again at release. The connection may have
        // changed faction or left since the C-75 opened its seats.
        internal static bool OwlOwner(Player player){
            if(Client)return CanSend&&GameManager.IsLocalPlayer(player);
            if(!Authority||!player.IsServer||player.Owner==null)return false;
            if(GameManager.gameState==GameState.SinglePlayer)return FieldControl.Local==player;
            if(GameManager.IsLocalPlayer(player))return true;
            var c=player.Owner;
            var peer=Find(c);
            return peer!=null&&peer.ready&&peer.side==player.HQ&&c.IsConnected&&
                c.IsAuthenticated&&c.SceneIsReady&&c.TryGetPlayer<Player>(out var owner)&&owner==player;
        }
    }

    // Only the C-75 dispatch owns the packed seat, its motion and its cost.
    // The unfolded helicopter is born with the pilot as its original owner.
    internal static class OwlArrival {
        internal const float Fuel=.71f;
        internal const float LoadedMass=1534.66f; // 1052 + 146.26 fuel + 254 pods + 82.4 guns
        internal const float LoadedCost=15.6346f; // 15 frame + .62 pods + .0146 guns

        static AircraftDefinition Definition(){
            return Encyclopedia.Lookup!=null&&Encyclopedia.Lookup.TryGetValue(LittleOwl.Key,out var entry)
                ?entry as AircraftDefinition:null;
        }
        internal static bool CanLaunch(Player player,Aircraft carrier,out string reason){
            reason="Pilot unavailable";
            if(!player||!player.HQ||!player.HQ.faction||!player.PlayerRef.Valid()||
                !AirNetwork.OwlOwner(player)||GameManager.gameResolution!=GameResolution.Ongoing)return false;
            reason="C-75 unavailable";
            if(!carrier||carrier.disabled||!carrier.rb||!carrier.networked||carrier.NetId==0||
                Cabin.Find(carrier)!=Cabin.Mercator||carrier.NetworkHQ!=player.HQ||
                carrier.HasEjected()||carrier.Player==player)return false;
            if(GameManager.gameState==GameState.Multiplayer&&
                (!carrier.Player||carrier.Player.Aircraft!=carrier||carrier.Player.HQ!=player.HQ))return false;
            reason="Leave current aircraft or duty";
            if(player.Aircraft&&!player.Aircraft.disabled||player.PilotDismounted||player.AircraftSpawnPending||
                FieldControl.Owns(player)||FieldPassenger.Owns(player)||FieldGunner.Owns(player)||
                GameManager.IsLocalPlayer(player)&&(FieldControl.Active||FieldControl.Waiting||FieldControl.Falling||
                    FieldPassenger.Active||FieldGunner.Active))return false;
            var model=Definition();
            reason="Little Owl unavailable";
            if(!model||!model.unitPrefab||!model.aircraftParameters||
                model.aircraftParameters.DefaultPlayerLoadout==null||!Spawner.i)return false;
            reason="Little Owl restricted";
            if(player.HQ.restrictedAircraft.Contains(model.jsonKey)||
                player.PlayerRank<model.aircraftParameters.rankRequired)return false;
            reason=null;
            return true;
        }

        // The cargo option supplies its own kit. The pallet, the prewarm
        // and the spawned aircraft must use the same hardpoint order.
        internal static WeaponMount CargoStore(int slot){
            var key=slot==0||slot==1?Hydra.Key:slot==2?"LB_GAU19_L":slot==3?"LB_GAU19_R":null;
            var lookup=Encyclopedia.WeaponLookup;
            return key!=null&&lookup!=null&&lookup.TryGetValue(key,out var weapon)?weapon:null;
        }
        internal static Loadout Stores(AircraftDefinition model,FactionHQ side){
            var frame=model.unitPrefab.GetComponent<Aircraft>();
            if(!frame||!frame.weaponManager)return null;
            var sets=frame.weaponManager.hardpointSets;
            var kit=model.aircraftParameters.DefaultPlayerLoadout.Clone();
            if(sets==null||sets.Length!=kit.mounts.Count||sets.Length==0)return null;
            for(int i=0;i<sets.Length;i++){
                kit.mounts[i]=Loadout.Mount.Empty;
                var mount=CargoStore(i);
                if(!mount)continue;
                if(mount.Cargo||!mount.info||mount.info.nuclear||mount.info.strategic||
                    !WeaponChecker.MountAllowedHardpoint(mount,sets[i])||!WeaponChecker.MountAllowedHQ(mount,side))
                    continue;
                kit.mounts[i]=new Loadout.Mount(mount);
            }
            return kit;
        }

        internal static Aircraft Launch(Player player,Aircraft carrier,GlobalPosition position,Q heading,V velocity){
            if(!AirNetwork.Authority||!CanLaunch(player,carrier,out _)||!carrier.IsServer||!Spawner.i.IsServer)return null;
            // The host supplies the actual rollout pose. Normal release limits
            // belong to the ramp controller. Reject an invalid or on-deck pose.
            V aft=carrier.transform.InverseTransformPoint(position.ToLocalPosition());
            float q=Q.Dot(heading,heading);
            if(!(q>.5f&&q<1.5f&&aft.z< -30&&aft.sqrMagnitude<150*150&&carrier.radarAlt>10&&
                velocity.sqrMagnitude<200*200&&V.Dot(velocity,heading*V.forward)>0))return null;
            var model=Definition();
            var side=player.HQ;
            var kit=Stores(model,side);
            if(kit==null)return null;
            var livery=new LiveryKey(model.aircraftParameters.GetFirstLiveryForFaction(side.faction));
            float before=player.Allocation;
            // No hangar. Native spawn applies inherited velocity before
            // SpawnedInPosition, powering the engine, unfolding the rotor and
            // setting up the cockpit on the owning machine, including guests.
            var aircraft=Spawner.i.SpawnAircraft(player,model.unitPrefab,kit,Fuel,livery,
                position,heading,velocity,null,side,null,1f,.5f);
            if(!aircraft||aircraft.Player!=player||player.Aircraft!=aircraft)return null;
            // The cargo paid for this particular frame. Track it as supplied
            // in case it returns to base. Do not take a second frame from stock.
            player.NetworkAirframeInUse=new NuclearOption.OwnedAirframe(model,true);
            // WeaponManager.SpawnWeapons debits the initial fit on the host.
            // Offset just that debit once. Subsequent rearms are ordinary.
            float debit=before-player.Allocation;
            if(debit>0)player.AddAllocation(Mathf.Min(debit,aircraft.weaponManager.GetCurrentValue(true)));
            return aircraft;
        }
    }
}
