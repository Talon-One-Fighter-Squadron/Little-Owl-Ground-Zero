using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;
using static AH16N.Airborne.Person;

namespace AH16N.Airborne {
    internal enum Directive:byte { None,Move,Attack,Defend,Hold,Pickup,Embark,Fire,Capture }
    internal sealed partial class Team {
        internal Goal landing;
        internal bool assigned;
        internal Deck Carrier {
            get {
                Deck d=null;
                foreach(var p in members){
                    if(p==null||p.state==State.Gone)continue;
                    if(!p.on||d&&p.on!=d)return null;
                    d=p.on;
                }
                return d;
            }
        }
        internal bool Task(Goal plan){
            if(plan.task==Directive.None||plan.task==Directive.Pickup||plan.task==Directive.Embark)return false;
            if(truck!=null)return truck.Command(this,plan);
            if(!Released){
                var d=Carrier;
                if(!d||d.disposed)return false;
                if(d.shore){
                    if(!d.shore.working||!d.shore.ship||d.shore.ship.disabled)return false;
                    landing=plan;assigned=true;
                    return Send(plan.task==Directive.Hold?Instruction.Hold:Instruction.Advance,null,plan);
                }
                if(!d.plane||d.plane.disabled)return false;
                landing=plan;assigned=true;
                // A jumper may have stood up before the player finished picking
                // an objective. In that case Dispatch has already run.
                foreach(var p in members)if(p!=null&&p.state!=State.Gone&&p.state!=State.Seated){
                    if(p.state==State.Climb||p.state==State.Board||p.state==State.Sit)continue;
                    return Send(plan.task==Directive.Hold?Instruction.Hold:Instruction.Advance,d,plan);
                }
                return true;
            }
            assigned=false;
            return Send(plan.task==Directive.Hold?Instruction.Hold:Instruction.Advance,null,plan);
        }
        float resolveEnemyAt;
        internal void RefreshAttack(float now){
            // A clicked track is a last known position. Only fresh observations
            // by this team can move the attack point after the command.
            if(goal.field)return;
            // A box attack has a common ground destination. Individual
            // firing preferences must never pull the formation apart.
            if(goal.shared){
                var u=goal.target;
                if(u&&!u.disabled&&u.isActiveAndEnabled&&u.NetworkHQ&&u.NetworkHQ!=faction&&u.NetworkHQ.faction&&
                   !FactionHelper.EmptyOrNoFactionOrNeutral(u.NetworkHQ.faction.factionName)&&
                   faction.GetTrackingData(u.persistentID)!=null)return;
                goal.target=Flight.NextMark(goal.volley,goal.offset,faction);
                if(goal.target)return;
                if(goal.priority)BeginOrder(Instruction.Hold,null,default);
                else{
                    // Until the last track is lost the teams share one pin.
                    // Reserve a normal defend slot only on that transition.
                    // Keep the current file, personal orders and contact memory.
                    goal=new Goal{task=Directive.Defend,fixedPoint=true,marker=goal.marker};
                    // Tracks are reported at vehicle centre height. Start
                    // clearance checks at the floor, keeping the plotted fix
                    // untouched for the HUD and every member of the group.
                    var ground=goal;
                    if(Transport.Support(goal.At+V.up*.3f,4.5f,out var foot,out _)&&foot.y>Datum.LocalSeaY+.021f)
                        ground.marker=foot.ToGlobalPosition();
                    deploymentSlot=SlotAt(ground,null);
                    arrivedAt=chooseRoute=roadAfter=previewAfter=0;
                    route.Clear();heldUp=false;
                }
                return;
            }
            // An editor attack point is valid without a tracked object. If a
            // named section loses its lead, keep the order on its survivors.
            // Losing the whole target leaves the last known area to secure.
            if(goal.areaAttack&&(!goal.target||goal.target.disabled||goal.target.NetworkHQ==faction)){
                if(goal.missionTarget!=null){
                    if(now<resolveEnemyAt)return;
                    var next=MissionOrder.FindEnemy(goal.missionTarget,faction);
                    if(next){goal.target=next;resolveEnemyAt=-1;}
                    else if(resolveEnemyAt<0){
                        goal.target=null;goal.missionTarget=null;goal.task=Directive.Defend;arrivedAt=0;
                    }else resolveEnemyAt=now+1.25f;
                }
                return;
            }
            if(!goal.target||goal.target.disabled||goal.target.NetworkHQ==faction){
                BeginOrder(Instruction.Hold,null,default);
                return;
            }
            if(goal.priority)return;
            foreach(var m in memory){
                if(m.source==null||m.source.unit!=goal.target||now-m.updated>1)continue;
                if(m.source.flying){
                    var watch=goal;watch.fixedPoint=false;watch.priority=true;
                    BeginOrder(Instruction.Advance,null,watch);
                    return;
                }
                if(Flat(m.last-goal.marker).sqrMagnitude<49)return;
                goal.marker=m.last;arrivedAt=0;roadAfter=0;
                return;
            }
        }
        internal bool remoteExitBlocked;
        internal string Activity {
            get {
                if(order==Instruction.Recall&&(recall||AirNetwork.Client))return "Returning";
                if(inbound!=null||remoteInbound)return "Pickup en route";
                if(remoteRide&&truck==null)return dismount?(remoteExitBlocked?"Exit blocked":"Unloading"):OnRoad?"Riding":"Boarding";
                if(truck!=null)return truck.Label(this);
                if(working)return "Engaging";
                if(heldUp)return "Path blocked";
                if(order==Instruction.Advance){
                    float now=UnityEngine.Time.time;
                    foreach(var p in members)if(Valid(p)&&p.obstructedUntil>now)return "Rerouting";
                }
                if(pair!=null&&pair.Busy&&!pair.CanFire&&!pair.Walk)return "Repositioning";
                if(order==Instruction.Hold)return goal.priority?"Covering":"Holding";
                if(Following)return "Following";
                if(!formed)return "Regrouping";
                if(secured)return rolling?"Regrouping":"Secured";
                if(moving)return "Advancing";
                if(goal.task==Directive.Move)return "In position";
                if(goal.@field&&goal.@field.CurrentHQ!=faction)return "Capturing";
                return "Defending";
            }
        }
    }
}
