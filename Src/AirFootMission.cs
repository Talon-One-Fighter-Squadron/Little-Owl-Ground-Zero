using System;
using System.Collections.Generic;
using NuclearOption.SavedMission;
using UnityEngine;
using Q=UnityEngine.Quaternion;
using V=UnityEngine.Vector3;

namespace AH16N.Airborne {
    internal static partial class AirCargo {
        // Spawn the actual dismount as the named unit so the normal
        // AfterSpawn path links it to the mission and its native group.
        static bool FootSpawn(Spawner __instance,SavedUnit __0,ref Unit __1,ref bool __result){
            if(!(__0 is SavedVehicle row))return true;
            var spec=FootRoster.Find(row.type);
            if(spec==null)return true;
            __1=null;__result=false;
            if(!AirNetwork.Authority)return false;
            Register(Cabin.Ibis);
            if(!Ready||!Encyclopedia.Lookup.TryGetValue(Transport.GuardId,out var def)||!def||!def.unitPrefab){
                LittleOwl.Log.LogWarning("Missing infantry model for "+row.UniqueName);
                return false;
            }
            Flight.SetupFlight();
            var f=Flight.action;
            if(f.Placement(row)!=null)return false;
            var pos=row.globalPosition;var rot=row.rotation;
            __instance.ResolveSpawnPoint(row,ref pos,ref rot);
            var front=Person.Flat(rot*V.forward);
            rot=front.sqrMagnitude>.01f?Q.LookRotation(front):Q.identity;
            var side=FactionRegistry.HqFromName(row.faction);
            var layout=spec.Read(row);
            var places=FootDetail.Sites(pos.ToLocalPosition(),rot,layout);
            if(places==null){
                LittleOwl.Log.LogWarning("No dry, clear infantry position for "+row.UniqueName);
                return false;
            }
            var people=new Person[spec.size];
            try{
                for(int i=0;i<people.Length;i++){
                    var soldier=people[i]=new Person(FootRoster.Role(layout[i]),i,f.transform,FootRoster.Tube(layout[i]),
                        Deck.RoadId(),Rider.IsPala(row.faction));
                    if(!soldier.StandAt(__instance,def.unitPrefab,places[i],rot,side,i==0?row.UniqueName:null))
                        throw new InvalidOperationException("Dismount failed at slot "+(i+1));
                }
            }catch(Exception error){
                foreach(var s in people)s?.AbortPlacement();
                LittleOwl.Log.LogError("Could not place "+row.UniqueName+" "+error);
                return false;
            }
            int first=f.groups.Count;
            Flight.Assemble(people,null,null,side);
            f.RegisterPlacement(new FootDetail(row,people,rot*V.forward,first,f.groups.Count-first));
            f.activeGround=true;
            __1=people[0].body;
            __result=true;
            return false;
        }
        static bool FootKilled(SavedUnit __0,ref bool __result){
            if(!Flight.action||FootRoster.Find(__0?.type)==null)return true;
            var team=Flight.action.Placement(__0);
            __result=team!=null&&team.Survivor()==null;
            return false;
        }
        static bool FootLocation(SavedUnit __0,ref ObjectivePosition __1,ref bool __result){
            if(!Flight.action||FootRoster.Find(__0?.type)==null)return true;
            var p=Flight.action.Placement(__0)?.Survivor();
            __result=p!=null;
            __1=p==null?default:new ObjectivePosition(p.on&&p.on.plane?p.on.plane.GlobalPosition():
                p.van!=null&&p.van.mount?p.van.mount.GlobalPosition():p.rig.Root?p.rig.Root.position.ToGlobalPosition():p.boots,null);
            return false;
        }
    }

    internal sealed partial class Person {
        internal bool StandAt(Spawner spawner,GameObject guard,V ground,Q rotation,FactionHQ side,string name){
            facing=rotation;
            boots=meeting=groundContact=ground.ToGlobalPosition();
            state=State.Field;time=0;landings=1;relax=1;lastFoot=1;movedClear=true;
            Feet(boots.AsVector3(),facing,.126f,-.104f);
            rig.InWorld();
            rig.Place(ground+V.up*.797f,facing);
            bool save=Flight.creating;
            Flight.creating=true;
            try{
                body=spawner.SpawnContainer(guard,(ground+V.up*.645f).ToGlobalPosition(),facing,side,name);
            }finally{Flight.creating=save;}
            if(!BindFootBody())return false;
            Capture(side!=null);
            return true;
        }
        internal void AbortPlacement(){Retire();Dispose();}
    }

