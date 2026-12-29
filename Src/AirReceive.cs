using System;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;

namespace AH16N.Airborne {
    internal static partial class AirCargo {
        // Scoped to one Add call on one empty cargo mount. The ordinary cargo
        // purchase path always constructs the passengers ordered in the shop.
        static UnitCargo fittingEmpty;
        static readonly AccessTools.FieldRef<Weapon,WeaponStation> slotOf =
            AccessTools.FieldRefAccess<Weapon,WeaponStation>("weaponStation");
        static readonly System.Reflection.MethodInfo updateCargo =
            AccessTools.DeclaredMethod(typeof(UnitCargo),"UpdateAmmo");
        internal static UnitCargo BayOf(Aircraft a){
            var cabin=a?Cabin.Find(a):null;
            if(cabin==null||!a.weaponManager)return null;
            var sets=a.weaponManager.hardpointSets;
            if(sets==null||cabin.slot>=sets.Length)return null;
            var points=sets[cabin.slot].hardpoints;
            if(points==null||points.Count==0||points[0]==null)return null;
            var root=points[0].GetSpawnedPrefab();
            return root?root.GetComponent<UnitCargo>():null;
        }
        // Empty is a genuine native loadout choice. Leave every other
        // station untouched, including the pilot's current weapon.
        static WeaponMount FreeBay(Aircraft a,Cabin cabin){
            if(!a||cabin==null||!a.weaponManager)return null;
            var sets=a.weaponManager.hardpointSets;
            if(sets==null||sets.Length<=cabin.slot)return null;
            var set=sets[cabin.slot];
            if(set==null||set.mount.MountType!=MountType.Empty||set.hardpoints==null||set.hardpoints.Count!=1||
                Cabin.Find(new CargoLimits(set.dimensions,set.massLimit))!=cabin)return null;
            var point=set.hardpoints[0];
            if(point==null||!point.part||point.part.IsDetached()||!point.transform||point.GetSpawnedPrefab())return null;
            if(set.precludingHardpointSets!=null)foreach(var idx in set.precludingHardpointSets)
                if(idx<sets.Length&&sets[idx].mount.MountType!=MountType.Empty)return null;
            foreach(var other in sets){
                if(other==null||other.mount.MountType==MountType.Empty||other.precludingHardpointSets==null)continue;
                if(other.precludingHardpointSets.Contains((byte)cabin.slot))return null;
            }
            foreach(var option in set.weaponOptions)
                if(option&&option.Cargo&&option.prefab&&option.prefab.GetComponent<UnitCargo>()&&
                    WeaponChecker.MountAllowedHQ(option,a.NetworkHQ))return option;
            return null;
        }
        internal static int OpenAirSeats(Aircraft a,out bool stopped){
            if(AirNetwork.Client&&AirNetwork.RemoteSeats(a,out stopped,out int open))return open;
            stopped=a&&!a.disabled&&a.rb&&a.radarAlt<1.25f&&a.IsLanded()&&
                a.rb.linearVelocity.sqrMagnitude<2.56f&&a.transform.up.y>.972f;
            if(!stopped)return 0;
            if(a.TryGetComponent<Transport>(out var t)&&t.squad){
                stopped=t.ReadyToLoad;
                return stopped?t.squad.OpenBench():0;
            }
            var cabin=Cabin.Find(a);
            if(cabin==null)return 0;
            var bay=BayOf(a);
            if(!bay)return FreeBay(a,cabin)?cabin.Limit:0;
            if(Occupied(bay))return 0;
            if(Deck.Find(bay,out var d))return d.CanReceive?d.PickupRoom:0;
            return bay.currentMass<=.01f&&physical(bay).Count==0&&bay.GetCargoDefinitions().Count==0?cabin.Limit:0;
        }
        internal static bool MayBoard(Team group,Aircraft a,out UnitCargo bay,out Deck deck){
            deck=null;bay=null;
            if(!Ready||!Flight.action||group==null||!group.Released||!a||a.disabled||
                !a.networked||!a.rb||group.faction!=a.NetworkHQ||a.radarAlt>=1.25f||!a.IsLanded()||
                a.rb.linearVelocity.sqrMagnitude>=2.56f||a.transform.up.y<=.972f)return false;
            if(a.TryGetComponent<Transport>(out var bird)&&bird.squad){
                deck=bird.squad;
                return deck.SeatCheck(group,out _,out _);
            }
            bay=BayOf(a);
            var cabin=Cabin.Find(a);
            if(bay){
                if(Occupied(bay))return false;
                if(Deck.Find(bay,out deck))return deck.SeatCheck(group,out _,out _);
                if(bay.GetCargoDefinitions().Count!=0||physical(bay).Count!=0||bay.currentMass>.01f)return false;
                if(cabin!=Cabin.Find(bay.CargoLimits))return false;
            }else if(!FreeBay(a,cabin))return false;
            // Do not fit an empty cabin just to discover all usable seats
            // are being held for a walker or this file cannot be separated.
            if(group.Booking(cabin.Limit-PassengerSeats.Held(a))==0)return false;
            var doors=a.weaponManager.hardpointSets[cabin.slot].hardpoints[0].bayDoors;
            if(doors==null||!Array.Exists(doors,d=>d is CargoRamp r&&r&&r.gameObject.activeInHierarchy))return false;
            foreach(var s in group.members){
                if(s==null||s.state==State.Gone)continue;
                if(!s.AbleToBoard(a,cabin))return false;
            }
            return true;
        }
        // Automatic onward movement keeps a team intact. A player can
        // accept a partial lift after seeing the vacancy on the order panel.
        internal static bool CollectComplete(Team group,Aircraft a){
            if(!MayBoard(group,a,out var bay,out var rack))return false;
            int need=rack?rack.TicketsNeeded(group):group.LiveSeats();
            if(AirRoom(a,rack)-PassengerSeats.Held(a)<need)return false;
            return LoadChosen(group,a,bay,rack);
        }
        internal static bool Collect(Team group,Aircraft a){
            if(!MayBoard(group,a,out var bay,out var d))return false;
            return LoadChosen(group,a,bay,d);
        }
        static bool LoadChosen(Team group,Aircraft a,UnitCargo bay,Deck d,bool announce=true){
            if(!d&&!PrepareEmpty(a,bay,out d))return false;
            bool accepted=group.Send(Instruction.Recall,d,default);
            if(accepted&&announce)d.Notify("Pickup · "+d.reserved+" inbound");
            return accepted;
        }
        internal static bool PrepareEmpty(Aircraft a,UnitCargo bay,out Deck d){
                d=null;
                if(fittingEmpty||updateCargo==null)return false;
                var cabin=Cabin.Find(a);
                if(cabin==null||bay&&(bay.currentMass>.01f||physical(bay).Count!=0||bay.GetCargoDefinitions().Count!=0))return false;
                Register(cabin);
                var fit=At(cabin,cabin.Limit,Detail.Mixed);
                if(fit==null)return false;
                if(!bay){
                    var mount=FreeBay(a,cabin);
                    if(!mount)return false;
                    var set=a.weaponManager.hardpointSets[cabin.slot];
                    set.SpawnMounts(a,Loadout.Mount.FromWeaponMountSafe(mount));
                    bay=BayOf(a);
                    if(!bay)return false;
                }
                fittingEmpty=bay;
                try{
                    if(!bay.TryAddUnit(fit.definition))return false;
                }finally{fittingEmpty=null;}
                if(!Deck.Find(bay,out d)||!d.recoveryRig){
                    bay.Clear(false);return false;
                }
                updateCargo.Invoke(bay,null);
                slotOf(bay)?.AccountAmmo();
                return true;
        }
    }
    internal sealed partial class Person {
        internal bool AbleToBoard(Aircraft a,Cabin cabin){
            if(on||state!=State.Field||!body||body.disabled||collect!=null||!FieldMedical.Ready(this)||
                (point-a.transform.position).sqrMagnitude>450*450&&(team==null||!team.HomeLift(a)))return false;
            // The folded wheeled carriage doesn't clear the narrow Ibis aisle.
            if(cabin==Cabin.Ibis&&(role==Job.Cannon||role==Job.Loader)&&crew!=null&&crew.cart&&crew.Live)return false;
            return true;
        }
    }
}
