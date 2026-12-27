using System;
using UnityEngine;

namespace AH16N {
    internal sealed partial class Transport {
        internal const string EmptyId="AH16N_EmptyBenches",EmptyName="Empty troop benches";
        internal static bool HasBenches(WeaponMount mount)=>mount&&(mount.jsonKey==Id||mount.jsonKey==EmptyId);
        bool emptyKit=>hp!=null&&hp.mount.WeaponMount&&hp.mount.WeaponMount.jsonKey==EmptyId;
    }
    public sealed partial class LittleOwl {
        // Awake reads the default strength from the shared seat prefab. Clear
        // this instance before the game computes payload and capture strength.
        static void EmptyPassengers(MountedTroops __instance,Aircraft __0,WeaponMount __2,ref float ___captureStrength){
            if(!__2||__2.jsonKey!=Transport.EmptyId||!IsBird(__0))return;
            ___captureStrength=0;
            __instance.ammo=0;
        }
    }
    internal static partial class Hydra {
        static WeaponMount benches;
        // Keep an independent saved-loadout key. Reuse the original rig and
        // station geometry without mutating the equipped squad or rescue kit.
        static void RegisterBenches(Encyclopedia book,HardpointSet cabin,WeaponMount kit){
            if(!kit||!kit.info||!kit.prefab||cabin?.weaponOptions==null)return;
            if(Encyclopedia.WeaponLookup.TryGetValue(Transport.EmptyId,out var old)&&old&&old!=benches)
                throw new InvalidOperationException("Duplicate empty bench mount");
            if(!benches){
                benches=UnityEngine.Object.Instantiate(kit);
                benches.name=benches.jsonKey=Transport.EmptyId;
                benches.mountName=Transport.EmptyName;
                benches.description="8 seats, no passengers. Land and stop. Select SQUAD and press Fire for nearby teams, or use INF > HELI to board selected teams.";
                benches.ammo=0;benches.mass=benches.emptyMass;
                benches.drag=benches.emptyDrag;benches.RCS=benches.emptyRCS;
            }
            if(!book.weaponMounts.Contains(benches))book.weaponMounts.Add(benches);
            Encyclopedia.WeaponLookup[Transport.EmptyId]=benches;
            INetworkDefinition mount=benches;
            int index=book.IndexLookup.IndexOf(mount);
            if(index<0){index=book.IndexLookup.Count;book.IndexLookup.Add(mount);}
            mount.LookupIndex=index;
            var options=cabin.weaponOptions;
            if(options.Contains(benches))return;
            int staffed=options.IndexOf(kit);
            if(staffed>=0)options.Insert(staffed+1,benches);
        }
    }
}
