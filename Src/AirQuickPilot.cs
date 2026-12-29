using System.Collections.Generic;
using NuclearOption.MissionEditorScripts;
using NuclearOption.UI;
using UnityEngine;
using V=UnityEngine.Vector3;
using Squad=AH16N.Airborne.Team;

namespace AH16N.Airborne {
    internal static partial class AirNetwork {
        internal static bool PilotGround(V point,out GlobalPosition result)=>Ground(point.ToGlobalPosition().AsVector3(),out result);
    }

    internal static class QuickPilot {
        static readonly string[] titles={"MOVE","ATTACK","HOLD","DEFEND","NEXT TEAM"};
        static readonly HashSet<Squad> single=new HashSet<Squad>();
        static readonly List<GroundVehicle> noCars=new List<GroundVehicle>(0);
        static Aircraft pilot;
        static FactionHQ side;
        static Flight session;
        static Squad selected,last;
        static GlobalPosition ground;
        static bool dry;
        static Unit contact;
        static Airbase site;
        static uint epoch;

        internal static void Remember(HashSet<Squad> selection){
            foreach(var t in selection)last=t;
        }
        internal static void Reset(){
            pilot=null;side=null;session=null;selected=last=null;
            contact=null;site=null;dry=false;single.Clear();
        }
        static string lastCall,teamLabel;
        internal static string Team{
            get{
                if(selected==null)return "";
                string call=selected.Callsign;
                if(teamLabel==null||call!=lastCall){lastCall=call;teamLabel="TEAM "+call;}
                return teamLabel;
            }
        }
        internal static bool Tracking=>!ReferenceEquals(contact,null);
        internal static string Title(int index)=>(uint)index<titles.Length?titles[index]:"";

        static bool Flying(Aircraft a){
            if(!a||a.disabled||!a.isActiveAndEnabled||!a.LocalSim||a.HasEjected()||
               !AirCargo.Ready||!Flight.action||!GameManager.IsLocalAircraft(a)||
               FieldView.Active||FieldControl.Active||FieldControl.Waiting||FieldGunner.Active||
               DynamicMap.mapMaximized||!Application.isFocused||!GameManager.flightControlsEnabled||
               Time.timeScale<=0||GameplayUI.GameIsPaused||LeaderboardMenu.IsOpen()||InputFieldChecker.InsideInputField||
               (CursorManager.GetFlags()&(CursorFlags.Chat|CursorFlags.Loading|CursorFlags.GameMenu|
                 CursorFlags.Dialogue|CursorFlags.SelectionMenu|CursorFlags.CameraControlUI))!=0)return false;
            var player=FieldControl.Local;
            return player&&player.HQ&&a.Player==player&&a.NetworkHQ==player.HQ&&
                (AirNetwork.Client?AirNetwork.CanSend:AirNetwork.Authority);
        }
        // Command only independent teams in the field. A partially boarded
        // squad can own the driver's route, even with boots still on the ground.
        static bool Eligible(Squad t,out V centre){
            centre=V.zero;
            if(t==null||t.faction!=side||t.truck!=null||t.remoteRide||t.recall||t.inbound!=null||
               t.remoteInbound||t.rendezvous||t.Following||t.order==Instruction.Recall||t.order==Instruction.Ride)return false;
            int count=0;
            foreach(var p in t.members){
                if(p==null||p.state==State.Gone)continue;
                if(p.team!=t||p.state!=State.Field||p.on||p.ride||p.van!=null||p.collect!=null||
                   p.directControlled||p.remoteOccupied)return false;
                if(!p.rig.Exists||p.health<=0||FieldMedical.Wounded(p))continue;
                centre+=p.point;count++;
            }
            if(count==0)return false;
            centre/=count;return true;
        }
        internal static bool Available=>session&&session==Flight.action&&epoch==AirNetwork.Version&&
            Flying(pilot)&&pilot.NetworkHQ==side&&Eligible(selected,out _);

