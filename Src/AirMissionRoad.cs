using System.Collections;
using NuclearOption.SavedMission;
using UnityEngine;
using V=UnityEngine.Vector3;

namespace AH16N.Airborne {
    // Only vehicles with authored actions get a route. Stock missions and
    // waypoints stay entirely with the native driver.
    internal sealed partial class EditorDispatch {
        const string OnSpawn="Unit Spawn";
        SavedVehicle roadOrders;
        Truck loaded;
        FactionHQ owner;
        int step=-1;
        bool kept,listening;
        internal void InitializeRoute(SavedVehicle saved){
            roadOrders=saved;
            if(saved.holdPosition)return;
            for(int i=0;i<saved.waypoints.Count;i++){
                var w=saved.waypoints[i];
                if(w==null)continue;
                if(string.IsNullOrEmpty(w.objective)||w.objective==OnSpawn){
                    if(step<0)step=i;
                }else listening=true;
            }
            if(listening)MissionManager.onObjectiveStarted.AddListener(this,StartStage);
        }
        void OnDestroy(){
            if(listening)MissionManager.onObjectiveStarted.RemoveListener(this);
        }
        bool Available(){
            if(!car||car.disabled||!car.UnitCommand||!car.IsServer||car.NetworkHQ!=owner||car.GetHoldOrderedByPlayer())return false;
            var command=car.UnitCommand.GetCommandCached();
            return !command.FromPlayer&&!command.isUnitGroupCommand;
        }
        void StartStage(Objective obj){
            var key=obj?.SavedObjective?.UniqueName;
            if(string.IsNullOrEmpty(key))return;
            for(int i=0;i<roadOrders.waypoints.Count;i++)if(roadOrders.waypoints[i]?.objective==key){
                step=i;
                if(kept){
                    StopAllCoroutines();
                    if(!Available())Destroy(this);
                    else StartCoroutine(RoadLegs());
                }
                return;
            }
        }
        void StartRoute(Truck wagon){
            if(!car||roadOrders==null)return;
            owner=car.NetworkHQ;loaded=wagon;
            if(!Available())return;
            if(roadOrders.holdPosition||step<0){
                car.SetHoldPosition(true);
                kept=listening;
                return;
            }
            kept=true;
            StartCoroutine(RoadLegs());
        }
        IEnumerator RoadLegs(){
            var route=roadOrders.waypoints;
            var pause=new WaitForSeconds(.32f);
            while(step>=0&&step<route.Count&&Available()){
                int next=-1;
                var w=route[step];
                for(int i=step+1;i<route.Count;i++)if(route[i]!=null&&route[i].objective==w.objective){next=i;break;}
                var choice=MissionOrder.Read(roadOrders,step);
                var plan=choice.Plan(owner,w.position);
                if(next<0&&loaded!=null&&loaded.boarded>0){
                    if(!loaded.MissionDrive(plan))
                        LittleOwl.Log.LogWarning("No safe dismount route for "+roadOrders.UniqueName);
                    break;
                }
                Flight.SetupFlight();
                var game=Flight.action;
                // Intermediate points retain the passengers. Final orders
                // hand control to the same arrival logic used on the map.
                if(next>=0||!game.DirectVehicle(car,owner,plan,0,true)){
                    car.UnitCommand.SetDestination(plan.marker,false);
                    if(plan.target)game.marked[car]=plan.target;
                }
                if(next<0)break;
                var destination=car.GetDestination();
                var stamp=car.UnitCommand.GetCommandCached().time;
                float limit=Time.time+Mathf.Max(120,Person.Flat(destination-car.GlobalPosition()).magnitude*.65f);
                while(Available()&&Time.time<limit&&car.UnitCommand.GetCommandCached().time==stamp&&
                      Person.Flat(destination-car.GlobalPosition()).sqrMagnitude>100)yield return pause;
                if(!Available()||Time.time>=limit||car.UnitCommand.GetCommandCached().time!=stamp)break;
                step=next;
            }
            if(!listening||!car||car.disabled){kept=false;Destroy(this);}
        }
    }
}
