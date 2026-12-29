using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;
using static AH16N.Airborne.Person;

namespace AH16N.Airborne {
    internal sealed partial class Team {
        internal RoadCall inbound;
        internal const float walkLimit=420f;
        internal bool BoardingPoint(GroundVehicle v,out V at,out bool distant){
            at=V.zero;distant=false;
            if(!v||truck!=null||v.NetworkHQ!=faction||recall)return false;
            int n=0;
            var pos=v.transform.position;
            foreach(var p in members){
                if(p==null||p.state==State.Gone)continue;
                if(!FieldEligible(p)||!FieldMedical.Ready(p)||p.ride||p.collect!=null||p.van!=null||p.vaulting)return false;
                if(Flat(p.point-pos).sqrMagnitude>walkLimit*walkLimit)distant=true;
                at+=p.point;n++;
            }
            if(n==0)return false;
            at/=n;
            return true;
        }
        internal bool ArrangeRide(GroundVehicle v){
            var f=Flight.action;
            if(!f||inbound!=null||!Truck.CanOffer(v)||!Truck.Still(v)||!Truck.OnRoadSurface(v)||
               !BoardingPoint(v,out var at,out var distant))return false;
            var existing=f.Incoming(v);
            if(existing!=null)return existing.Add(this,at);
            if(!distant)return MountTruck(v);
            if(!v.isActiveAndEnabled)return false;
            foreach(var busy in f.trucks)if(busy.mount==v)return false;
            if(!f.routes.Rendezvous(v.transform.position,at,out var stop)||
               Flat(stop-at).sqrMagnitude>136f*136f)return false;
            var call=new RoadCall(v,at,stop);
            if(!call.Add(this,at))return false;
            f.requests.Add(call);
            return true;
        }
    }
    internal sealed partial class Flight {
        internal readonly List<RoadCall> requests=new List<RoadCall>(2);
        internal RoadCall Incoming(GroundVehicle v){
            foreach(var c in requests)if(c.vehicle==v&&c.Active)return c;
            return null;
        }
        void CallTick(float now){
            for(int i=requests.Count-1;i>=0;i--){
                var c=requests[i];
                if(!c.Tick(now))requests.RemoveAt(i);
            }
        }
    }
    // A map reservation only. No boarding, mass or capture changes while
    // driving to the team. The normal door and ramp checks run at the stop.
    internal sealed class RoadCall {
        internal readonly GroundVehicle vehicle;
        readonly FactionHQ side;
        readonly GlobalPosition meet;
        readonly Team[] teams=new Team[8];
        GlobalPosition native;
        float sample,expires,still=-1,lastGain,best;
        bool started,brake;
        int relocations;
        float stoppedAt;
        internal bool Active{
            get{foreach(var g in teams)if(g!=null)return true;return false;}
        }
        int Seats(){
            int free=MotorLayout.Match(vehicle.definition.jsonKey).count;
            foreach(var g in teams)if(g!=null)free-=g.Booking(free);
            return free;
        }
        readonly GlobalPosition rendezvous;
        // The route may initially run away from the squad to reach a junction.
        // Observe the native queue without altering it. A rotation in place or
        // retargeting the same waypoint cannot extend the pickup indefinitely.
        static readonly System.Reflection.FieldInfo corners=HarmonyLib.AccessTools.Field(typeof(PathfindingAgent),"waypoints");
        readonly PathfindingAgent driver;
        GlobalPosition waypoint;
        float cornerDistance;
        int passed;
        void NoteProgress(float now,V here){
            if(driver==null||passed>=20||!(corners?.GetValue(driver) is List<GlobalPosition> w)||w.Count==0)return;
            var tip=w[0];
            var distance=Flat(tip.ToLocalPosition()-here).magnitude;
            if((waypoint-tip).sqrMagnitude>.01f){
                waypoint=tip;cornerDistance=distance;
            }else if(distance<cornerDistance-12f){
                cornerDistance=distance;
                if(now-lastGain>10f){lastGain=now;passed++;}
            }
        }
        internal RoadCall(GroundVehicle v,V spot,V stop){
            rendezvous=stop.ToGlobalPosition();
            vehicle=v;side=v.NetworkHQ;meet=spot.ToGlobalPosition();driver=Truck.DriverOf(v);
        }
        internal bool Add(Team g,V spot){
            if(started||g.inbound!=null||Flat(spot-meet.ToLocalPosition()).sqrMagnitude>65*65)return false;
            int row=0;
            while(row<teams.Length&&teams[row]!=null)row++;
            if(row==teams.Length||g.Booking(Seats())==0)return false;
            if(!g.Send(Instruction.Hold,null,default))return false;
            teams[row]=g;g.inbound=this;
            return true;
        }
        bool Ours()=>started&&vehicle&&vehicle.NetworkHQ==side&&!vehicle.disabled&&!vehicle.IsSlung()&&
            Flat(vehicle.GetDestination()-native).sqrMagnitude<=1f;
        internal void Cancel(Team g){
            for(int i=0;i<teams.Length;i++)if(teams[i]==g)teams[i]=null;
            if(g.inbound==this)g.inbound=null;
            if(!Active&&Ours()&&!vehicle.GetHoldPosition())vehicle.SetHoldPosition(true,true);
        }
        bool Finish(bool stop,bool mount){
            if(stop&&Ours()&&!vehicle.GetHoldPosition())vehicle.SetHoldPosition(true,true);
            for(int i=0;i<teams.Length;i++){
                var g=teams[i];teams[i]=null;
                if(g==null||g.inbound!=this)continue;
                g.inbound=null;
                if(mount&&g.MountTruck(vehicle))continue;
                g.heldUp=true;
            }
            return false;
        }
        internal bool Tick(float now){
            if(!Active)return false;
            if(now<sample)return true;
            sample=now+.149f;
            if(!Truck.CanOffer(vehicle)||vehicle.NetworkHQ!=side)return Finish(false,false);
            bool present=false;
            foreach(var g in teams)if(g!=null&&g.LiveSeats()>0)present=true;
            if(!present)return Finish(true,false);
            var here=vehicle.transform.position;
            var offset=Flat(meet.ToLocalPosition()-here);
            float d=offset.magnitude;
            if(!started){
                if(!Truck.Still(vehicle))return Finish(false,false);
                // Stop on the near side. Native pathfinding chooses its own
                // drivable point. Reject unrelated or unreachable destinations.
                var goal=rendezvous.ToLocalPosition();
                if(!Transport.Support(goal+V.up*64,132,out var hit,out _)||
                   hit.y<Datum.LocalSeaY+.05f)return Finish(false,false);
                vehicle.UnitCommand.SetDestination(hit.ToGlobalPosition(),true);
                native=vehicle.GetDestination();started=true;
                if(Flat(native.ToLocalPosition()-hit).sqrMagnitude>90*90)return Finish(true,false);
                lastGain=now;best=d;expires=now+Max(95,d*.6f);
                return true;
            }
            if(!Ours()||!brake&&vehicle.GetHoldPosition())return Finish(false,false);
            bool resting=Truck.Still(vehicle);
            if(!resting)still=-1;else if(still<0)still=now;
            float remaining=Flat(here-native.ToLocalPosition()).magnitude;
            if(!brake&&((remaining<(relocations==0?12:4)||relocations==0&&d<37)&&vehicle.transform.up.y>.962f||d<140&&resting&&now-still>2.3f)){
                vehicle.SetHoldPosition(true,true);brake=true;stoppedAt=now;
                native=vehicle.GetDestination();
            }
            if(brake){
                if(!vehicle.GetHoldPosition())return Finish(false,false);
                if(resting&&now-still>.35f){
                    // Track suspension finishes settling after the braking
                    // command. At a cambered edge the end seats can sink
                    // below a safe mounting height. Move before anyone climbs.
                    var layout=MotorLayout.Match(vehicle.definition.jsonKey);
                    if(layout!=null){
                        if(layout.entry==MotorLayout.Entry.Rail&&
                           (now-stoppedAt<2.35f||now-still<(vehicle.transform.up.y<.9995f?5.75f:1.24f)))return true;
                        // Give an enclosed carrier time to settle after braking downhill.
                        // A bouncing sill may briefly clear, then strike the bank.
                        bool slanted=layout.Inside&&vehicle.transform.up.y<.991f;
                        if(slanted&&now<expires&&(now-stoppedAt<2.7f||now-still<1.25f))return true;
                        bool clear=(!slanted||vehicle.transform.up.y>.969f)&&
                            Truck.CanReceive(vehicle,layout,layout.count-Seats());
                        if(!clear){
                            if(relocations>=2||now>expires)return Finish(false,false);
                            V forward=Flat(vehicle.transform.forward).normalized;
                            for(int i=0;i<8;i++){
                                float step=(i<2?22f:i<4?33f:i<6?43f:55f)*((i+relocations)%2==0?1:-1);
                                V aim=here+forward*step;
                                if(Flat(aim-meet.ToLocalPosition()).sqrMagnitude>136*136||
                                   !LandingRoutes.Parking(aim,out var site)||!LandingRoutes.DriveLeg(here,site))continue;
                                vehicle.UnitCommand.SetDestination(site.ToGlobalPosition(),true);
                                native=vehicle.GetDestination();brake=false;still=-1;relocations++;
                                lastGain=now;return true;
                            }
                            return Finish(false,false);
                        }
                    }
                    return Finish(false,d<175);
                }
            }
            if(d<best-2){lastGain=now;best=d;}
            else if(!brake&&now-lastGain>6f)NoteProgress(now,here);
            if(now>expires||now-lastGain>43)return Finish(true,false);
            return true;
        }
    }
}
