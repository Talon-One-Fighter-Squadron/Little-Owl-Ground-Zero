using System.Collections.Generic;
using System.Text;
using NuclearOption.Networking;
using UnityEngine;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal sealed partial class Deck {
        internal bool remoteCounts,remoteRamp;
    }
    internal static partial class AirNetwork {
        internal static readonly List<Deck> liveDecks=new List<Deck>(12);
        internal static void TrackDeck(Deck d){if(!liveDecks.Contains(d))liveDecks.Add(d);}
        internal static void ForgetDeck(Deck d){if(liveDecks.Count!=0)liveDecks.Remove(d);}
        internal struct CabinState {
            internal uint uid;
            internal int count,aboard,open,queued,transit,reserved,sent,climb,flags;
            internal Instruction order;
            internal float weight;
            internal string status;
            internal Deck deck;
            internal bool Equal(in CabinState d)=>deck==d.deck&&count==d.count&&aboard==d.aboard&&open==d.open&&
                queued==d.queued&&transit==d.transit&&reserved==d.reserved&&sent==d.sent&&climb==d.climb&&
                flags==d.flags&&order==d.order&&weight==d.weight&&status==d.status;
            internal void Write(Packet m){
                m.U(uid);m.B(count);m.B(aboard);m.B(open);m.B(queued);m.B(transit);m.B(reserved);
                m.H(sent);m.B(climb);m.H(flags);m.B((int)order);m.F(weight);
                if(!string.IsNullOrEmpty(status)){
                    var b=Encoding.UTF8.GetBytes(status);
                    for(int i=0;i<b.Length&&i<350;i++)m.B(b[i]);
                }
            }
            internal bool Read(ref Input p){
                count=p.B();aboard=p.B();open=p.B();queued=p.B();transit=p.B();reserved=p.B();
                sent=p.H();climb=p.B();flags=p.H();order=(Instruction)p.B();weight=p.F();
                if(!p.ok||p.Left>350||count==0||count>64||aboard>count||queued>64||transit>64||
                    open>64||reserved>count||climb>count||order>Instruction.Ride||Abs(weight)>20000)return false;
                var b=new byte[p.Left];
                for(int i=0;i<b.Length;i++)b[i]=(byte)p.B();
                status=Encoding.UTF8.GetString(b);return p.Done;
            }
        }
        internal sealed partial class Peer {
            internal readonly Dictionary<uint,CabinState> payloads=new Dictionary<uint,CabinState>();
            internal readonly List<uint> cleared=new List<uint>();
            internal float cabinAt;
            partial void ClearCabins(){
                payloads.Clear();cleared.Clear();cabinAt=0;
                ClearPilotOrders();
            }
            partial void ClearPilotOrders();
        }
        static partial void Cabins(Peer g,Player player,float now){
            ExtraFrames(g,player,now);
            if(now<g.cabinAt)return;
            g.cabinAt=now+.175f;
            foreach(var e in g.payloads){
                var d=e.Value.deck;
                if(d&&!d.disposed&&d.plane&&d.plane.NetId==e.Key&&d.plane.NetworkHQ==g.side)continue;
                g.cleared.Add(e.Key);
            }
            foreach(uint gone in g.cleared){
                g.payloads.Remove(gone);var drop=g.changes.Begin(g.epoch);drop.U(gone);
                drop.Post(g.connection,Kind.Load);
            }
            g.cleared.Clear();
            for(int i=liveDecks.Count-1;i>=0;i--){
                var d=liveDecks[i];
                if(!d||d.disposed){liveDecks.RemoveAt(i);continue;}
                var a=d.plane;
                if(!a||!a.networked||!a.IsServer||a.NetId==0||a.NetworkHQ!=g.side||d.seats==null)continue;
                bool owl=d.owl;
                int room=AirCargo.OpenAirSeats(a,out bool landed);
                var state=new CabinState{uid=a.NetId,deck=d,count=d.seats.Length,aboard=d.aboard,open=room,
                    queued=d.queued,transit=d.inTransit,reserved=d.reserved,sent=d.sent,climb=d.climbing,
                    flags=(owl?1:0)|(landed?2:0)|(d.stopped?4:0)|(d.walkOut?8:0)|(d.roping?16:0)|
                        (d.recoveryRig?32:0)|(d.returning?64:0)|(d.allRequested?128:0)|
                        (d.queued+d.inTransit>0||d.climbing>0?256:0)|(owl&&d.owl.PickingUp?512:0)|
                        (owl&&d.owl.Dropping?1024:0)|(d.carriedOwl!=null&&d.carriedOwl.released?2048:0),
                    order=d.order,weight=owl?d.owl.PayloadMass:d.removed,status=owl?d.owl.Status:d.status};
                if(g.payloads.TryGetValue(a.NetId,out var old)&&old.Equal(state))continue;
                g.payloads[a.NetId]=state;
                var m=g.changes.Begin(g.epoch);state.Write(m);m.Post(g.connection,Kind.Load);
            }
        }
        static partial void ExtraFrames(Peer g,Player player,float now);
        static readonly Dictionary<uint,CabinState> latestLoad=new Dictionary<uint,CabinState>();
        static readonly List<uint> pendingDecks=new List<uint>();
        static float retryCabin;
        internal static bool RemoteSeats(Aircraft a,out bool stopped,out int open){
            stopped=false;open=0;
            if(!a||a.disabled||!latestLoad.TryGetValue(a.NetId,out var info))return false;
            stopped=(info.flags&2)!=0;open=info.open;return true;
        }
        static partial void ExtraMessage(Kind k,ref Input p){
            if(k!=Kind.Load){OtherMessage(k,ref p);return;}
            var state=new CabinState{uid=p.U()};
            if(!p.ok||state.uid==0)return;
            if(p.Done){latestLoad.Remove(state.uid);pendingDecks.Remove(state.uid);return;}
            if(!state.Read(ref p))return;
            latestLoad[state.uid]=state;
            if(ApplyLoad(state))pendingDecks.Remove(state.uid);
            else if(!pendingDecks.Contains(state.uid))pendingDecks.Add(state.uid);
        }
        static partial void OtherMessage(Kind k,ref Input p);
        static bool ApplyLoad(in CabinState s){
            var a=Entity<Aircraft>(s.uid);
            if(!a||!a.networked||!a.weaponManager||!a.NetworkHQ||a.NetworkHQ.NetId!=sideId)return false;
            var d=AirCargo.LiftDeck(a);
            if(!d&&(s.flags&32)!=0&&s.count==Cabin.Find(a)?.Limit)
                AirCargo.PrepareEmpty(a,AirCargo.BayOf(a),out d);
            if(!d||!d.live||d.disposed||d.seats==null||((s.flags&1)!=0)!=(bool)d.owl)return false;
            if(s.open>(d.owl?8:d.cabin.Limit))return false;
            if(d.seats.Length!=s.count&&!d.ExtendSeats(s.count,true))return false;
            d.StartMirror();
            bool notify=d.remoteCounts&&d.status!=s.status&&GameManager.IsLocalAircraft(a);
            d.remoteCounts=true;d.aboard=s.aboard;d.reserved=s.reserved;
            if(d.queued==0&&s.queued>0)d.signal=Time.time;
            d.queued=s.queued;d.inTransit=s.transit;d.sent=s.sent;d.climbing=s.climb;
            d.stopped=(s.flags&4)!=0;d.walkOut=(s.flags&8)!=0;d.roping=(s.flags&16)!=0;
            d.returning=(s.flags&64)!=0;d.allRequested=(s.flags&128)!=0;d.remoteRamp=(s.flags&256)!=0;
            d.order=s.order;
            if(d.owl){
                d.status=s.status;
                d.owl.SyncPassengers(s.aboard,s.status,s.weight,(s.flags&512)!=0,(s.flags&1024)!=0);
            }else{
                if((s.flags&2048)!=0)d.carriedOwl?.Arrived();
                if(Abs(d.removed-s.weight)>.002f)d.Payload(s.weight-d.removed);
                d.Notify(s.status,notify);
            }
            return true;
        }
        static partial void ClientTick(float now){
            ClientExtras(now);
            if(pendingDecks.Count==0||now<retryCabin)return;
            retryCabin=now+.24f;
            for(int j=pendingDecks.Count-1;j>=0;j--){
                if(!latestLoad.TryGetValue(pendingDecks[j],out var s)||ApplyLoad(s))pendingDecks.RemoveAt(j);
            }
        }
        static partial void ClientExtras(float now);
        static partial void ClearExtras(){
            pilots.Clear();pendingDecks.Clear();latestLoad.Clear();retryCabin=0;
            confirmed=declined=0;response=null;ticket=0;ClearVisuals();
        }
        static partial void ClearVisuals();
    }
}
namespace AH16N {
    internal sealed partial class Transport {
        internal bool Dropping=>active;
        internal float PayloadMass=>team?System.Convert.ToSingle(load.GetValue(team)):0;
        internal void SyncPassengers(int seats,string state,float kg,bool picking,bool dropping){
            if(!team||!air||!squad)return;
            if(hp!=null&&Abs(PayloadMass-kg)>.002f){
                hp.ModifyMass(kg-PayloadMass);
                load.SetValue(team,kg);
            }
            if(team.ammo!=seats){
                team.ammo=seats;strength.SetValue(team,(float)seats);
                RefreshPassengers();
            }
            if(dropping&&(bool)passive.GetValue(team)){
                air.ModifyCaptureStrength(-System.Convert.ToSingle(strength.GetValue(team)));
                passive.SetValue(team,false);
            }
            Status=state;collecting=picking;
        }
    }
}
