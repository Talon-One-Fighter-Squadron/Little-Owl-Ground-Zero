using UnityEngine;
using V=UnityEngine.Vector3;
using static AH16N.Airborne.Person;

namespace AH16N.Airborne {
    internal sealed partial class Flight {
        // One transport search at a time, even when many teams share the flag.
        internal float nextCollection;
    }

    internal sealed partial class Team {
        internal GroundVehicle lastCarrier;
        internal GlobalPosition lastStop;
        internal float lastDrive;
        internal bool lastHold;
        internal void RememberDrive(GroundVehicle v,GlobalPosition at){
            lastCarrier=v;lastStop=at;lastDrive=v.UnitCommand.GetCommandCached().time;
            lastHold=v.GetHoldOrderedByPlayer();
        }
        internal float regroupAt;
        // The first file can clear the ramp several seconds before the
        // last. Start the recovery interval after the shared exit is clear.
        internal float releaseBarrier;
        internal int advancesAfterCapture;
        float checkSeats;
        bool rolling;

        internal void ClearFollow(){
            releaseBarrier=regroupAt=checkSeats=0;
            rolling=false;
        }

        bool Inside(Airbase site){
            float r=site.SavedAirbase.CaptureRange;
            foreach(var p in members)if(Valid(p)&&p.capturing&&Flat(p.point-site.center.position).sqrMagnitude<r*r)return true;
            return false;
        }

        internal void FlagRaised(float now){
            if(goal.task!=Directive.Attack&&goal.task!=Directive.None)return;
            if(!goal.contested&&!sawHostileFlag)return;
            rolling=true;
            checkSeats=now;
        }

        // Called only by the team that witnessed its objective change hands.
        // Explicit orders, including DEFEND, clear this state in BeginOrder.
        internal bool HomeLift(Aircraft a){
            // Only the aircraft that inserted us may wait farther away,
            // within the captured site or immediately outside its boundary.
            if(a!=origin||!rolling||!secured||!goal.field||!goal.field.center||!a||!a.IsLanded())return false;
            float range=UnityEngine.Mathf.Min(885f,goal.field.SavedAirbase.CaptureRange*1.13f);
            return Flat(a.transform.position-goal.field.center.position).sqrMagnitude<=range*range;
        }
        bool RollOut(float now){
            if(!rolling||!secured||now<checkSeats||order!=Instruction.Advance)return false;
            var site=goal.field;
            if(!site||site.disabled||!site.center||site.CurrentHQ!=faction){ClearFollow();return false;}
            // Automatic transport or retasking starts a new order and
            // would discard the next mission waypoint or waiting trigger.
            if(script!=null&&(routeIndex>=0||script.conditional))return false;
            if(now<releaseBarrier||!Inside(site)||!comingIn||
                Flat(guide.point-site.center.position).sqrMagnitude>secureRadius*secureRadius)return false;
            if(regroupAt==0)regroupAt=now+8.05f+(id%5)*.34f;
            if(now<regroupAt||alarm>now||working&&now<regroupAt+8)return false;
            var flight=Flight.action;
            if(!flight||now<flight.nextCollection)return false;
            flight.nextCollection=now+.069f;
            checkSeats=now+1.81f+(id%7)*.11f;
            // A carrier that is still closing the gap gets a brief chance
            // to park before the squad commits to the next leg on foot.
            if(lastCarrier&&now<regroupAt+13f)
                foreach(var support in flight.supports)if(support.vehicle==lastCarrier&&support.moving)return false;
            var here=center.ToLocalPosition();
            var next=flight.routes.NextObjective(here,faction);
            if(!next)return false;
            var plan=new Goal{field=next,task=Directive.Attack,marker=next.center.position.ToGlobalPosition(),contested=true};
            // A player's aircraft is never assigned a flight or release command.
            // Only the team's next ground destination is stored in the manifest.
            if(GameManager.GetLocalAircraft(out var a)&&a&&a.NetworkHQ==faction&&AirCargo.PassengerAircraft(a)&&
               (Flat(a.transform.position-here).sqrMagnitude<=430*430||HomeLift(a))&&
               flight.routes.Reachable(here,a.transform.position)&&AirCargo.CollectComplete(this,a)){
                landing=plan;assigned=true;advancesAfterCapture++;
                if(recall)recall.Notify("Pickup · "+recall.reserved+" inbound · "+plan.Name);
                return true;
            }
            GroundVehicle best=null;
            float dist=320*320;
            int seats=LiveSeats();
            var all=UnitRegistry.allUnits;
            for(int j=0;j<all.Count;j++){
                if(!(all[j] is GroundVehicle v)||!v||v.disabled||v.NetworkHQ!=faction)continue;
                float sq=Flat(v.transform.position-here).sqrMagnitude;
                // A nearer parked truck may appear first in the registry. Still
                // check our own carrier within the same walking limit.
                if(sq>=320*320||sq>=dist&&v!=lastCarrier||!Truck.CanOffer(v)||!Truck.Still(v))continue;
                bool same=v==lastCarrier&&v.UnitCommand&&v.GetHoldPosition()&&
                    v.GetHoldOrderedByPlayer()==lastHold&&v.UnitCommand.GetCommandCached().time==lastDrive&&
                    Flat(v.GetDestination()-lastStop).sqrMagnitude<1;
                if(v.Networkowner||v==lastCarrier&&!same)continue;
                // Do not recruit a player-held vehicle or pull a moving convoy
                // off its route. The stop issued by our own driver is reusable.
                if(!same&&(v.GetHoldOrderedByPlayer()||Truck.Busy(v)))continue;
                if(Truck.OpenSeats(v)<seats)continue;
                bool compatible=true;
                foreach(var w in flight.trucks)if(w.mount==v)compatible=w.AcceptFollow(next);
                if(!compatible||!flight.routes.Reachable(here,v.transform.position))continue;
                best=v;dist=same?-1:sq;
                if(same)break;
            }
            if(best&&MountTruck(best)){
                truck.Follow(plan,now);advancesAfterCapture++;
                return true;
            }
            // Allow a nearby pickup to settle first. Otherwise take the route
            // on foot. An unreachable island must never become a swim order.
            if(now<regroupAt+5.2f)return false;
            if(!Task(plan))return false;
            advancesAfterCapture++;
            return true;
        }
    }

