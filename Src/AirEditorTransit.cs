using System.Collections;
using NuclearOption.SavedMission;
using UnityEngine;
using V=UnityEngine.Vector3;

namespace AH16N.Airborne {
    internal static partial class AirCargo {
        // The stock AI tests for vehicle definitions on custom cargo racks.
        // Classify our manifests as troops only on saved AI helicopters.
        static bool CabinMission(Aircraft ___aircraft,ref WeaponStation ___cargoWeaponStation,
                                 ref AIHeloTransportState.TransportMode ___transportMode){
            var a=___aircraft;
            // A map call can begin with an empty bay. Use the native flight
            // controller while the assigned pilot owns its destination.
            if(a&&a.TryGetComponent<SortiePilot>(out var task)&&task.MapFlying){
                ___transportMode=AIHeloTransportState.TransportMode.Troops;
                return false;
            }
            if(!Ready||!a||a.Player!=null||!a.IsServer||!(a.SavedUnit is SavedAircraft))return true;
            foreach(var ws in a.weaponStations){
                if(!ws.Cargo||ws.Ammo<=0)continue;
                foreach(var tool in ws.Weapons){
                    if(!(tool is UnitCargo bay)||!Deck.Find(bay,out var d)||!d.live||d.aboard==0||
                       d.cabin!=Cabin.Ibis&&d.cabin!=Cabin.Tarantula)continue;
                    ___cargoWeaponStation=ws;
                    ___transportMode=AIHeloTransportState.TransportMode.Troops;
                    a.weaponManager.currentWeaponStation=ws;
                    return false;
                }
            }
            return true;
        }
        static bool CabinArrival(Aircraft ___aircraft,Pilot ___pilot,WeaponStation ___cargoWeaponStation,
                                 AIHeloTransportState.TransportMode ___transportMode,GlobalPosition ___transportPosition){
            if(AssignedPilot(___aircraft,___pilot))return false;
            if(___transportMode!=AIHeloTransportState.TransportMode.Troops||!Ready||!___aircraft||
               ___aircraft.disabled||___aircraft.Player!=null||!___aircraft.IsServer||!(___aircraft.SavedUnit is SavedAircraft)||
               ___cargoWeaponStation==null||!___cargoWeaponStation.Cargo)return true;
            foreach(var tool in ___cargoWeaponStation.Weapons){
                if(!(tool is UnitCargo bay)||!Deck.Find(bay,out var d)||!d.live||d.plane!=___aircraft)continue;
                if(d.inTransit>0||d.queued>0||d.PassengerBlocked)return false;
                if(d.aboard<=0){
                    if(!NextFreight(bay)&&!Occupied(bay))___pilot.SwitchState(___pilot.AIHeloTakeoffState);
                    return false;
                }
                if(d.Grounded&&___aircraft.rb.linearVelocity.sqrMagnitude<2.56f&&
                    (___transportPosition-___aircraft.GlobalPosition()).sqrMagnitude<180*180){
                    d.AutomaticDrop();return false;
                }
            }
            return true;
        }
        // The stock game has no passenger inventory on these ground vehicles.
        // Only marked single-player mission units incur any work after spawn.
        static void EditorCar(SavedVehicle __0,GroundVehicle __1,bool __result){
            if(!__result||!__1||__0?.inventory?.StoredList==null||GameManager.gameState==GameState.Editor)return;
            int n=EditorLoad.RoadSeats(__0,MotorLayout.Match(__0.type),out int kit);
            bool custom=AirNetwork.Authority&&MissionOrder.HasRoute(__0);
            if((n==0&&!custom)||__1.GetComponent<EditorDispatch>())return;
            var item=__1.gameObject.AddComponent<EditorDispatch>();
            item.car=__1;item.seats=n;item.kit=kit;
            item.auto=!__0.holdPosition&&!(__0.waypoints?.Count>0);
            if(custom)item.InitializeRoute(__0);
        }
        static bool SavedRoadOrders(GroundVehicle __instance,SavedVehicle __0){
            // A stock waypoint would immediately race a scripted pickup,
            // clear Hold, or issue the last of several waypoints first.
            return !AirNetwork.Authority||__0?.inventory==null||
                !__instance.GetComponent<EditorDispatch>()||!MissionOrder.HasRoute(__0);
        }
        static void EditorShip(SavedShip __0,Ship __1,bool __result){
            if(!__result||!__1||__0?.type!=Cabin.Shore.key||GameManager.gameState==GameState.Editor||
               !HasParty(__0.inventory?.StoredList)||__1.GetComponent<EditorDispatch>())return;
            Register(Cabin.Shore);
            var item=__1.gameObject.AddComponent<EditorDispatch>();
            item.boat=__1;item.auto=!__0.holdPosition&&!(__0.waypoints?.Count>0);
        }
    }
    // One-shot, staggered startup. There is no Update or persistent AI
    // component on either the vehicle or the saved mission object.
    internal sealed partial class EditorDispatch:MonoBehaviour {
        internal GroundVehicle car;
        internal Ship boat;
        internal bool auto;
        internal int seats,kit;
        UnitCommand Orders=>car?car.UnitCommand:boat.UnitCommand;
        IEnumerator Start(){
            try{
                int delay=7+(GetInstanceID()&7);
                while(delay-->0)yield return null;
                Unit unit=car?(Unit)car:boat;
                if(!unit||unit.disabled||!unit.IsServer||!AirNetwork.Authority)yield break;
                for(int k=0;k<240&&unit&&(!unit.NetworkHQ||!Orders||!unit.rb);k++)yield return null;
                if(!unit||unit.disabled||!unit.NetworkHQ||!Orders||!unit.rb)yield break;
                if(boat){
                    if(!auto||boat.holdPosition||!boat.LocalSim)yield break;
                    var bay=boat.GetComponentInChildren<UnitStorage>();
                    if(!bay||!AirCargo.HasParty(bay.GetStoredList()))yield break;
                    Direct(null,unit);yield break;
                }
                AirCargo.Register(Cabin.Ibis);
                if(seats==0){StartRoute(null);yield break;}
                var plan=AirCargo.At(Cabin.Ibis,Mathf.Max(4,seats),(Detail)(kit%3),kit>=3);
                if(plan==null||!AirCargo.Ready||!Truck.CanOffer(car))yield break;
                if(Flight.action)foreach(var existing in Flight.action.trucks)if(existing.mount==car)yield break;
                Truck wagon=new Truck(car);
                if(!wagon.LoadRoster(plan,seats))yield break;
                if(roadOrders!=null){StartRoute(wagon);yield break;}
                if(!auto&&!car.enabled&&car.SavedUnit==null)wagon.WatchLanding();
                if(!auto||car.GetHoldPosition())yield break;
                Direct(wagon,unit);
            }finally{if(!kept)Destroy(this);}
        }
        void Direct(Truck vehicle,Unit unit){
            var order=Orders.GetCommandCached();
            if(order.FromPlayer||order.isUnitGroupCommand||!unit.NetworkHQ.faction)return;
            V at=unit.transform.position;
            if(vehicle!=null){
                var closest=Flight.action.routes.NextObjective(at,unit.NetworkHQ);
                if(closest&&vehicle.AutoOrder(closest))return;
            }
            // If a land destination cannot be driven to, test the next closest
            // one. A landing craft uses the stock sea lane and beach navigator.
            var bases=FactionRegistry.airbaseLookup;
            if(bases==null)return;
            float previous=-1;
            for(int pass=0;pass<bases.Count;pass++){
                float best=float.PositiveInfinity;
                Airbase field=null;
                foreach(var kv in bases){
                    var b=kv.Value;
                    if(!b||b.AttachedAirbase||!b.center||b.disabled||b.SavedAirbase==null||!b.SavedAirbase.Capturable||
                       !b.capture||!b.CurrentHQ||b.CurrentHQ==unit.NetworkHQ||!b.CurrentHQ.faction||
                       FactionHelper.EmptyOrNoFactionOrNeutral(b.CurrentHQ.faction.factionName))continue;
                    var line=b.center.position-at;line.y=0;
                    float d=line.sqrMagnitude;
                    if(d<=previous||d>=best)continue;
                    field=b;best=d;
                }
                if(!field)return;
                previous=best;
                if(vehicle!=null){
                    if(vehicle.AutoOrder(field))return;
                }else{
                    var end=field.center.position.ToGlobalPosition();
                    var lanes=LevelInfo.i?.seaLanes;
                    if(lanes==null||!lanes.TryGetNearestPoint(end,out var landing,out _,out _)||
                       (landing-end).sqrMagnitude>4200f*4200f)continue;
                    Orders.SetDestination(end,true);return;
                }
            }
        }
    }

