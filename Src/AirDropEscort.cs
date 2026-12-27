using System.Collections.Generic;
using HarmonyLib;
using NuclearOption.Networking;
using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;
using static AH16N.Airborne.Person;

namespace AH16N.Airborne {
    // Bind at the actual release, never by proximity, vehicle type alone or a
    // scan of the map. No change to stock cargo, ownership, guns or damage.
    internal static partial class AirCargo {
        static void ChuteVehicle(GroundVehicle __instance,Unit __0)=>LinkVehicle(__instance,__0,false);
        static void RampVehicle(GroundVehicle __instance,Unit __0)=>LinkVehicle(__instance,__0,true);
        static void LinkVehicle(GroundVehicle car,Unit source,bool ramp){
            if(!Ready||!Flight.action||!(source is Aircraft plane)||!DropEscort.Armed(car))return;
            var deck=Deck.Releasing(plane,car);
            if(deck&&!deck.mapBoarding)deck.AttachEscort(car,ramp);
        }
        internal static bool Releasing(UnitCargo bay,GroundVehicle car){
            var load=rolling(bay);
            return load&&load.GetDefinition()==car.definition;
        }
    }
    internal sealed partial class Deck {
        int droppedCars;
        internal static Deck Releasing(Aircraft carrier,GroundVehicle car){
            for(int j=active.Count-1;j>=0;j--){
                var d=active[j];
                if(d&&d.live&&!d.disposed&&d.plane==carrier&&d.aboard>0&&d.bay&&
                   AirCargo.Releasing(d.bay,car))return d;
            }
            return null;
        }
        internal void AttachEscort(GroundVehicle car,bool ramp){
            var f=Flight.action;
            foreach(var e in f.escorts)if(e.vehicle==car)return;
            var escort=new DropEscort(car,ramp,droppedCars++);
            foreach(var p in seats)if(p!=null&&p.on==this)escort.Include(p.team);
            escort.Register(f);
        }
    }
    internal sealed partial class ShoreParty {
        static readonly AccessTools.FieldRef<UnitStorage,Unit> lastLoad=
            AccessTools.FieldRefAccess<UnitStorage,Unit>("lastDeployedUnit");
        Unit previousCargo;
        List<DropEscort> beachEscorts;
        void BeginEscortWatch(){
            previousCargo=mixed?lastLoad(bay):null;
            beachEscorts=null;
        }
        void ObserveUnload(){
            var u=lastLoad(bay);
            if(ReferenceEquals(previousCargo,u)){
                if(beachEscorts!=null&&!AirCargo.Busy(bay)){
                    for(int i=0;i<beachEscorts.Count;i++)beachEscorts[i].Stage();
                }
                return;
            }
            previousCargo=u;
            if(!(u is GroundVehicle car)||!DropEscort.Armed(car)||car.NetworkHQ!=ship.NetworkHQ)return;
            if(beachEscorts==null)beachEscorts=new List<DropEscort>(2);
            beachEscorts.Add(new DropEscort(car,false,beachEscorts.Count));
        }
        void AssignEscorts(){
            if(beachEscorts==null)return;
            foreach(var e in beachEscorts){
                foreach(var d in ranks)e.Include(d.seats[0].team);
                e.Register(Flight.action);
            }
            beachEscorts=null;
        }
    }
    internal sealed partial class Flight {
        internal readonly List<DropEscort> escorts=new List<DropEscort>(2);
        internal readonly Dictionary<GroundVehicle,Unit> screens=new Dictionary<GroundVehicle,Unit>(2);
        void EscortTick(float now){
            for(int k=escorts.Count-1;k>=0;k--)
                if(!escorts[k].Step(this,now)){
                    screens.Remove(escorts[k].vehicle);
                    escorts.RemoveAt(k);
                }
        }
    }
    internal sealed class DropEscort {
        internal readonly GroundVehicle vehicle;
        readonly FactionHQ side;
        readonly Player owner;
        readonly List<Team> teams=new List<Team>(4);
        readonly int index;
        readonly PathfindingAgent driver;
        bool waitingRampHold,driving,assigned;
        float next,planAt,stale,deadline,lastCommand,lastTravel;
        GlobalPosition destination,plannedCenter;
        Team lead;
        internal bool Driving=>driving;
        internal float Cruise {get;private set;}=31f;
        internal static bool Armed(GroundVehicle v){
            if(!v||v.disabled||!v.IsServer||!v.definition||!v.NetworkHQ||!v.UnitCommand)return false;
            switch(v.definition.jsonKey){
                case "Truck2-MRAP":case "LCV45":case "6x6_1_APC":case "6x6_1_IFV":
                case "AFV8_APC":case "AFV8_IFV":case "Linebreaker_APC":case "Linebreaker_IFV":
                case "MBT":case "MBT1":case "6x6_1_AA":case "6x6_1_AT":case "LightTruck1_AA":
                case "LightTruck1_AT":case "SPAAG1":case "SPAAG2":case "UGV1_grenade":
                case "UGV1_SAM":case "Linebreaker_SAM":case "AFV8_SAM":return true;
                default:return false;
            }
        }
        internal DropEscort(GroundVehicle car,bool fromRamp,int slot){
            vehicle=car;side=car.NetworkHQ;owner=car.Networkowner;index=slot;driver=Truck.DriverOf(car);
            // The stock ramp handler sets a player-marked hold automatically.
            // Only that original, unmodified hold may be released by a squad.
            waitingRampHold=fromRamp&&car.GetHoldOrderedByPlayer();
            lastCommand=car.UnitCommand.GetCommandCached().time;
            deadline=Time.time+240;
        }
        bool staged;
        // Stock cargo is free to manoeuvre until its own door/landing sequence
        // completes. Freeze only that cargo's autonomous departure, never an
        // explicit order. A crew can be many seconds behind the first vehicle.
        internal void Stage(){
            var v=vehicle;
            if(staged||!v||v.disabled||!v.enabled||!v.UnitCommand||v.NetworkHQ!=side||v.Networkowner!=owner||
               v.GetHoldOrderedByPlayer()!=waitingRampHold||v.IsSlung())return;
            var c=v.UnitCommand.GetCommandCached();
            if(c.FromPlayer||c.isUnitGroupCommand||driver!=null&&driver.IsOnBridge())return;
            if(!v.GetHoldPosition())v.SetHoldPosition(true,false);
            staged=true;
        }
        internal void LeaveStage(){
            var v=vehicle;
            if(staged&&!assigned&&v&&!v.disabled&&v.GetHoldPosition()&&!v.GetHoldOrderedByPlayer()&&
               v.UnitCommand&&!v.UnitCommand.GetCommandCached().FromPlayer)v.SetHoldPosition(false);
        }
        internal void Include(Team team){
            if(team!=null&&team.faction==side&&!teams.Contains(team))teams.Add(team);
        }
        internal void Register(Flight f){
            if(!f||teams.Count==0||!vehicle)return;
            f.NoticeHull(vehicle);
            if(!vehicle.disabled)f.escorts.Add(this);
        }
        static bool Foot(Team g){
            if(g.recall||g.truck!=null||g.inbound!=null||g.secured||g.goal.priority||!g.formed)return false;
            // A free drop without a designated objective has an implicit Hold.
            // Rally beside it but never treat a manual Hold as an arrival cue.
            if(g.order!=Instruction.Advance||(!g.goal.field&&!g.goal.fixedPoint)){
                if(g.order!=Instruction.Hold||g.redirections!=0||g.assigned)return false;
            }
            foreach(var p in g.members)
                if(p!=null&&p.state==State.Field&&!p.on&&p.capturing&&p.body&&!p.body.disabled)return true;
            return false;
        }
        Team Choose(Flight f,V here){
            if(lead!=null&&Foot(lead))return lead;
            Team best=null;
            float min=3600f*3600f;
            for(int k=0;k<teams.Count;k++){
                var g=teams[(k+index)%teams.Count];
                if(!Foot(g))continue;
                float d=Flat(here-g.center.ToLocalPosition()).sqrMagnitude;
                if(d>=3600f*3600f)continue;
                foreach(var car in f.escorts)if(car!=this&&car.lead==g){d+=400f*400f;break;}
                if(d<min){min=d;best=g;}
            }
            return best;
        }
        void Park(){
            if(driving&&!vehicle.GetHoldPosition())vehicle.SetHoldPosition(true,false);
            driving=false;
        }
        bool ClearSpot(Flight f,V point){
            var at=point.ToGlobalPosition();
            var near=f.space.Near(at,10f);
            while(near.Take(out var p))
                if(p.team.faction==side&&Flat(p.sample-at).sqrMagnitude<100)return false;
            foreach(var e in f.escorts)if(e!=this&&e.vehicle&&e.side==side&&
                ((e.driving&&Flat(e.destination-at).sqrMagnitude<14*14)||
                 Flat(e.vehicle.transform.position-point).sqrMagnitude<13*13))return false;
            return true;
        }
        // A top-down terrain trace can land on a hangar roof. Only use a
        // floor-relative leg when there is an overhead surface, a continuous
        // level floor and a full-width clear route from the vehicle.
        bool Apron(Flight f,V here,V focus,float sign,out V stop){
            stop=here;
            if(!Physics.Raycast(here+V.up*.45f,V.up,43,PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore))return false;
            V along=Flat(focus-here).normalized;
            V sideway=new V(along.z,0,-along.x);
            float reach=Min(52f,Flat(focus-here).magnitude-8f);
            if(reach<18f)return false;
            float radius=Clamp(vehicle.definition.width*.5f+.15f,1,2);
            for(int i=0;i<4;i++){
                V line=along*reach+sideway*((i<2?19f:11f)*((i&1)==0?sign:-sign));
                if(Physics.SphereCast(here+V.up*.65f,radius,line.normalized,out _,line.magnitude,
                    PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore))continue;
                int n=CeilToInt(line.magnitude/4.5f);
                float y=0;
                V end=here;
                bool clear=true;
                for(int k=0;k<=n;k++){
                    V p=here+line*((float)k/n);
                    if(!Physics.Raycast(p+V.up*1.5f,V.down,out var hit,5.8f,PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore)
                       ||hit.normal.y<.966f||hit.point.y<=Datum.LocalSeaY+.12f||(k!=0&&Abs(y-hit.point.y)>.78f)){
                        clear=false;break;
                    }
                    end=hit.point;y=end.y;
                }
                if(!clear||!ClearSpot(f,end))continue;
                stop=end;return true;
            }
            return false;
        }
        bool Plan(Flight f,V here,V focus,V axis,out V stop){
            // The squad's route, not a straight line to a distant base, sets
            // the axis. Walk successive bounds on alternating sides of the column.
            V flank=new V(axis.z,0,-axis.x);
            float offset=V.Dot(here-focus,flank);
            float sign=Abs(offset)>9?Sign(offset):((index&1)==0?-1:1);
            float gap=Flat(focus-here).magnitude;
            // Never use a formation point behind the ramp as a driving goal.
            // Bound forward on the near flank until the squad catches up.
            float reach=V.Dot(Flat(lead.goal.At-focus),axis);
            bool push=lead.order!=Instruction.Hold&&gap<95f&&reach>55;
            if(!push&&gap<160&&Apron(f,here,focus,sign,out stop))return true;
            for(int i=0;i<4;i++){
                float lateral=(push?(i<2?16:11):(i<2?25:17))+8*(index>>1);
                float ahead=push?Min(reach-12,Max(36,V.Dot(here-focus,axis)+34)):gap>110?-24:lead.working?-8:7;
                V aim=focus+flank*((i%2==0?sign:-sign)*lateral)+axis*ahead;
                if(push&&V.Dot(aim-here,axis)<12)continue;
                if(Flat(aim-here).sqrMagnitude<14*14||!LandingRoutes.Parking(aim,out stop)||!ClearSpot(f,stop))continue;
                if(gap>165){
                    if(f.routes.Rendezvous(here,stop,out var meet)&&Flat(meet-aim).sqrMagnitude<36*36&&
                       ClearSpot(f,meet)){stop=meet;return true;}
                    // An early cargo drop can put the first vehicle beyond
                    // the road planner's 1.6 km direct leg. Use a dry,
                    // traversable intermediate leg. Never waive route checks.
                    if(gap>420f){
                        V toward=Flat(aim-here).normalized;
                        V waypoint=here+toward*Min(870f,gap*.62f);
                        if(LandingRoutes.Parking(waypoint,out var mid)&&ClearSpot(f,mid)&&
                           LandingRoutes.DriveLeg(here,mid)&&LandingRoutes.DriveLeg(mid,aim)&&
                           f.routes.Rendezvous(here,mid,out var step)&&ClearSpot(f,step)){
                            stop=step;return true;
                        }
                    }
                    break;
                }
                if(!LandingRoutes.DriveLeg(here,stop))continue;
                var edge=here+V.up*.35f;
                V line=stop+V.up*1.75f-edge;
                if(Physics.SphereCast(edge+line.normalized*7.5f,1.05f,line.normalized,out _,line.magnitude-6f,
                    PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore))continue;
                return true;
            }
            stop=here;return false;
        }
        void Screen(Flight f,float now){
            // Read only recent contacts from the escorted section. The turret
            // still has to detect, aim and choose a suitable round itself.
            Unit pick=null;int best=0;
            foreach(var memory in lead.memory){
                var c=memory.source;
                if(c==null||now-memory.updated>.7f||!c.Valid(side))continue;
                bool fire=c==lead.incoming&&now<lead.alarm;
                int rank=lead.goal.directFire&&lead.goal.target==c.unit?6:
                    c.unit is GroundVehicle?(fire?5:c.armed?3:1):c.equipment&&c.armed?(fire?4:2):0;
                if(rank>best){best=rank;pick=c.unit;}
            }
            if(pick)f.screens[vehicle]=pick;
            else f.screens.Remove(vehicle);
        }
        internal bool Step(Flight f,float now){
            if(now<next)return true;
            next=now+(driving?.18f:.37f);
            var v=vehicle;
            if(!v||v.disabled||!v.rb||!v.UnitCommand||!v.IsServer||v.NetworkHQ!=side||v.Networkowner!=owner||
               v.IsSlung()||f.Incoming(v)!=null)return false;
            foreach(var w in f.trucks)if(w.mount==v)return false;
            var command=v.UnitCommand.GetCommandCached();
            if(command.FromPlayer&&command.time!=lastCommand||command.isUnitGroupCommand||
               v.GetHoldOrderedByPlayer()!=waitingRampHold)return false;
            if(assigned&&Flat(v.GetDestination()-destination).sqrMagnitude>1)return false;
            if(!v.enabled||v.transform.up.y<.79f)return now<deadline;
            if(!staged)Stage();
            if(!staged||driver!=null&&driver.IsOnBridge())return now<deadline;
            if(!assigned&&!v.GetHoldPosition())return false;
            var here=v.transform.position;
            lead=Choose(f,here);
            if(lead==null){
                f.screens.Remove(v);
                Park();
                if(now>=deadline){LeaveStage();return false;}
                return true;
            }
            deadline=now+55f;
            Screen(f,now);
            var focus=lead.center.ToLocalPosition();
            V delta=Flat(focus-here);
            float gap=delta.sqrMagnitude;
            Cruise=gap>195*195?62f:gap>106*106?44f:gap>54*54?31f:22f;
            bool rally=lead.order==Instruction.Hold;
            V to=rally?delta:Flat(lead.goal.At-focus);
            V axis=lead.moving&&lead.line.sqrMagnitude>.5f?Flat(lead.line).normalized:to.normalized;
            if(!rally&&gap<55*55&&to.sqrMagnitude>55*55&&V.Dot(axis,to.normalized)<.68f)axis=to.normalized;
            if((rally&&gap<43*43)||axis.sqrMagnitude<.5f||to.sqrMagnitude<11*11){Park();return true;}
            if(driving){
                if(v.GetHoldPosition())return false;
                float remain=Flat(here-destination.ToLocalPosition()).sqrMagnitude;
                if(remain<10*10){Park();planAt=now+1.5f;return true;}
                if(remain+16<lastTravel){lastTravel=remain;stale=now+18;}
                if(now>stale){Park();planAt=now+3.5f;return true;}
                if(now<planAt||Flat(destination.ToLocalPosition()-focus).sqrMagnitude<55*55||
                   (remain>55*55&&Flat(plannedCenter.ToLocalPosition()-focus).sqrMagnitude<25*25))return true;
            }else if(now<planAt||gap<37*37&&V.Dot(delta,axis)<20f&&Abs(V.Dot(delta,new V(axis.z,0,-axis.x)))>11)return true;
            planAt=now+(gap>165*165?5.9f:2.3f);
            if(!Plan(f,here,focus,axis,out var stop)){
                if(driving&&gap<100*100)Park();
                return true;
            }
            if(driving&&Flat(stop-destination.ToLocalPosition()).sqrMagnitude<28*28)return true;
            plannedCenter=lead.center;
            var aim=stop.ToGlobalPosition();
            v.UnitCommand.SetDestination(aim,true);
            destination=v.GetDestination();
            lastCommand=v.UnitCommand.GetCommandCached().time;
            waitingRampHold=false;
            assigned=driving=true;
            lastTravel=Flat(here-stop).sqrMagnitude;
            stale=now+18;
            if(Flat(destination-aim).sqrMagnitude>17*17||v.GetHoldPosition()){Park();return false;}
            return true;
        }
    }
}
