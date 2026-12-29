using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;
using static AH16N.Airborne.Person;

namespace AH16N.Airborne {
    internal sealed partial class LandingRoutes {
        // Prefer a lateral firing position with a short, drivable approach.
        // Never route a support vehicle straight through the dismount lane.
        internal static bool SupportPoint(V here,V target,V course,float sign,out V stop){
            stop=here;
            float d=Flat(target-here).magnitude;
            if(d<38f)return false;
            var lateral=new V(course.z,0,-course.x);
            for(int i=0;i<6;i++){
                float length=Min(d-18f,i<2?64f:i<4?45f:29f);
                float shift=(i<2?23f:i<4?18f:12f)*((i&1)==0?sign:-sign);
                var probe=here+course*length+lateral*shift;
                if(!Parking(probe,out var p)||!DriveLeg(here,p))continue;
                V nose=here+V.up*.25f;
                V run=p+V.up*1.66f-nose;
                if(Physics.SphereCast(nose+run.normalized*7.5f,1.07f,run.normalized,out _,run.magnitude-6,
                    PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore))continue;
                stop=p;return true;
            }
            return false;
        }
    }

    internal sealed partial class Flight {
        internal readonly List<FireSupport> supports=new List<FireSupport>(4);
        void SupportTick(float now){
            for(int i=supports.Count-1;i>=0;i--)if(!supports[i].Tick(now))supports.RemoveAt(i);
        }
    }

    internal sealed partial class Truck {
        FireSupport backing;
        bool CanPush(Goal goal){
            if(goal.task!=Directive.Attack||(!goal.field&&!goal.target)||!mount||mount.Networkowner)return false;
            switch(mount.definition.jsonKey){
                case "Truck2-MRAP":case "LCV45":case "6x6_1_APC":case "6x6_1_IFV":
                case "AFV8_APC":case "AFV8_IFV":case "Linebreaker_APC":case "Linebreaker_IFV":
                case "MBT":case "MBT1":return true;
                default:return false;
            }
        }
        void BackUp(Team team,Goal goal){
            if(!CanPush(goal)||!mount.GetHoldPosition()||mount.GetHoldOrderedByPlayer()||
                Flat(mount.GetDestination()-dest).sqrMagnitude>1)return;
            if(backing==null)backing=new FireSupport(mount,side,dest,goal);
            backing.Add(team);
        }
        internal void ClearRamp(float now){
            if(backing==null||!mount||!mount.GetHoldPosition()||door!=null&&door.Failed)return;
            backing.start=now+1.25f;
            Flight.action.supports.Add(backing);
            backing=null;
        }
    }

    // This is a short follow-through on a specific attack order. Only the
    // assigned carrier can participate. Its stock gun AI stays in control.
    internal sealed class FireSupport {
        internal readonly GroundVehicle vehicle;
        readonly FactionHQ side;
        readonly Goal goal;
        readonly System.Collections.Generic.List<Team> groups=new System.Collections.Generic.List<Team>(2);
        internal float start;
        internal bool moving;
        GlobalPosition order;
        float sample,started,command;
        internal FireSupport(GroundVehicle car,FactionHQ faction,GlobalPosition dest,Goal plan){
            vehicle=car;side=faction;goal=plan;order=dest;
            command=car.UnitCommand.GetCommandCached().time;
        }
        internal void Add(Team group)=>groups.Add(group);
        bool WithUs(Team g){
            return g!=null&&g.order==Instruction.Advance&&g.goal.task==Directive.Attack&&
                g.goal.field==goal.field&&g.goal.target==goal.target&&g.truck==null&&
                g.inbound==null&&!g.recall&&g.LiveSeats()>0;
        }
        void Remember(Team g){
            if(g!=null&&g.lastCarrier==vehicle)g.RememberDrive(vehicle,order);
        }
        bool Stop(){
            if(moving&&!vehicle.GetHoldPosition())vehicle.SetHoldPosition(true,false);
            moving=false;
            return false;
        }
        internal bool Tick(float now){
            if(now<sample)return true;
            sample=now+.167f;
            if(!Truck.CanOffer(vehicle)||vehicle.NetworkHQ!=side||vehicle.Networkowner||
                vehicle.GetHoldOrderedByPlayer()||vehicle.GetHoldPosition()==moving||!vehicle.UnitCommand||
                vehicle.UnitCommand.GetCommandCached().time!=command||
                Flat(vehicle.GetDestination()-order).sqrMagnitude>1)return false;
            Team g=null;
            foreach(var member in groups)if(WithUs(member)){g=member;break;}
            if(g==null||!(goal.field?goal.field.center&&!goal.field.disabled&&(goal.contested||goal.field.CurrentHQ!=side):
                 goal.target&&!goal.target.disabled&&goal.target.NetworkHQ!=side))return Stop();
            var here=vehicle.transform.position;
            bool capture=goal.field&&goal.contested&&!goal.target;
            if(capture){
                // Troops advance to the flag. Never chase them into a recent
                // concentration. Wait for an opening, then make one short move.
                bool danger=g.alarm>now||Flight.action.Defenders(side,goal.field,now)>0;
                if(danger){
                    if(moving)return Stop();
                    sample=now+1.02f;
                    return now<start+90;
                }
                if(!moving&&Flat(here-goal.At).sqrMagnitude<78*78)return false;
            }
            if(moving){
                if(now-started>24||Flat(here-order.ToLocalPosition()).sqrMagnitude<11*11||
                    Flat(here-g.center.ToLocalPosition()).sqrMagnitude>94*94)return Stop();
                return true;
            }
            if(now<start)return true;
            if(now>start+(capture?90:22)||!Truck.Still(vehicle))return false;
            if(Flight.action.Incoming(vehicle)!=null)return false;
            foreach(var w in Flight.action.trucks)if(w.mount==vehicle)return false;
            // Give the squad time to clear the wheels. If it can't move up,
            // support from the stop rather than driving into its formation.
            var target=goal.At;
            var forward=Flat(target-here).normalized;
            var shift=Flat(g.center.ToLocalPosition()-here);
            if(capture&&V.Dot(shift,forward)<25f)return true;
            if(shift.sqrMagnitude<9*9&&!g.working)return true;
            if(now-start<4f&&V.Dot(shift,forward)<3)return true;
            var flank=new V(forward.z,0,-forward.x);
            float bias=V.Dot(flank,shift)>0?-1:1;
            if(!LandingRoutes.SupportPoint(here,target,forward,bias,out var stop))return false;
            var next=stop.ToGlobalPosition();
            vehicle.UnitCommand.SetDestination(next,true);
            order=vehicle.GetDestination();command=vehicle.UnitCommand.GetCommandCached().time;
            moving=true;started=now;
            foreach(var member in groups)Remember(member);
            if(Flat(next-order).sqrMagnitude>18*18)return Stop();
            return true;
        }
    }
}
