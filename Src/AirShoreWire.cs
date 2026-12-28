namespace AH16N.Airborne {
    internal static partial class AirNetwork {
        // UnitStorage animates its doors locally. Share only the open signal
        // while our landing party is unloading. Stock doors close by themselves.
        internal static void OpenRamp(Ship ship){
            if(!ship||!ship.IsServer||ship.NetId==0)return;
            foreach(var peer in peers){
                if(!peer.ready||!peer.side)continue;
                if(peer.side!=ship.NetworkHQ&&peer.side.GetTrackingData(ship.persistentID)?.Observed()!=true)continue;
                var p=peer.reply.Begin(peer.epoch);
                p.B(3);p.Id(ship);p.Post(peer.connection,Kind.Effect,false);
            }
        }
        static partial void OtherGear(int code,ref Input p){
            if(code!=3){ListenSupplement(code,ref p);return;}
            var ship=Entity<Ship>(p.U());
            if(!p.Done||!ship||ship.IsServer||ship.disabled||!ship.definition||ship.definition.jsonKey!=Cabin.Shore.key)return;
            var store=ship.GetComponentInChildren<UnitStorage>();
            if(store&&AirCargo.Landing(store)==ship)store.OpenDoors();
        }
        static partial void ListenSupplement(int code,ref Input p);
    }
}
