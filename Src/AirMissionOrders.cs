using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NuclearOption.SavedMission;
using UnityEngine;
using V=UnityEngine.Vector3;

namespace AH16N.Airborne {
    // Keep the stock waypoints, objective links and order of the route intact.
    // One small optional entry per explicit command. -1 is the separate
    // dismount order on aircraft and boats. No extra cargo or runtime scans.
    internal readonly struct MissionOrder {
        const string tag="GZ_Task1_";
        internal const int Dismount=-1;
        internal readonly Directive action;
        internal readonly GlobalPosition point;
        internal readonly string enemy;
        internal MissionOrder(Directive task,GlobalPosition at,string target=null){
            action=task;point=at;enemy=task==Directive.Attack||task==Directive.Capture?target:null;
        }
        internal static bool Tagged(UnitCount value)=>value?.UnitType?.StartsWith(tag,StringComparison.Ordinal)==true;
        static bool Parse(string s,out int n)=>int.TryParse(s,NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out n);
        static int Slot(UnitCount c){
            if(!Tagged(c)||c.UnitType.Length>1024)return -2;
            int n=c.UnitType.IndexOf('_',tag.Length);
            return n>tag.Length&&Parse(c.UnitType.Substring(tag.Length,n-tag.Length),out int i)&&i>=-1?i:-2;
        }
        internal static MissionOrder Read(SavedUnit unit,int slot){
            var list=unit?.inventory?.StoredList;
            if(list==null||slot<Dismount)return default;
            foreach(var item in list){
                if(Slot(item)!=slot||item.Count!=1)continue;
                var parts=item.UnitType.Substring(tag.Length).Split('_');
                if(parts.Length!=6||!Parse(parts[1],out int code)||code<1||(code>3&&code!=(int)Directive.Capture)||
                    !Parse(parts[2],out int x)||x< -5000000||x>5000000||!Parse(parts[3],out int y)||y< -100000||y>100000||
                    !Parse(parts[4],out int z)||z< -5000000||z>5000000)continue;
                string name=null;
                if((code==(int)Directive.Attack||code==(int)Directive.Capture)&&parts[5].Length!=0){
                    try{name=Encoding.UTF8.GetString(Convert.FromBase64String(parts[5]));}catch(FormatException){continue;}
                }
                return new MissionOrder((Directive)code,new GlobalPosition(x*.1f,y*.1f,z*.1f),name);
            }
            return default;
        }
        internal static void Set(SavedUnit unit,int slot,MissionOrder data){
            var bag=unit.inventory?.StoredList;
            int removed=bag?.RemoveAll(c=>Slot(c)==slot)??0;
            if(data.action==Directive.None){
                if(removed>0&&bag.Count==0)unit.inventory=null;
                return;
            }
            if(unit.inventory==null)unit.inventory=new SavedInventory();
            if(bag==null)bag=unit.inventory.StoredList=new List<UnitCount>();
            var p=data.point;
            string id=string.IsNullOrEmpty(data.enemy)?"":Convert.ToBase64String(Encoding.UTF8.GetBytes(data.enemy));
            bag.Add(new UnitCount(string.Format(CultureInfo.InvariantCulture,"{0}{1}_{2}_{3}_{4}_{5}_{6}",tag,slot,
                (int)data.action,Mathf.RoundToInt(p.x*10),Mathf.RoundToInt(p.y*10),Mathf.RoundToInt(p.z*10),id),1));
        }
        internal static void RemoveStep(SavedVehicle unit,int index){
            var list=unit.inventory?.StoredList;
            if(list==null||index<0)return;
            int count=list.Count;
            for(int i=count-1;i>=0;i--){
                int n=Slot(list[i]);
                if(n==index)list.RemoveAt(i);
                else if(n>index)
                    list[i]=new UnitCount(tag+(n-1).ToString(CultureInfo.InvariantCulture)+list[i].UnitType.Substring(list[i].UnitType.IndexOf('_',tag.Length)),1);
            }
            if(count>0&&list.Count==0)unit.inventory=null;
        }
        internal static bool HasRoute(SavedVehicle row){
            if(!(row?.waypoints?.Count>0)||row.inventory?.StoredList==null)return false;
            foreach(var c in row.inventory.StoredList){
                int slot=Slot(c);
                if(slot>=0&&slot<row.waypoints.Count&&Read(row,slot).action!=Directive.None)return true;
            }
            return false;
        }
        // Resolve once on assignment. A mission capture must not drift to a nearby base.
        internal static Airbase CaptureAt(GlobalPosition where,string key=null){
            var bases=FactionRegistry.airbaseLookup;
            if(bases==null)return null;
            Airbase best=null;float nearest=float.MaxValue;
            foreach(var b in bases.Values){
                if(!b||!b.center||b.AttachedAirbase||b.disabled||b.SavedAirbase==null)continue;
                var data=b.SavedAirbase;
                if(!data.Capturable||data.Disabled||data.CaptureRange<=0)continue;
                if(!string.IsNullOrEmpty(key)){
                    if(data.UniqueName==key)return b;
                    continue;
                }
                var line=b.center.position-where.ToLocalPosition();line.y=0;
                float d=line.sqrMagnitude;
                if(d<=data.CaptureRange*data.CaptureRange&&d<nearest){nearest=d;best=b;}
            }
            return best;
        }
        internal Goal Plan(FactionHQ side,GlobalPosition where){
            if(action==Directive.Capture){
                var b=CaptureAt(where,enemy);
                if(b)return new Goal{task=Directive.Attack,field=b,marker=b.center.position.ToGlobalPosition(),
                    contested=b.CurrentHQ!=side,fixedPoint=true};
                // A removed/disabled objective must never silently redirect troops to a different base.
                return new Goal{task=Directive.Defend,fixedPoint=true,marker=where};
            }
            V at=where.ToLocalPosition();
            if(Transport.Support(at+V.up*2,5,out var floor,out _))at=floor;
            else if(PathfindingAgent.RaycastTerrain(at,out var hit))at=hit.point;
            var goal=new Goal{task=action==Directive.None?Directive.Move:action,fixedPoint=true,marker=at.ToGlobalPosition()};
            if(action!=Directive.Attack)return goal;
            goal.areaAttack=true;
            if(!string.IsNullOrEmpty(enemy)){
                // A named unit can be later in the spawn list, or gated by an objective.
                goal.missionTarget=enemy;
                goal.target=FindEnemy(enemy,side);
            }
            return goal;
        }
        internal static Unit FindEnemy(string name,FactionHQ side){
            if(!side||string.IsNullOrEmpty(name))return null;
            UnitRegistry.TryGetUnit(name,out var u);
            if(!u||u.disabled)u=Flight.action?.PlacementSurvivor(name);
            return u&&!u.disabled&&u.NetworkHQ&&u.NetworkHQ!=side&&u.NetworkHQ.faction&&
                !FactionHelper.EmptyOrNoFactionOrNeutral(u.NetworkHQ.faction.factionName)?u:null;
        }
        internal static void Brief(Team team,SavedUnit transport){
            if(transport==null||team==null||team.assigned)return;
            var mission=Read(transport,Dismount);
            if(mission.action==Directive.None)return;
            team.landing=mission.Plan(team.faction,mission.point);
            team.assigned=true;
        }
    }
    internal sealed partial class Flight {
        internal Unit PlacementSurvivor(string name){
            if(missionFoot!=null&&missionFoot.TryGetValue(name,out var detail))return detail.Survivor()?.body;
            return null;
        }
    }
}
