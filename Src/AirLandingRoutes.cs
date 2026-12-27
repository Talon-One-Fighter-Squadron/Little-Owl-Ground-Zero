using System.Collections.Generic;
using RoadPathfinding;
using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    // Reject isolated automatic destinations on the opposite side of open
    // water. This is a coarse selection pass. Actual movement still checks
    // cover, slopes, buildings and headroom at the soldiers' feet.
    internal sealed partial class LandingRoutes {
        RoadNetwork roads;
        int[] parent;
        int segments;
        int blockedRoads;
        float nextScan;
        int Group(int k){
            while(parent[k]!=k){parent[k]=parent[parent[k]];k=parent[k];}
            return k;
        }
        void Islands(RoadNetwork net){
            int count=net.nodes.Count;
            bool same=net==roads&&parent!=null&&count==parent.Length&&segments==net.roads.Count;
            if(same&&Time.time<nextScan)return;
            nextScan=Time.time+1.7f;
            int blocked=0;
            // A bridge repaired on the same frame a different bridge fails
            // must not leave the former connectivity cached.
            int index=0;
            foreach(var link in net.roads){
                index++;
                if(link.length>=1000000f)blocked=unchecked(blocked*397+index);
            }
            if(same&&blocked==blockedRoads)return;
            if(!same)extent=null;
            blockedRoads=blocked;
            roads=net;segments=net.roads.Count;
            if(parent==null||parent.Length!=count)parent=new int[count];
            for(int i=0;i<count;i++)parent[i]=i;
            foreach(var road in net.roads){
                if(road.length>=1000000f)continue;
                var a=road.startNode;var b=road.endNode;
                if(a==null||b==null||(uint)a.id>=count||(uint)b.id>=count)continue;
                int x=Group(a.id),y=Group(b.id);
                if(x!=y)parent[x]=y;
            }
        }
        static bool Dry(V at,out float height){
            at.y=Datum.LocalSeaY+3400;
            if(Physics.Raycast(at,V.down,out var h,3400.04f,PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore)){
                height=h.point.y;
                return height>Datum.LocalSeaY+.023f&&h.normal.y>.46f;
            }
            height=Datum.LocalSeaY;return false;
        }
        static bool DryLine(V a,V b){
            float dx=a.x-b.x,dz=a.z-b.z;
            float span=Sqrt(dx*dx+dz*dz);
            int count=Clamp(CeilToInt(span/26f),2,152);
            if(!Dry(a,out float y))return false;
            for(int i=1;i<=count;i++){
                V q=V.LerpUnclamped(a,b,(float)i/count);
                if(!Dry(q,out var h)||Abs(y-h)>span/count*.74f+14)return false;
                y=h;
            }
            return true;
        }
        int Access(V at){
            if(!Dry(at,out at.y))return -1;
            if(!AccessRoad(at,out var spot,out int id))return -1;
            float d=Person.Flat(spot-at).sqrMagnitude;
            return d<850*850&&(d<18*18||DryLine(at,spot))?id:-1;
        }
        // Cache separately from the aircraft's short-range landing suggestion.
        // There can be a distant enemy across a bridge beyond the first
        // otherwise suitable island. Keep looking after rejecting an island.
        Airbase forward;
        FactionHQ column;
        GlobalPosition checkedFrom;
        float refresh;
        internal Airbase NextObjective(V at,FactionHQ sideHQ){
            var here=at.ToGlobalPosition();
            if(column==sideHQ&&Time.time<refresh&&(here-checkedFrom).sqrMagnitude<45*45&&
               (!forward||!forward.disabled&&forward.CurrentHQ!=sideHQ))return forward;
            refresh=Time.time+2.3f;column=sideHQ;checkedFrom=here;forward=null;
            var all=FactionRegistry.airbaseLookup;
            if(all==null)return null;
            float best=float.PositiveInfinity;
            foreach(var kv in all){
                var f=kv.Value;
                if(!f||!f.center||f.disabled||f.AttachedAirbase||f.SavedAirbase==null||!f.SavedAirbase.Capturable||
                   !f.capture||!f.CurrentHQ||f.CurrentHQ==sideHQ||!f.CurrentHQ.faction||
                   FactionHelper.EmptyOrNoFactionOrNeutral(f.CurrentHQ.faction.factionName))continue;
                var end=f.center.position;
                V d=at-end;d.y=0;
                float cost=d.sqrMagnitude;
                if(cost>=best)continue;
                if(!Reachable(at,end)&&!Reachable(at,end+V.ClampMagnitude(d,f.SavedAirbase.CaptureRange*.52f)))continue;
                best=cost;forward=f;
            }
            return forward;
        }
        Airbase last;
        FactionHQ side,owner;
        GlobalPosition start;
        float until;
        bool kept;
        internal int looked,excluded,byRoad;
        internal bool Reachable(V at,V goal){
            if(DryLine(at,goal))return true;
            var level=NetworkSceneSingleton<LevelInfo>.i;
            if(!level||level.roadNetwork==null||level.roadNetwork.nodes==null)return false;
            Islands(level.roadNetwork);
            int u=Access(at);
            if(u<0||Access(goal)!=u)return false;
            byRoad++;
            return true;
        }
        internal Airbase Suggest(V at,FactionHQ faction){
            var here=at.ToGlobalPosition();
            // Operator selection bypasses this cache. Refresh when ownership
            // changes, the landing point moves or a new landing pass begins.
            if(kept&&faction==side&&Time.time<until&&(here-start).sqrMagnitude<76*76&&
               (!last||last.CurrentHQ==owner))return last;
            var all=FactionRegistry.airbaseLookup;
            start=here;side=faction;last=null;kept=true;
            until=Time.time+1.38f;
            float after=-1;
            if(all!=null)for(int n=0;n<5;n++){
                Airbase next=null;
                float best=12000*12000;
                foreach(var pair in all){
                    var f=pair.Value;
                    if(!f||!f.center||f.SavedAirbase==null||!f.SavedAirbase.Capturable||
                       f.AttachedAirbase||f.CurrentHQ==faction)continue;
                    V d=f.center.position-at;d.y=0;
                    float score=d.sqrMagnitude;
                    if(score<=after||score>=best)continue;
                    next=f;best=score;
                }
                if(!next)break;
                looked++;
                V end=next.center.position;
                V edge=at-end;edge.y=0;
                // The destination is a capture area. Approaching the near
                // bank is sufficient and avoids targeting a structure's roof.
                end+=V.ClampMagnitude(edge,Max(0,next.SavedAirbase.CaptureRange*.53f));
                if(Reachable(at,end)){last=next;break;}
                after=best;excluded++;
            }
            owner=last?last.CurrentHQ:null;
            return last;
        }
    }
}
