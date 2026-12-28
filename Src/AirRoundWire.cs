using UnityEngine;
namespace AH16N.Airborne {
    internal static partial class AirNetwork {
        // The native spawn precedes this hint on Mirage's ordered channel.
        // No coordinates, target id or new projectile are relayed.
        internal static void AnnounceRound(Missile round,Unit owner){
            if(peers.Count==0||!round||!round.IsServer||round.NetId==0||!owner)return;
            foreach(var peer in peers){
                if(!peer.ready||!peer.side)continue;
                if(peer.side!=owner.NetworkHQ&&peer.side.GetTrackingData(owner.persistentID)?.Observed()!=true)continue;
                var p=peer.reply.Begin(peer.epoch);
                p.B(5);p.Id(round);p.Post(peer.connection,Kind.Effect);
            }
        }
        static void DisplayRound(ref Input p){
            var shot=Entity<Missile>(p.U());
            if(!p.Done||!shot||shot.IsServer||shot.disabled||!shot.definition)return;
            if(shot.definition==Sentry.AntiTankRound())JavelinFlight.Display(shot);
            else if(shot.definition==AirWatch.Round()){
                var muzzle=shot.transform.position-shot.transform.forward*AirWatch.SpawnOffset;
                ShoulderRound.Show(shot,muzzle,shot.owner&&shot.owner.rb?shot.owner.rb.GetPointVelocity(muzzle):Vector3.zero);
            }
        }
    }
}
