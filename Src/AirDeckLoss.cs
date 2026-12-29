namespace AH16N.Airborne {
    internal sealed partial class Deck {
        bool wreckCleared;
        // A disabled aircraft can keep the rack alive until wreck despawn.
        // Loss of the pilot, local simulation, ramp or rigidbody alone does
        // not end a journey. Only the server retires actual seat occupants.
        internal bool ClearWreck(){
            if(wreckCleared)return true;
            if(!live||mirrored||disposed||!plane||!plane.disabled||!plane.IsServer||!AirNetwork.Authority)return false;
            wreckCleared=true;
            Withdraw();
            ReleaseLine();RestoreRampTravel();
            queued=inTransit=climbing=0;
            stopped=walkOut=returning=allRequested=roping=false;
            status="EMPTY";
            if(owl)owl.ClearBenchWreck();
            else{
                for(int i=0;i<seats.Length;i++){
                    var p=seats[i];seats[i]=null;
                    if(p==null||p.on!=this)continue;
                    p.health=0;p.slot=-1;p.Dispose();
                }
                aboard=0;
            }
            // Leave native cargo and wreck mass to the existing teardown.
            return true;
        }
    }
}
namespace AH16N {
    internal sealed partial class Transport {
        internal void ClearBenchWreck(){
            // Finish hands riders already on a rope to Loose. Like a prior
            // crash ejection, that removes their Rider from the bench. Their
            // eventual landing callback owns the original slot until impact.
            if(active)Finish();
            ForgetCapture();collecting=canCollect=stowing=false;
            for(int i=0;i<riders.Length;i++){
                var p=squad.seats[i];
                if(p==null||p.on!=squad||riders[i]!=p.rig)continue;
                var seat=roster[i];
                DropTrack(seat);seat.member=null;seat.health=seat.seatTime=0;seat.rounds=0;
                riders[i]=null;
                LoseOwl(i);p.Dispose();
            }
            if((bool)passive.GetValue(team)){
                air.ModifyCaptureStrength(-System.Convert.ToSingle(strength.GetValue(team)));
                passive.SetValue(team,false);
            }
            SyncPassengers(0,"EMPTY",PayloadMass,false,false);
        }
    }
}