        static bool Hostile(Unit u)=>u&&!u.disabled&&u.isActiveAndEnabled&&u.NetworkHQ&&u.NetworkHQ!=side&&
            u.NetworkHQ.faction&&!FactionHelper.EmptyOrNoFactionOrNeutral(u.NetworkHQ.faction.factionName)&&
            side.GetTrackingData(u.persistentID)?.Observed()==true&&
            (u is GroundVehicle||u is Aircraft||u is Ship&&Sentry.CanEngage(u)||
             u is Building structure&&Candidate.Weapon(structure)!=null);
        static void Sight(Ray ray){
            contact=null;site=null;dry=false;
            float limit=60000;
            if(Physics.Raycast(ray,out var hit,limit,PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore)){
                limit=hit.distance+15;
                dry=hit.normal.y>.77f&&AirNetwork.PilotGround(hit.point,out ground);
            }
            // Inspect only current friendly HQ plots, once per wheel opening.
            // A team does not redirect to another contact while choosing.
            float best=.00030462f; // one degree, squared tangent
            foreach(var track in side.trackingDatabase.Values){
                if(!track.Observed())continue;
                V d=track.GetPosition().ToLocalPosition()-ray.origin;
                float along=V.Dot(d,ray.direction);
                if(along<=0||along>limit)continue;
                float miss=(d-ray.direction*along).sqrMagnitude/(along*along);
                if(miss>=best||!track.TryGetUnit(out var u)||!Hostile(u))continue;
                best=miss;contact=u;
            }
            if(contact)return;
            if(dry&&FactionRegistry.airbaseLookup!=null){
                float nearest=float.PositiveInfinity;
                foreach(var f in FactionRegistry.airbaseLookup.Values){
                    if(!SortiePilot.Objective(f,side))continue;
                    var d=Person.Flat(f.center.position-ground.ToLocalPosition());
                    float radius=f.GetRadius();
                    if(d.sqrMagnitude>radius*radius||d.sqrMagnitude>=nearest)continue;
                    site=f;nearest=d.sqrMagnitude;
                }
            }
            if(site||!pilot.weaponManager)return;
            var targets=pilot.weaponManager.GetTargetList();
            if(targets!=null&&targets.Count>0&&Hostile(targets[0]))contact=targets[0];
        }
        internal static bool Begin(){
            selected=null;
            if(!GameManager.GetLocalAircraft(out var a)||!Flying(a)||!CameraStateManager.i)return false;
            var camera=CameraStateManager.i.mainCamera;
            if(!camera||!camera.isActiveAndEnabled)return false;
            pilot=a;side=a.NetworkHQ;session=Flight.action;epoch=AirNetwork.Version;
            Sight(camera.ViewportPointToRay(new V(.5f,.5f,0)));
            V anchor=dry?ground.ToLocalPosition():a.transform.position;
            float best=float.PositiveInfinity;
            foreach(var t in session.groups){
                if(!Eligible(t,out var centre))continue;
                if(t==last){selected=t;break;}
                float cost=(centre-anchor).sqrMagnitude;
                if(cost<best){best=cost;selected=t;}
            }
            return selected!=null;
        }
        static Squad Next(int step){
            var list=session.groups;
            int n=list.Count,k=list.IndexOf(selected);
            if(k<0)return null;
            for(int i=1;i<n;i++){
                k=(k+(step<0?n-1:1))%n;
                if(Eligible(list[k],out _))return list[k];
            }
            return null;
        }
        internal static void Cycle(int step){
            if(step==0||!Available)return;
            var next=Next(step);
            if(next!=null)selected=last=next;
        }
        internal static bool Enabled(int index)=>Available&&Slice(index);
        internal static bool Slice(int index){
            switch(index){
                case 0:case 3:return dry;
                case 1:return Hostile(contact)||SortiePilot.Objective(site,side);
                case 2:return true;
                case 4:return Next(1)!=null;
                default:return false;
            }
        }
        internal static bool Preview(int index,out GlobalPosition point){
            point=ground;
            if(index==0||index==3)return dry;
            if(index!=1)return false;
            if(site){point=site.center.position.ToGlobalPosition();return true;}
            if(!Hostile(contact))return false;
            point=side.GetTrackingData(contact.persistentID).GetPosition();
            return true;
        }
        internal static string Choose(int index){
            if(!Available||!session.groups.Contains(selected))return "Team unavailable";
            if(!Enabled(index))return index==1?"No spotted target or objective":index==4?"No other team":"Select dry ground";
            if(index==4){Cycle(1);return Team+" selected";}
            var goal=new Goal{task=Directive.Hold};
            if(index==0||index==3){
                goal.task=index==0?Directive.Move:Directive.Defend;
                if(!AirNetwork.PilotGround(ground.ToLocalPosition(),out goal.marker))return "Select dry ground";
                goal.fixedPoint=true;
            }else if(index==1){
                goal.task=Directive.Attack;
                if(site){goal.field=site;goal.marker=site.center.position.ToGlobalPosition();}
                else{
                    goal.target=contact;
                    goal.marker=side.GetTrackingData(contact.persistentID).GetPosition();
                    goal.priority=Goal.FireFromHere(side,contact);goal.fixedPoint=!goal.priority;
                }
            }
            last=selected;
            string order=Team+"  "+Title(index);
            if(AirNetwork.Client){
                single.Add(selected);
                bool sent=AirNetwork.Issue(goal,single,noCars);
                single.Clear();
                return sent?order+" sent":"Order unavailable";
            }
            return selected.Task(goal)?order:"Order unavailable";
        }
    }
}
