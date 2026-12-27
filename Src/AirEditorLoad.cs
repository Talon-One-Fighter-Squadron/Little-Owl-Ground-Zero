using System;
using System.Collections.Generic;
using NuclearOption.MissionEditorScripts;
using NuclearOption.SavedMission;
using UnityEngine;

namespace AH16N.Airborne {
    // The editor only writes mission data. No live pawns, weapons, AI or map
    // contacts are created here. Ordinary cargo remains in its native store.
    internal sealed class EditorLoad {
        internal const string roadPrefix="LB_Infantry_";
        internal readonly SavedUnit unit;
        internal readonly Cabin cabin;
        internal readonly MotorLayout layout;
        internal readonly bool owl;
        internal int count,kit=3,slot=-1;
        internal bool blocked;
        internal readonly List<int> conflicts=new List<int>();
        internal readonly List<string> names=new List<string>();
        internal UnitStorage bay;
        internal static bool RoadEntry(UnitCount c)=>c!=null&&c.UnitType!=null&&c.UnitType.StartsWith(roadPrefix,StringComparison.Ordinal);
        internal static int RoadSeats(SavedVehicle row,MotorLayout layout,out int kit){
            kit=3;
            if(row?.inventory?.StoredList==null||layout==null)return 0;
            foreach(var line in row.inventory.StoredList)if(RoadEntry(line)){
                if(!int.TryParse(line.UnitType.Substring(roadPrefix.Length),out kit)||kit<0||kit>5)return 0;
                int n=line.Count;
                return (n==layout.count||n==4&&layout.count==8)?n:0;
            }
            return 0;
        }
        internal static EditorLoad Read(SavedUnit item){
            if(item==null||!item.Unit)return null;
            if(item is SavedVehicle road&&item.Unit is GroundVehicle&&MotorLayout.Match(item.type)!=null)
                return new EditorLoad(road,MotorLayout.Match(item.type));
            if(item is SavedShip&&item.type==Cabin.Shore.key&&item.Unit.TryGetComponent<UnitStorage>(out var store))
                return new EditorLoad(item,store);
            if(item is SavedAircraft air&&item.Unit is Aircraft a&&a.weaponManager){
                var c=Cabin.Find(item.type);
                if(c==null&&item.type!="AH16N_LittleOwl")return null;
                var load=new EditorLoad(air,a,c);
                if(load.slot>=0)return load;
            }
            return null;
        }
        EditorLoad(SavedVehicle road,MotorLayout carrier){
            unit=road;layout=carrier;count=RoadSeats(road,carrier,out kit);
        }
        EditorLoad(SavedUnit item,UnitStorage storage){
            unit=item;bay=storage;cabin=Cabin.Shore;
            AirCargo.Register(cabin);
            if(item.inventory?.StoredList!=null)foreach(var entry in item.inventory.StoredList){
                if(entry==null||entry.Count<=0||MissionOrder.Tagged(entry))continue;
                var p=AirCargo.Get(entry.UnitType);
                if(p!=null&&p.cabin==cabin)count+=p.count*entry.Count;
            }
        }
        EditorLoad(SavedAircraft air,Aircraft plane,Cabin hold){
            unit=air;cabin=hold;owl=hold==null;
            if(!owl)AirCargo.Register(hold);
            var sets=plane.weaponManager.hardpointSets;
            var mounts=air.savedLoadout?.Selected;
            if(mounts==null)return;
            for(int i=0;i<sets.Length&&i<mounts.Count;i++){
                if(!owl&&i!=hold.slot)continue;
                if(!sets[i].weaponOptions.Exists(v=>v&&(owl?v.jsonKey==Transport.Id:v.Cargo)))continue;
                slot=i;
                // Resolve precisely the stations the game declares mutually
                // exclusive. Never discard a freight load to fit a squad.
                for(int j=0;j<mounts.Count&&j<sets.Length;j++){
                    if(i!=j&&!sets[i].precludingHardpointSets.Contains((byte)j)&&!sets[j].precludingHardpointSets.Contains((byte)i))continue;
                    if(mounts[j] is SavedWeaponMount w&&!string.IsNullOrEmpty(w.Key)&&(!owl||w.Key!=Transport.Id)){
                        var previous=sets[j].weaponOptions.Find(x=>x&&x.jsonKey==w.Key);
                        conflicts.Add(j);names.Add(previous?previous.mountName:sets[j].name);
                    }else if(mounts[j] is SavedCargoMount&&i!=j)blocked=true;
                }
                var saved=mounts[i];
                if(owl){
                    if(saved is SavedWeaponMount squad&&squad.Key==Transport.Id)count=8;
                    else if(!(saved is SavedEmptyMount)&&!(saved is SavedWeaponMount))blocked=true;
                }else if(saved is SavedCargoMount m){
                    foreach(string name in m.Cargo){
                        var p=AirCargo.Get(name);
                        if(p!=null&&p.cabin==hold)count=p.count;
                        else if(!Encyclopedia.Lookup.TryGetValue(name,out var def)||!def)blocked=true;
                    }
                }else if(!(saved is SavedEmptyMount)&&!(saved is SavedWeaponMount))blocked=true;
                return;
            }
        }
        // Only ground vehicles use the seat-only inventory. Aircraft and
        // landing craft keep their native cargo manifests as the source of truth.
        internal bool AllowsRoad(int seats,int option)=>layout!=null&&option>=0&&option<6&&
            (seats==0||seats==layout.count||seats==4&&layout.count==8);
        internal void SetRoad(int seats,int option){
            if(!AllowsRoad(seats,option))return;
            if(unit.inventory==null)unit.inventory=new SavedInventory();
            var rows=unit.inventory.StoredList??(unit.inventory.StoredList=new List<UnitCount>());
            rows.RemoveAll(RoadEntry);
            if(seats>0)rows.Add(new UnitCount(roadPrefix+option,seats));
            if(rows.Count==0)unit.inventory=null;
        }
    }
}
