using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;
using static AH16N.Airborne.Person;

namespace AH16N.Airborne {
    internal sealed partial class Flight {
        // These orders are kept outside the native HUD and target list.
        // Occupied carriers are always commanded through their passengers.
        internal bool AvailableCar(GroundVehicle v,FactionHQ side){
            if(!v||v.disabled||!v.isActiveAndEnabled||!v.definition||!v.rb||!v.IsServer&&!AirNetwork.Client||
                v.NetworkHQ!=side||!v.UnitCommand&&!AirNetwork.Client||v.IsSlung()||Incoming(v)!=null)return false;
            if(AirNetwork.Client&&v.NetId!=0)foreach(var t in groups)
                if(t.remoteCar==v.NetId&&ConsolePage.Alive(t))return false;
            foreach(var t in trucks)if(t.mount==v)return false;
            return true;
        }
        struct Dispatch {
            internal GroundVehicle car;
            internal FactionHQ owner;
            internal GlobalPosition destination;
            internal float stamp;
            internal bool park,defend;
        }
        readonly List<Dispatch> directions=new List<Dispatch>(8);
        internal readonly Dictionary<GroundVehicle,Unit> marked=new Dictionary<GroundVehicle,Unit>(8);
        static bool HasTurret(GroundVehicle car){
            foreach(var station in car.weaponStations){
                if(station==null||station.Turrets==null||station.Ammo<=0)continue;
                // The stock turret turns off Update while waiting for a scan.
                // Its target detector still runs during that idle period.
                foreach(var turret in station.Turrets)if(turret&&turret.gameObject.activeInHierarchy)return true;
            }
            return false;
        }
        internal bool DirectVehicle(GroundVehicle car,FactionHQ side,Goal plan,int index,bool mission=false){
            if(!AvailableCar(car,side)||!AirCargo.Ready||!mission&&(!GameManager.GetLocalHQ(out var local)||local!=side))return false;
            bool focus=plan.priority,park=focus||plan.task==Directive.Hold;
            if(focus&&(!plan.target||plan.target.disabled||plan.target.NetworkHQ==side||!HasTurret(car)))return false;
            var driver=Truck.DriverOf(car);
            if(driver==null||driver.IsOnBridge())return false;
            if(park)car.SetHoldPosition(true,true);
            else{
                if(!plan.field&&!plan.fixedPoint)return false;
                V from=car.transform.position;
                var aim=plan.At;
                var heading=Flat(aim-from).normalized;
                // Stagger destinations. Never issue one shared collision point.
                if(index>0){
                    int lane=(index+1)/2;
                    aim+=new V(heading.z,0,-heading.x)*((index%2==1?1:-1)*((lane-1)%4+1)*11.5f)
                       -heading*(((lane-1)/4)*15);
                }
                float zone=plan.field&&plan.field.SavedAirbase!=null?plan.field.SavedAirbase.CaptureRange:0;
                float radius=plan.target?56:zone>1?Min(zone*.63f,60):7;
                if(!routes.Approach(from,aim,radius,zone,out var to,out bool onFoot)||onFoot)return false;
                car.UnitCommand.SetDestination(to.ToGlobalPosition(),!mission);
                if(car.GetHoldPosition()||Flat(to-car.GetDestination().ToLocalPosition()).sqrMagnitude>90*90)return false;
            }
            for(int i=directions.Count-1;i>=0;i--)if(directions[i].car==car)directions.RemoveAt(i);
            marked.Remove(car);
            if(plan.target&&HasTurret(car))marked[car]=plan.target;
            if(!park||marked.ContainsKey(car))directions.Add(new Dispatch{
                car=car,owner=side,destination=car.GetDestination(),stamp=car.UnitCommand.GetCommandCached().time,
                park=park,defend=plan.task==Directive.Defend});
            return true;
        }
        void CheckDirections(float now){
            for(int i=directions.Count-1;i>=0;i--){
                var d=directions[i];
                var v=d.car;
                bool active=AvailableCar(v,d.owner)&&v.GetHoldPosition()==d.park&&
                    v.UnitCommand.GetCommandCached().time==d.stamp&&
                    (d.park||Flat(v.GetDestination()-d.destination).sqrMagnitude<1);
                if(active&&marked.TryGetValue(v,out var enemy)&&
                   (!enemy||enemy.disabled||!enemy.isActiveAndEnabled||!enemy.NetworkHQ||
                    enemy.NetworkHQ==d.owner||d.owner.GetTrackingData(enemy.persistentID)==null)){
                    marked.Remove(v);
                    if(d.park)active=false;
                }
                if(active&&d.defend&&Flat(v.GlobalPosition()-d.destination).sqrMagnitude<10*10&&
                   v.rb.linearVelocity.sqrMagnitude<10){
                    v.SetHoldPosition(true,true);active=false;
                }
                if(!active){marked.Remove(v);directions.RemoveAt(i);continue;}
                if(!d.park)Yield(v,now);
            }
        }
    }

    internal static partial class AirCargo {
        // Reweight one already-detected candidate on an explicitly tasked
        // ground vehicle. The native cone, scan, ammunition, target scoring
        // and weapon checks still run. Never insert candidates or force fire.
        static void FocusBefore(Turret __instance,Unit __0,ref float __1,out float __state){
            __state=-1;
            var f=Flight.action;
            if(ReferenceEquals(f,null)||f.marked.Count==0&&f.screens.Count==0||!(__instance.GetAttachedUnit() is GroundVehicle v)||
               !f.marked.TryGetValue(v,out var goal)&&!f.screens.TryGetValue(v,out goal)||!ReferenceEquals(goal,__0)||!goal||goal.disabled||
               goal.NetworkHQ==v.NetworkHQ||!AirCargo.Ready)return;
            __state=__1;
            __1*=.0625f;
        }
        static void FocusAfter(ref float __1,float __state){
            if(__state>=0)__1=Max(__state,__1*16f);
        }
    }
}
