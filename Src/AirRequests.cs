using System.Collections.Generic;
using System.Text;
using Mirage;
using NuclearOption.Networking;
using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal static partial class AirNetwork {
        internal enum Command:byte { Field=1, Pilot, Board, Fire, Select, Lift, Escort, Release, Hoist, Group, Squad }
        const int MaxOrder=192;
        internal static int confirmed,declined;
        internal static string response;
        static ushort ticket;
        internal sealed partial class Peer {
            internal ushort last;
            internal readonly List<Team> orderTeams=new List<Team>(16);
            internal readonly List<GroundVehicle> orderCars=new List<GroundVehicle>(4);
            internal readonly HashSet<Team> chosen=new HashSet<Team>();
            internal readonly HashSet<GroundVehicle> cars=new HashSet<GroundVehicle>();
            internal float orderAfter;
        }
        static Packet Request(Command action){
            var p=uplink.Begin(epoch);p.B((int)action);p.H(++ticket);return p;
        }
        static void Submit(Packet p)=>p.Post(network.Client.Player,Kind.Action);
        static void WriteList(Packet p,HashSet<Team> groups,List<GroundVehicle> cars){
            p.B(groups?.Count??0);p.B(cars?.Count??0);
            if(groups!=null)foreach(var g in groups)p.U((uint)g.id);
            if(cars!=null)foreach(var v in cars)p.Id(v);
        }
        internal static bool Issue(Goal plan,HashSet<Team> teams,List<GroundVehicle> cars){
            if(!CanSend||teams==null||teams.Count+cars.Count>MaxOrder||teams.Count+cars.Count<1)return false;
            var p=Request(Command.Field);p.B((int)plan.task);p.B(plan.directFire?1:0);
            p.At(plan.marker.AsVector3());p.Id(plan.field);p.Id(plan.target);
            WriteList(p,teams,cars);Submit(p);return true;
        }
        static void Answer(Peer g,int stamp,bool ok,string note){
            if(string.IsNullOrEmpty(note))note=ok?"Order accepted":"Order unavailable";
            if(note.Length>128)note=note.Substring(0,128);
            var bytes=Encoding.UTF8.GetBytes(note);
            var m=g.reply.Begin(g.epoch);m.H(stamp);m.B(ok?1:0);
            for(int i=0;i<bytes.Length;i++)m.B(bytes[i]);
            m.Post(g.connection,Kind.Ack);
        }
        static void Receipt(ref Input p){
            ushort id=(ushort)p.H();bool ok=p.B()==1;
            if(!p.ok||p.Left==0||p.Left>512)return;
            var data=new byte[p.Left];for(int j=0;j<data.Length;j++)data[j]=(byte)p.B();
            response=Encoding.UTF8.GetString(data);
            if(ok)confirmed++;else declined++;
            if(id!=ticket||FieldOrders.Receipt(id,ok,response))return;
            var page=Flight.action?Flight.action.page:null;
            if(page!=null&&page.Visible)page.Show(response,!ok);
            else PilotNotice(response,ok);
        }
        static partial void PilotNotice(string message,bool ok);
        static partial void Orders(Peer peer,Player player,ref Input p){
            var kind=(Command)p.B();ushort id=(ushort)p.H();
            if(!p.ok||kind<Command.Field||kind>Command.Squad)return;
            if((ushort)(id-peer.last)>32767&&peer.last!=0||id==peer.last)return;
            peer.last=id;
            bool ok=false;string note="Invalid order";
            if(kind==Command.Field||kind==Command.Group||kind==Command.Squad){
                if(Time.unscaledTime<peer.orderAfter)note="Wait for the previous order";
                else{
                    peer.orderAfter=Time.unscaledTime+.085f;
                    ok=kind==Command.Squad?SquadRequest(peer,player,ref p,out note):
                       kind==Command.Group?GroupRequest(peer,player,ref p,out note):FieldOrder(peer,player,ref p,out note);
                }
            }else PilotOrder(peer,player,kind,ref p,ref ok,ref note);
            Answer(peer,id,ok,note);
        }
        static partial void PilotOrder(Peer g,Player player,Command kind,ref Input p,ref bool ok,ref string note);
        static bool ReadList(Peer g,ref Input p){
            int a=p.B(),b=p.B();
            g.orderTeams.Clear();g.orderCars.Clear();g.chosen.Clear();g.cars.Clear();
            if(!p.ok||a+b>MaxOrder||p.Left!=4*(a+b))return false;
            var f=Flight.action;
            for(int i=0;i<a;i++){
                int k=(int)p.U();
                if(!f||k<0||k>=f.groups.Count)return false;
                var t=f.groups[k];
                if(t==null||t.id!=k||t.faction!=g.side||!ConsolePage.Alive(t)||!g.chosen.Add(t))return false;
                g.orderTeams.Add(t);
            }
            for(int i=0;i<b;i++){
                var vehicle=Entity<GroundVehicle>(p.U());
                if(!vehicle||vehicle.NetworkHQ!=g.side||vehicle.disabled||!g.cars.Add(vehicle))return false;
                g.orderCars.Add(vehicle);
            }
            return p.Done;
        }
        static bool OnMap(V global){
            var level=LevelInfo.i;
            if(!level||!level.LoadedMapSettings)return false;
            var size=level.LoadedMapSettings.MapSize;
            return Abs(global.x)<=size.x*.5f&&Abs(global.z)<=size.y*.5f&&Abs(global.y)<15000;
        }
        static bool Ground(V global,out GlobalPosition result){
            result=default;
            if(!OnMap(global))return false;
            var at=new GlobalPosition(global).ToLocalPosition();at.y=Datum.LocalSeaY+12000;
            if(!Transport.Support(at,12200,out var hit,out _)||hit.y<=WaterManager.GetPositionOnWater(hit).y+.035f)return false;
            result=hit.ToGlobalPosition();return true;
        }
        static bool FieldOrder(Peer g,Player player,ref Input p,out string note){
            note="Select available friendly units";
            if(!player||!g.side||player.HQ!=g.side)return false;
            var task=(Directive)p.B();int focus=p.B();
            var at=p.At();uint field=p.U(),target=p.U();
            if(!p.ok||focus>1||task<Directive.Move||task>Directive.Embark||!ReadList(g,ref p))return false;
            int total=g.orderTeams.Count+g.orderCars.Count;
            if(total==0||focus==1&&task!=Directive.Attack||field!=0&&target!=0)return false;
            var plan=new Goal{task=task};
            if(task==Directive.Attack){
                if(field!=0){
                    var site=Entity<Airbase>(field);
                    if(focus!=0||!site||!site.center||site.disabled||site.AttachedAirbase||site.SavedAirbase==null||
                        !site.SavedAirbase.Capturable||site.CurrentHQ==g.side)return false;
                    plan.field=site;plan.marker=site.center.position.ToGlobalPosition();
                }else{
                    note="Contact unavailable";
                    var u=Entity<Unit>(target);
                    if(!u||u.disabled||u.NetworkHQ==g.side)return false;
                    var track=g.side.GetTrackingData(u.persistentID);
                    if(track==null)return false;
                    plan.target=u;plan.marker=track.GetPosition();
                    plan.priority=focus==1||Goal.FireFromHere(g.side,u);
                    plan.fixedPoint=!plan.priority;plan.directFire=focus==1;
                }
            }else if(task==Directive.Embark||task==Directive.Pickup){
                if(g.orderCars.Count>0||field!=0)return false;
                if(target!=0){
                    var vehicle=Entity<Unit>(target);
                    if(!vehicle||vehicle.disabled||vehicle.NetworkHQ!=g.side)return false;
                    if(task==Directive.Embark?!(vehicle is GroundVehicle):!(vehicle is Aircraft))return false;
                    plan.target=vehicle;
                }else if(task!=Directive.Embark)return false;
            }else{
                if(target!=0||field!=0)return false;
                if(task!=Directive.Hold){
                    note="Select dry ground";
                    if(!Ground(at,out plan.marker))return false;
                    plan.fixedPoint=true;
                }
            }
            if(!plan.priority&&(task==Directive.Move||task==Directive.Attack||task==Directive.Defend)){
                foreach(var t in g.orderTeams)if(t.truck!=null)foreach(var other in t.truck.row){
                    if(other==null||other==t||!ConsolePage.Alive(other)||g.chosen.Contains(other))continue;
                    note="Select all riders to drive";return false;
                }
            }
            int n=0;
            foreach(var t in g.orderTeams){
                if(plan.priority&&(t.truck!=null||!t.Released))continue;
                if(task==Directive.Pickup){
                    if(AirCargo.Collect(t,plan.target as Aircraft))n++;
                }else if(task==Directive.Embark){
                    if(plan.target is GroundVehicle v?t.ArrangeRide(v):t.truck!=null&&t.truck.Command(t,plan))n++;
                }else if(t.Task(plan))n++;
            }
            int drivers=0;
            if(g.orderCars.Count!=0&&!Flight.action)Flight.NewMap();
            foreach(var v in g.orderCars)if(Flight.action.DirectVehicle(v,g.side,plan,drivers,requester:player)){drivers++;n++;}
            note=n==0?(plan.priority?"No firing unit available":task==Directive.Pickup?"Check landing, bay and space":task==Directive.Embark?"Check ramp, seats and range":"No eligible unit or route"):
                (plan.priority?"FOCUS FIRE":task==Directive.Embark&&!plan.target?"UNLOAD":task.ToString().ToUpperInvariant())+"   "+n+" / "+total;
            return n>0;
        }
    }
}
