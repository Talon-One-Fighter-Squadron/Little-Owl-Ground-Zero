using System.Collections.Generic;
using System.Text;
using NuclearOption.Networking;
using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
namespace AH16N.Airborne {
    internal static partial class AirNetwork {
        internal struct PilotView {
            internal uint id;
            internal int flags,aboard,room,freight;
            internal float onward;
            internal GlobalPosition mark;
            internal string phase;
            internal bool capable=>(flags&1)!=0;
            internal bool busy=>(flags&2)!=0;
            internal bool escort=>(flags&4)!=0;
            internal bool mapping=>(flags&8)!=0;
            internal bool collecting=>(flags&16)!=0;
            internal bool canLoad=>(flags&32)!=0;
            internal bool hasNext=>(flags&64)!=0;
            internal bool incomplete=>(flags&128)!=0;
            internal bool unsafeZone=>(flags&256)!=0;
            internal bool marker=>(flags&512)!=0;
            internal bool Same(in PilotView v)=>flags==v.flags&&aboard==v.aboard&&room==v.room&&freight==v.freight&&
                phase==v.phase&&onward==v.onward&&(mark-v.mark).sqrMagnitude<1;
            internal static PilotView Describe(Aircraft a,SortiePilot flight,AirEscort escort){
                var v=new PilotView{id=a.NetId};
                var d=AirCargo.LiftDeck(a);
                if(AirCargo.LiftCapable(a)){
                    v.flags=1;v.room=AirCargo.AirRoom(a,d);
                    v.freight=AirCargo.FreightCount(AirCargo.BayOf(a));
                }
                v.aboard=d?d.aboard:0;
                if(escort){
                    v.flags|=2|4;v.phase=escort.label;v.mark=escort.anchor;
                }else if(flight){
                    v.flags|=2;v.phase=flight.phase;
                    if(flight.mapOrder){
                        v.flags|=8|(flight.collectingFlight?16:0)|(flight.CanLoad?32:0)|(flight.hasNext?64:0)|
                            (flight.incomplete?128:0)|(flight.noSafeSite?256:0)|(flight.TryMarker(out v.mark)?512:0);
                        v.onward=flight.onwardAt;
                    }
                }
                return v;
            }
            internal void Put(Packet m){
                m.U(id);m.H(flags);m.B(aboard);m.B(room);m.B(freight);
                m.F(onward>0?Max(.01f,onward-Time.time):0);
                if(marker||escort)m.At(mark.AsVector3());
                if(string.IsNullOrEmpty(phase)){m.B(0);return;}
                var bytes=Encoding.UTF8.GetBytes(phase);m.B(Min(bytes.Length,160));
                for(int i=0;i<bytes.Length&&i<160;i++)m.B(bytes[i]);
            }
        }
        internal static readonly Dictionary<uint,PilotView> pilots=new Dictionary<uint,PilotView>();
        internal static PilotView ViewPilot(Aircraft a,SortiePilot job,AirEscort guard){
            if(!a)return default;
            if(!Client)return PilotView.Describe(a,job,guard);
            return pilots.TryGetValue(a.NetId,out var v)?v:default;
        }
        internal sealed partial class Peer {
            internal sealed class Description {
                internal PilotView value;
                internal int valid;
            }
            internal readonly Dictionary<uint,Description> flights=new Dictionary<uint,Description>();
            internal float flightAt,commandDue;
            partial void ClearPilotOrders(){
                flightAt=commandDue=0;flights.Clear();ResetEffects();
            }
            partial void ResetEffects();
        }
        static partial void ExtraFrames(Peer g,Player player,float now){
            EmitEffects(g,player,now);
            if(now<g.flightAt)return;
            g.flightAt=now+.48f;
            var m=g.changes.Begin(g.epoch);
            foreach(var a in UnitRegistry.allAircraft){
                if(!AirCargo.FriendlyPilot(a,g.side)||a.NetId==0)continue;
                var next=PilotView.Describe(a,a.GetComponent<SortiePilot>(),a.GetComponent<AirEscort>());
                if(g.flights.TryGetValue(next.id,out var old)){
                    old.valid=g.tick;
                    if(old.value.Same(next))continue;
                }else{
                    old=new Peer.Description{valid=g.tick};g.flights[next.id]=old;
                }
                old.value=next;
                if(m.Space<190){m.Post(g.connection,Kind.Area);m.Begin(g.epoch);}
                next.Put(m);
            }
            g.cleared.Clear();
            foreach(var entry in g.flights)if(entry.Value.valid!=g.tick)g.cleared.Add(entry.Key);
            foreach(var id in g.cleared){
                g.flights.Remove(id);
                if(m.Space<6){m.Post(g.connection,Kind.Area);m.Begin(g.epoch);}
                m.U(id);m.H(65535);
            }
            g.cleared.Clear();
            if(m.used>4)m.Post(g.connection,Kind.Area);
        }
        static partial void EmitEffects(Peer g,Player player,float now);
        static partial void OtherMessage(Kind k,ref Input p){
            if(k!=Kind.Area){ListenEffect(k,ref p);return;}
            while(p.Left>=6){
                var v=new PilotView{id=p.U(),flags=p.H()};
                if(v.flags==65535){pilots.Remove(v.id);continue;}
                v.aboard=p.B();v.room=p.B();v.freight=p.B();
                float secs=p.F();v.onward=secs>0?Time.time+secs:0;
                if(v.marker||v.escort)v.mark=new GlobalPosition(p.At());
                int n=p.B();if(n>p.Left)return;
                if(n>0){
                    var b=new byte[n];
                    for(int i=0;i<n;i++)b[i]=(byte)p.B();
                    v.phase=Encoding.UTF8.GetString(b);
                }
                if(!p.ok||v.id==0)return;
                pilots[v.id]=v;
                if(v.mapping&&!Flight.action)Flight.NewMap();
            }
        }
        static partial void ListenEffect(Kind k,ref Input p);
        internal static bool DirectPilot(int choice,Aircraft aircraft,GlobalPosition location,HashSet<Team> teams,List<GroundVehicle> vehicles){
            if(!CanSend||!aircraft||!pilots.ContainsKey(aircraft.NetId)||choice<1||choice>6)return false;
            var order=choice<=3?Command.Lift:choice==4?Command.Board:choice==5?Command.Escort:Command.Release;
            var group=choice==6||choice==3?null:teams;
            var cars=choice==5?vehicles:null;
            if((group?.Count??0)+(cars?.Count??0)>MaxOrder)return false;
            var p=Request(order);
            p.Id(aircraft);
            if(order==Command.Lift){p.B(choice);p.At(location.AsVector3());}
            WriteList(p,group,cars);Submit(p);return true;
        }
        static partial void HeloOrder(Peer g,Command kind,ref Input p,ref bool ok,ref string note){
            var a=Entity<Aircraft>(p.U());
            note="Choose a friendly AI helicopter";
            if(!p.ok||!AirCargo.FriendlyPilot(a,g.side))return;
            int choice=0;V marker=default;
            if(kind==Command.Lift){
                choice=p.B();marker=p.At();
                if(choice<1||choice>3||!p.ok)return;
            }
            if(!ReadList(g,ref p)||kind!=Command.Escort&&g.orderCars.Count!=0)return;
            var now=Time.unscaledTime;
            if(now<g.commandDue){note="Wait for the previous order";return;}
            g.commandDue=now+(kind==Command.Lift?.35f:.095f);
            switch(kind){
                case Command.Lift:
                    note="Select dry, level ground";
                    if(!OnMap(marker))return;
                    V pos=new GlobalPosition(marker).ToLocalPosition();pos.y=Datum.LocalSeaY+12000;
                    if(!Physics.Raycast(pos,V.down,out var hit,12200,PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore)||
                        hit.point.y<=WaterManager.GetPositionOnWater(hit.point).y+.24f)return;
                    if(!Flight.action)Flight.NewMap();
                    ok=SortiePilot.Route(a,g.side,hit.point.ToGlobalPosition(),choice!=3,choice==1,out note,
                        g.chosen.Count!=0?new HashSet<Team>(g.chosen):null);return;
                case Command.Board:
                    int count=a.TryGetComponent<SortiePilot>(out var job)&&job.mapOrder?job.BoardSelected(g.chosen):0;
                    ok=count>0;note=ok?"Boarding "+count+(count==1?" team":" teams"):"Check range and spare seats";return;
                case Command.Escort:
                    if(g.orderTeams.Count+g.orderCars.Count!=1)return;
                    ok=AirEscort.Pin(a,g.side,g.orderTeams.Count==1?g.orderTeams[0]:null,g.orderCars.Count==1?g.orderCars[0]:null,out note);return;
                case Command.Release:
                    if(g.chosen.Count!=0)return;
                    if(a.TryGetComponent<SortiePilot>(out var task)&&task.mapOrder){
                        task.ReleaseFlight();ok=true;note="Release when ramp is clear";
                    }else if(a.TryGetComponent<AirEscort>(out var guard)){
                        guard.Release();ok=true;note="Escort released";
                    }else note="No active map order";
                    return;
            }
        }
    }
}