    internal sealed partial class Truck {
        internal bool MissionDrive(Goal plan)=>Command(row[0],plan);
        internal bool AutoOrder(Airbase b)=>Command(row[0],new Goal{field=b,marker=b.center.position.ToGlobalPosition(),
            task=Directive.Attack,contested=true});
        internal bool LoadRoster(Manifest plan,int n){
            Flight.SetupFlight();
            var f=Flight.action;
            var passengers=new Person[n];
            bool completed=false;
            try{
                for(int i=0;i<n;i++){
                    // A two-place cab uses the two independent specialists,
                    // never one half of a crew-served weapon.
                    int j=i;
                    if(n==2){
                        if(plan.armed)j=System.Array.IndexOf(plan.tubes,i==0?TubeRole.Javelin:TubeRole.Stinger);
                        else j=i==0?0:2;
                        if(j<0)j=i;
                    }
                    var p=passengers[i]=new Person(plan.roles[j],j,f.transform,plan.tubes[j],Deck.RoadId(),Rider.IsPala(mount));
                    p.rig.InWorld();
                    if(!p.Claim(mount,root.position+V.up))return false;
                }
                Flight.Assemble(passengers,null,mount);
                FitRails();
                for(int i=0;i<n;i++){
                    var p=passengers[i];var g=p.team;int r=i/4;
                    if(i%4==0){
                        row[r]=g;g.truck=this;g.bench=r;g.order=Instruction.Ride;
                    }
                    p.LoadSeat(this,Tray?i%4:i);
                }
                f.trucks.Add(this);f.NoticeHull(mount);
                completed=true;
                return true;
            }finally{
                if(!completed){
                    Reset();
                    foreach(var p in passengers)if(p!=null)p.RollBackSeat();
                }
            }
        }
    }
    internal sealed partial class Person {
        internal void LoadSeat(Truck carrier,int index){
            van=carrier;bedSide=team.bench;baySeat=index;arrange=checkQueue=-1;ResetLane();
            state=State.Road;roadRelease=Time.time+.42f;
            if(lookout)lookout.activated=false;
            carrier.Contact(this,true);RideAlong(Time.time);
        }
        internal void RollBackSeat(){Retire();Dispose();}
    }
    internal sealed partial class Deck {
        internal void AutomaticDrop(){
            // The pilot can pulse Fire while opening the ramp. A second
            // signal must not toggle pause on a running deployment.
            if(queued>0||inTransit>0||stopped||order!=Instruction.Dispatch)return;
            Command();
            if(queued>0){queued=DispatchCount;allRequested=true;}
        }
    }
}
