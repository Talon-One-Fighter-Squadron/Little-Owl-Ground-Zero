using System.Collections.Generic;
using NuclearOption.Networking;
using UnityEngine;

namespace AH16N.Airborne {
    internal sealed partial class Team {
        internal bool remoteInbound,remoteRide;
        internal uint remoteCar;
        internal int remoteSlots,remoteGun,remoteRounds=-1;
    }
    internal static partial class AirNetwork {
        internal struct Brief {
            internal Instruction order;
            internal Directive task;
            internal uint site,target,recall,car;
            internal int slots,rounds;
            internal int flags;
            internal GlobalPosition at;
            internal bool Same(in Brief b)=>order==b.order&&task==b.task&&site==b.site&&target==b.target&&recall==b.recall&&
                car==b.car&&slots==b.slots&&rounds==b.rounds&&flags==b.flags&&(at-b.at).sqrMagnitude<.5f;
        }
        internal sealed partial class Peer {
            internal readonly Dictionary<int,Brief> briefs=new Dictionary<int,Brief>(32);
            internal float nextBrief;
            partial void ClearExtra(){
                last=0;nextBrief=orderAfter=0;briefs.Clear();orderTeams.Clear();chosen.Clear();cars.Clear();orderCars.Clear();targets.Clear();
                roadRevision=0;roadSource=null;
                ClearCabins();
            }
            partial void ClearCabins();
        }
        static partial void SendExtras(Peer g,Player player,float now){
            Cabins(g,player,now);
            if(now<g.nextBrief||!Flight.action)return;
            g.nextBrief=now+.20f;
            RoadBrief(g,Flight.action);
            var m=g.changes.Begin(g.epoch);
            foreach(var team in Flight.action.groups){
                if(team.faction!=g.side||!ConsolePage.Alive(team))continue;
                var goal=team.assigned?team.landing:team.goal;
                bool show=goal.target&&g.side.GetTrackingData(goal.target.persistentID)!=null;
                int rounds=0;
                foreach(var p in team.members)if(p!=null&&p.state!=State.Gone)rounds+=p.stores.Total;
                var vehicle=team.truck?.mount??team.inbound?.vehicle;
                var s=new Brief{task=goal.task,at=goal.marker,site=Ref(goal.field),order=team.order,
                    car=Ref(vehicle),slots=vehicle?Truck.OpenSeats(vehicle):0,rounds=rounds,
                    target=show?Ref(goal.target):0,recall=team.recall?Ref(team.recall.plane):0,
                    flags=(team.working?1:0)|(team.heldUp?2:0)|(team.moving?4:0)|(team.formed?8:0)|
                        (team.secured?16:0)|(team.assigned?32:0)|(goal.fixedPoint?64:0)|(goal.priority?128:0)|
                    (goal.directFire?256:0)|(team.inbound!=null?512:0)|(team.truck!=null?1024:0)|
                    (team.pair==null?0:team.pair.cart?4096:2048)|(team.dismount?8192:0)|
                    (team.dismount&&team.truck?.ExitBlocked==true?16384:0)|(team.Following?32768:0)};
                if(g.briefs.TryGetValue(team.id,out var old)&&s.Same(old))continue;
                g.briefs[team.id]=s;
                if(m.Space<39){m.Post(g.connection,Kind.Order);m.Begin(g.epoch);}
                m.U((uint)team.id);m.B((int)s.task);m.B((int)s.order);m.H(s.flags);
                m.U(s.site);m.U(s.target);m.U(s.recall);m.At(s.at.AsVector3());
                m.U(s.car);m.B(s.slots);m.H(s.rounds);
            }
            if(m.used>4)m.Post(g.connection,Kind.Order);
        }
        static partial void Cabins(Peer g,Player player,float now);
        static void Briefs(ref Input p){
            while(p.Left>=39){
                uint id=p.U();var task=(Directive)p.B();var order=(Instruction)p.B();int flags=p.H();
                uint site=p.U(),target=p.U(),carrier=p.U();var at=p.At();
                uint car=p.U();int slots=p.B(),rounds=p.H();
                if(!p.ok||!units.TryGetValue(id,out var t)||Ref(t.faction)!=sideId)continue;
                t.order=order;t.working=(flags&1)!=0;t.heldUp=(flags&2)!=0;t.moving=(flags&4)!=0;
                t.formed=(flags&8)!=0;t.secured=(flags&16)!=0;t.assigned=(flags&32)!=0;
                t.remoteInbound=(flags&512)!=0;t.remoteRide=(flags&1024)!=0;
                t.remoteCar=car;t.remoteSlots=slots;t.remoteGun=(flags>>11)&3;
                t.remoteRounds=rounds;t.dismount=(flags&8192)!=0;t.remoteExitBlocked=(flags&16384)!=0;
                t.remoteFollowing=(flags&32768)!=0;
                t.goal=new Goal{task=task,field=Entity<Airbase>(site),target=Entity<Unit>(target),
                    marker=new GlobalPosition(at),fixedPoint=(flags&64)!=0,priority=(flags&128)!=0,directFire=(flags&256)!=0};
                if(t.assigned)t.landing=t.goal;
                t.recall=carrier==0?null:AirCargo.LiftDeck(Entity<Aircraft>(carrier));
            }
        }
    }
}