    internal sealed partial class Truck {
        static readonly System.Reflection.FieldInfo commanded=HarmonyLib.AccessTools.Field(typeof(GroundVehicle),"commandedDestination");
        internal static bool Busy(GroundVehicle v)=>commanded!=null&&commanded.GetValue(v) is bool set&&set;
        Goal after;
        float doorsAt;
        GlobalPosition holdAt;
        float followStamp;
        bool followPlayerHold;
        internal bool AcceptFollow(Airbase next)=>after.field==next&&next&&!Trip&&!advancing&&braking<0;
        internal void Follow(Goal plan,float now){
            after=plan;doorsAt=now+2.1f;holdAt=mount.GetDestination();
            followStamp=mount.UnitCommand.GetCommandCached().time;
            followPlayerHold=mount.GetHoldOrderedByPlayer();
        }
        void LeaveWhenLoaded(float now,bool stopped){
            if(after.task==Directive.None)return;
            if(after.field&&(after.field.disabled||!after.field.center)||!mount.GetHoldPosition()||
               mount.GetHoldOrderedByPlayer()!=followPlayerHold||
               mount.UnitCommand.GetCommandCached().time!=followStamp||Flat(mount.GetDestination()-holdAt).sqrMagnitude>1){
                after=default;return;
            }
            if(now<doorsAt||!stopped)return;
            Team lead=null;
            foreach(var g in row){
                if(g==null)continue;
                if(g.dismount){if(!g.personalLeaving)after=default;return;}
                if(!g.OnRoad)return;
                lead=g;
            }
            if(lead==null||PassengerBlocked||PassengerSeats.Held(mount)>0||door!=null&&!door.Closed)return;
            if(after.field&&after.field.CurrentHQ==side){
                var next=Flight.action.routes.NextObjective(root.position,side);
                if(!next){doorsAt=now+5;return;}
                after.field=next;after.marker=next.center.position.ToGlobalPosition();
            }
            if(!Command(lead,after)){
                // Never re-run route queries at the physics tick rate.
                doorsAt=now+5;blocked=true;
            }
        }
    }
}
