using UnityEngine;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal static partial class AirNetwork {
        internal sealed partial class Peer {
            internal uint coverEpoch;
            internal int coverRevision,coverCount;
            internal ulong[] sentCover;
        }
    }

    internal static partial class FieldBarricade {
        // The ground handoff is at .45 * 1.65 seconds. Round on the correct
        // side of that boundary so a fresh snapshot cannot undo a handoff.
        const int GroundMs=743,CompleteMs=1650;
        internal static void Frame(AirNetwork.Peer peer){
            if(peer.coverEpoch==peer.epoch&&peer.coverRevision==revision)return;
            if(screens.Count>Limit)return;
            // A new membership starts with an empty client scene.
            if(peer.coverEpoch!=peer.epoch)peer.coverCount=0;
            peer.coverEpoch=peer.epoch;peer.coverRevision=revision;
            int count=0;
            bool dirty=false;
            for(int i=0;i<screens.Count;i++){
                var s=screens[i];
                bool own=s.side==peer.side;
                if(!own&&!s.placed)continue;
                // The pose is fixed for a serial. Cache only what this peer
                // can see so even a packet is not sent for an unseen start.
                if(peer.sentCover==null)peer.sentCover=new ulong[Limit];
                ulong stamp=((ulong)s.serial<<32)|(own?(uint)s.owner:0u)|(s.placed?0x80000000u:0u);
                if(count>=peer.coverCount||peer.sentCover[count]!=stamp){
                    peer.sentCover[count]=stamp;
                    dirty=true;
                }
                count++;
            }
            if(!dirty&&count==peer.coverCount)return;
            peer.coverCount=count;
            // Epoch, subtype and count, then 26 bytes per row. At most 630 bytes.
            var m=peer.reply.Begin(peer.epoch);
            m.B(3);m.B(count);
            float clock=Time.time;
            for(int i=0;i<screens.Count;i++){
                var s=screens[i];
                bool own=s.side==peer.side;
                if(!own&&!s.placed)continue;
                int ms=RoundToInt(Clamp(clock-s.start,0f,1.65f)*1000f);
                m.U(own?(uint)s.owner:0u);m.U(s.serial);
                m.H(s.placed?Max(GroundMs,ms):Min(GroundMs-1,ms));
                m.At(s.spot.AsVector3());m.Turn(s.facing);
            }
            m.Post(peer.connection,AirNetwork.Kind.Signals);
        }

        struct CoverRow {
            internal int owner,ms;
            internal uint serial;
            internal GlobalPosition spot;
            internal Q facing;
        }
        static readonly CoverRow[] incomingCover=new CoverRow[Limit];
        internal static void Receive(ref AirNetwork.Input p){
            // AirSession has already checked the authenticated sender, epoch
            // and local faction. Validate every row before changing the scene.
            int count=p.B();
            if(!p.ok||count>Limit||p.Left!=count*26)return;
            for(int i=0;i<count;i++){
                var row=new CoverRow{owner=(int)p.U(),serial=p.U(),ms=p.H(),
                    spot=new GlobalPosition(p.At()),facing=p.Turn()};
                if(!p.ok||row.owner<0||row.serial==0||row.ms>CompleteMs||
                   row.owner==0&&row.ms<GroundMs||(row.facing*Vector3.up).y<=0)return;
                for(int j=0;j<i;j++)
                    if(incomingCover[j].serial==row.serial||row.owner!=0&&incomingCover[j].owner==row.owner)return;
                incomingCover[i]=row;
            }
            if(!p.Done)return;
            if(count>0&&!Flight.action)Flight.NewMap();
            for(int i=0;i<count;i++){
                var row=incomingCover[i];
                Apply(i,row.owner,row.serial,row.ms*.001f,row.spot,row.facing);
            }
            Trim(count);
        }
    }
}