    internal sealed partial class Flight {
        Dictionary<string,FootDetail> missionFoot;
        bool footListening;
        internal FootDetail Placement(SavedUnit row){
            if(missionFoot!=null&&row!=null&&!string.IsNullOrEmpty(row.UniqueName)&&
               missionFoot.TryGetValue(row.UniqueName,out var detail))return detail;
            return null;
        }
        internal void RegisterPlacement(FootDetail d){
            if(missionFoot==null)missionFoot=new Dictionary<string,FootDetail>(StringComparer.Ordinal);
            missionFoot.Add(d.saved.UniqueName,d);
            RangeTargets.Prepare(d);
            if(!footListening&&d.conditional){
                MissionManager.onObjectiveStarted.AddListener(this,FootObjective);
                footListening=true;
            }
            d.Start(this);
        }
        void FootObjective(Objective obj){
            var key=obj?.SavedObjective?.UniqueName;
            if(string.IsNullOrEmpty(key))return;
            foreach(var item in missionFoot.Values)if(item.conditional)item.Activate(this,key);
        }
        void ReleaseFootOrders(){
            if(footListening)MissionManager.onObjectiveStarted.RemoveListener(this);
            footListening=false;missionFoot?.Clear();
        }
    }
    internal sealed partial class Team {
        internal FootDetail script;
        internal int routeIndex;
        internal bool guardPost;
        internal float spreadFactor=1;
    }
    internal sealed class FootDetail {
        internal readonly SavedVehicle saved;
        internal readonly Person[] roster;
        internal readonly V sector;
        readonly int first,length;
        internal readonly bool conditional;
        const string StartKey="Unit Spawn";
        internal FootDetail(SavedVehicle row,Person[] soldiers,V front,int start,int count){
            saved=row;roster=soldiers;sector=front;first=start;length=count;
            if(!row.holdPosition&&row.waypoints!=null)foreach(var w in row.waypoints)
                if(w!=null&&!string.IsNullOrEmpty(w.objective)&&w.objective!=StartKey){conditional=true;break;}
        }
        // A member can temporarily have no body when travelling in a vehicle.
        // Track the people, never the lifetime of a particular hitbox.
        internal Person Survivor(){
            foreach(var p in roster){
                if(p.state==State.Gone||p.health<=0)continue;
                if(!p.on&&p.state==State.Field&&p.body&&p.body.disabled)continue;
                return p;
            }
            return null;
        }
        internal void Start(Flight f){
            for(int i=0;i<length;i++){
                var team=f.groups[first+i];
                team.spreadFactor=Mathf.Clamp(1+(.7f-Mathf.Clamp01(saved.skill))*.72f,.75f,1.6f);
                team.BeginOrder(Instruction.Hold,null,default);
                team.guardPost=true;team.formed=true;team.script=this;team.routeIndex=-1;
                team.nextPlan=Time.time+(team.id%12)*.014f;
            }
            if(!saved.holdPosition)Activate(f,StartKey);
        }
        int Find(string key,int from){
            var path=saved.waypoints;
            if(path!=null)for(int i=from;i<path.Count;i++){
                var w=path[i];
                if(w!=null&&(string.IsNullOrEmpty(w.objective)?StartKey:w.objective)==key)return i;
            }
            return -1;
        }
        internal void Activate(Flight f,string key){
            int n=Find(key,0);
            if(n<0)return;
            for(int i=0;i<length;i++){
                var team=f.groups[first+i];
                if(team.script==this&&team.Released)Issue(team,n);
            }
        }
        internal void Reached(Team team){
            if(team.routeIndex<0)return;
            var w=saved.waypoints[team.routeIndex];
            int n=Find(string.IsNullOrEmpty(w.objective)?StartKey:w.objective,team.routeIndex+1);
            if(n<0)team.routeIndex=-1;
            else Issue(team,n);
        }
        void Issue(Team team,int n){
            var go=MissionOrder.Read(saved,n).Plan(team.faction,saved.waypoints[n].position);
            team.BeginOrder(Instruction.Advance,null,go);
            team.script=this;team.routeIndex=n;
        }

        // Resolve the whole formation before creating any game objects. Never
        // leave half a roster at sea, inside a wall, or stacked on one point.
        internal static V[] Sites(V center,Q yaw,string layout){
            int size=layout.Length;
            var slots=new V[size];
            for(int i=0;i<size;i++){
                bool mate=FootRoster.Helper(layout[i]);
                V at=mate?slots[i-1]+yaw*FootRoster.StationMate:center+yaw*FootRoster.Offset(i,layout);
                bool free=false;
                for(int j=0;j<=48&&!free;j++){
                    V probe=at;
                    if(j!=0){
                        float a=j*2.3999632f;
                        probe+=new V(Mathf.Cos(a),0,Mathf.Sin(a))*(1.15f*Mathf.Sqrt(j));
                    }
                    if(!Transport.Support(probe+V.up*2.15f,5.2f,out var floor,out _)){
                        if(!PathfindingAgent.RaycastTerrain(probe,out var terrain)||terrain.normal.y<.77f)continue;
                        floor=terrain.point;
                    }
                    if(floor.y<=Datum.LocalSeaY+.04f||!TerrainFit.Place(floor,.315f,1.72f))continue;
                    free=true;
                    for(int k=0;k<i;k++)
                        if((slots[k]-floor).sqrMagnitude<(mate&&k==i-1?.5625f:.7569f)){free=false;break;}
                    if(free)slots[i]=floor;
                }
                if(!free)return null;
            }
            return slots;
        }
    }
}
