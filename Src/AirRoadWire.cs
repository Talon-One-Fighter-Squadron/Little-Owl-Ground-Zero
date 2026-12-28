using System.Collections.Generic;

namespace AH16N.Airborne {
    internal static partial class AirNetwork {
        internal sealed partial class Peer {
            internal Flight roadSource;
            internal uint roadRevision;
        }
        struct RoadView {
            internal uint target;
            internal bool parked;
            internal GlobalPosition to;
        }
        static readonly Dictionary<uint,RoadView> roadView=new Dictionary<uint,RoadView>(16);

        // Reliable replacement on dispatch changes only. No pose updates,
        // enemy locations, or scanning the global vehicle registry.
        static void RoadBrief(Peer peer,Flight flight){
            if(peer.roadSource==flight&&peer.roadRevision==flight.roadRevision)return;
            peer.roadSource=flight;peer.roadRevision=flight.roadRevision;
            var p=peer.changes.Begin(peer.epoch);p.B(1);
            foreach(var d in flight.directions){
                var car=d.car;
                if(d.owner!=peer.side||!car||car.disabled||car.NetworkHQ!=peer.side||car.NetId==0)continue;
                uint target=0;
                if(flight.marked.TryGetValue(car,out var u)&&u&&!u.disabled&&u.NetworkHQ&&u.NetworkHQ!=peer.side&&
                   peer.side.GetTrackingData(u.persistentID)!=null)target=Ref(u);
                if(d.park&&target==0)continue;
                if(p.Space<21){p.Post(peer.connection,Kind.Road);p.Begin(peer.epoch);p.B(0);}
                p.Id(car);p.U(target);p.B(d.park?1:0);
                if(!d.park)p.At(d.destination.AsVector3());
            }
            // An empty first packet clears the last order after Hold or loss.
            p.Post(peer.connection,Kind.Road);
        }
        static void ReadRoad(ref Input p){
            int reset=p.B();
            if(!p.ok||reset>1)return;
            if(reset==1)roadView.Clear();
            while(p.Left>=9){
                uint id=p.U(),target=p.U();int parked=p.B();
                var to=parked==0?new GlobalPosition(p.At()):default;
                if(!p.ok||id==0||parked>1)return;
                roadView[id]=new RoadView{target=target,to=to,parked=parked!=0};
            }
        }
        internal static Unit RoadTarget(Flight f,GroundVehicle car){
            if(!Client)return f.marked.TryGetValue(car,out var u)?u:null;
            return roadView.TryGetValue(car.NetId,out var d)?Entity<Unit>(d.target):null;
        }
        internal static bool RoadEnd(Flight f,GroundVehicle car,out GlobalPosition to){
            to=default;
            if(!car||car.disabled||car.GetHoldPosition())return false;
            if(Client){
                if(!roadView.TryGetValue(car.NetId,out var d)||d.parked)return false;
                to=d.to;return true;
            }
            foreach(var order in f.directions)if(order.car==car&&!order.park){
                to=order.destination;return true;
            }
            return false;
        }
    }
}
