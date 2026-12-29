using System.Collections.Generic;
using NuclearOption.Networking;
using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal static partial class AirNetwork {
        internal sealed partial class Peer {
            internal uint signalEpoch;
            internal int signalRevision,signalReleases;
            internal float nextSignals;
            internal readonly List<int> sentTools=new List<int>(8);
            internal readonly List<uint> sentMarkers=new List<uint>(8);
        }
    }
    internal static partial class FieldSignals {
        // Full snapshots contain only equipped friendly people. The existing
        // pose stream already carries both hands and the shoulder rotations.
        // Independent reliable marker events survive a change of controller.
        static readonly AirNetwork.Packet packet=new AirNetwork.Packet();
        struct Report {
            internal int owner,number,range,stock,colour,receivers;
            internal float release;
            internal uint unit,second,third;
            internal Response state;
        }
        static readonly List<Report> snapshots=new List<Report>(8);
        static float refresh;
        static void ForgetNetwork(){
            ClearPilotCodes();
            snapshots.Clear();refresh=0;
            waiting.Clear();hostSide=null;hostDue=0;
        }
        // Use the same position and terrain test for guests and the host.
        // Resolve the active seat or foot controller once per visibility pass.
        struct MarkerSight {
            bool tried,valid;
            V eye;
            internal bool Clear(Player player,FactionHQ side,Marker e){
                if(!tried){
                    tried=true;
                    var observer=FieldControl.Viewer(player);
                    if(observer!=null){
                        if(!FieldReady(observer)||observer.team.faction!=side)return false;
                        eye=FieldStand.IsRemote(observer)?FieldStand.Origin(observer):observer.DirectEye;
                    }else{
                        var plane=FieldGunner.Viewer(player)??player.Aircraft;
                        if(!plane||plane.disabled||plane.NetworkHQ!=side)return false;
                        eye=plane.transform.position;
                    }
                    valid=true;
                }
                if(!valid)return false;
                V point=e.end.ToLocalPosition()+V.up*(e.tool==Smoke?3f:.14f);
                float range=e.tool==Smoke?3900:e.tool==Infrared?1250:280;
                return (eye-point).sqrMagnitude<=range*range&&AirWatch.Clear(eye,point);
            }
        }
        static int releaseRevision;
        const float SightInterval=.121f;
        static FactionHQ hostSide;
        static float hostDue;
        static bool Hidden(FactionHQ side,Marker e)=>side&&e.side!=side&&!e.hostSeen;
        static FactionHQ LocalSight(float clock){
            if(!AirNetwork.Host)return null;
            var side=GameManager.GetLocalPlayer<Player>(out var player)&&player?player.HQ:null;
            if(hostSide!=side){
                hostSide=side;hostDue=0;
                for(int i=0;i<markers.Count;i++)markers[i].hostSeen=false;
            }
            if(!side||Time.unscaledTime<hostDue)return side;
            hostDue=Time.unscaledTime+SightInterval;
            var sight=new MarkerSight();
            for(int i=0;i<markers.Count;i++){
                var e=markers[i];
                if(!Hidden(side,e)||e.cocked||clock-e.released<e.duration)continue;
                e.hostSeen=sight.Clear(player,side,e);
            }
            return side;
        }
        static void SendTools(AirNetwork.Peer peer){
            int count=0;
            bool changed=false;
            var cache=peer.sentTools;
            for(int i=0;i<active.Count;i++){
                var k=active[i];
                if(k.side!=peer.side)continue;
                if(count>=cache.Count){cache.Add(k.serial);changed=true;}
                else if(cache[count]!=k.serial){cache[count]=k.serial;changed=true;}
                count++;
            }
            if(cache.Count>count){cache.RemoveRange(count,cache.Count-count);changed=true;}
            if(!changed)return;
            // Normal entries remain 16 bytes. Multi-track entries encode
            // Paint in the tool flags and omit unused throw timing.
            // Worst case 6 + 48 * 22 = 1062, below the 1100-byte limit.
            var m=packet.Begin(peer.epoch);
            m.B(0);m.B(count);
            for(int i=0;i<active.Count;i++){
                var k=active[i];
                if(k.side!=peer.side)continue;
                // Network identity can disappear between a sight tick and
                // serialization. Keep sending the rest of the squad's tools.
                uint second=0,third=0;
                if(k.tool==Laser&&k.state==Response.Paint&&k.targetId!=0){
                    for(int j=1;j<3;j++){
                        var mark=k.Mark(j);
                        if(!mark)continue;
                        uint id=mark.NetId;
                        if(id==0||id==k.targetId||id==second)continue;
                        if(second==0)second=id;else third=id;
                    }
                }
                int extras=third!=0?2:second!=0?1:0;
                m.U((uint)k.owner.id);m.B(k.tool|(extras<<6));
                if(extras==0)m.B((int)k.state);
                m.B(k.smoke|(k.strobe<<2)|(k.sticks<<3));m.B(k.tool==Laser?k.code:k.Colour);
                m.H(k.distance);m.B(k.receivers);m.U(k.targetId);
                if(extras==0)m.Unit(k.release-Time.time+.4f);
                else{
                    m.U(second);
                    if(extras==2)m.U(third);
                }
            }
            m.Post(peer.connection,AirNetwork.Kind.Signals);
        }
        internal static void Frame(AirNetwork.Peer peer,Player player,float now){
            if(peer.signalEpoch!=peer.epoch){
                peer.signalEpoch=peer.epoch;peer.signalRevision=-1;
                peer.sentMarkers.Clear();peer.sentTools.Clear();
                peer.nextSignals=0;
                SendPilotCodes(peer);
            }
            if(peer.signalRevision!=revision){
                peer.signalRevision=revision;
                SendTools(peer);
            }
            if(markers.Count==0){peer.sentMarkers.Clear();return;}
            // Dispatch a live friendly release promptly without increasing
            // the rate of sight checks or exposing enemy throws in flight.
            bool survey=now>=peer.nextSignals;
            if(!survey&&peer.signalReleases==releaseRevision)return;
            peer.signalReleases=releaseRevision;
            if(survey)peer.nextSignals=now+SightInterval;
            float clock=Time.time;
            var sent=peer.sentMarkers;
            var sight=new MarkerSight();
            // Entries are created and retired independently of mission epochs.
            // Trim by the oldest live serial, retaining holes for hidden throws.
            int before=0;
            while(before<sent.Count&&sent[before]<markers[0].serial)before++;
            if(before>0)sent.RemoveRange(0,before);
            for(int i=0;i<markers.Count;i++){
                var e=markers[i];
                if(e.cocked||sent.Contains(e.serial)||clock<e.released)continue;
                float t=clock-e.released;
                bool allied=e.side==peer.side;
                if(!allied){
                    // Seeing the thrower later says nothing about visibility
                    // of a device left behind. Test the plume or light itself
                    // from the active position and send only the settled point.
                    if(!survey||t<e.duration||!sight.Clear(player,peer.side,e))continue;
                }
                var m=packet.Begin(peer.epoch);
                bool moving=allied&&t<e.duration;
                m.B(moving?1:2);
                m.U(e.serial);m.B(e.tool);m.B(e.colour);
                m.At(e.end.AsVector3());m.Small(e.normal);
                m.F(t-e.duration);
                if(moving){
                    m.F(e.duration);m.At(e.origin.AsVector3());m.Short(e.velocity,1000);
                }
                m.Post(peer.connection,AirNetwork.Kind.Signals);
                sent.Add(e.serial);
            }
        }
        // A reliable replacement can arrive before the outgoing marker's
        // final local frame. Keep the incoming event's original clock and
        // admit it when a slot clears. No ACK or extra disclosure on the wire.
        static readonly List<Marker> waiting=new List<Marker>();
        static void AdmitMarkers(float now){
            if(waiting.Count==0)return;
            int n=0;
            while(n<waiting.Count){
                var e=waiting[n];
                if(now-e.released-e.duration>=e.Life){n++;continue;}
                if(markers.Count>=MaxMarkers){
                    if(now-e.queuedAt<.25f)break;
                    // The authority never has more than MaxMarkers. If
                    // delivery jitter outlasts two visibility intervals,
                    // retire the one closest to its scheduled expiry.
                    int first=0;
                    float expiry=float.PositiveInfinity;
                    for(int i=0;i<markers.Count;i++){
                        var m=markers[i];
                        float end=m.released+m.duration+m.Life;
                        if(end<expiry){first=i;expiry=end;}
                    }
                    markers[first].view?.Store();markers.RemoveAt(first);
                }
                markers.Add(e);n++;
            }
            if(n>0)waiting.RemoveRange(0,n);
        }
        static void Admit(Marker m,float now){
            if(markers.Count>=MaxMarkers){
                for(int i=markers.Count-1;i>=0;i--){
                    var e=markers[i];
                    if(now-e.released-e.duration<e.Life)continue;
                    e.view?.Store();markers.RemoveAt(i);
                }
                AdmitMarkers(now);
            }
            if(markers.Count<MaxMarkers)markers.Add(m);
            else if(waiting.Count<MaxMarkers){m.queuedAt=now;waiting.Add(m);}
        }
        static readonly Report[] pending=new Report[MaxActive];
        internal static void Receive(ref AirNetwork.Input p){
            if(!AirNetwork.Client||!AirNetwork.CanSend)return;
            int kind=p.B();
            if(kind==3){FieldBarricade.Receive(ref p);return;}
            if(kind==PilotCodeSignal){ReceivePilotCode(ref p);return;}
            if(kind==0){
                int count=p.B();
                if(count>MaxActive||p.Left<count*16||p.Left>count*22)return;
                float receipt=Time.time;
                for(int i=0;i<count;i++){
                    int owner=(int)p.U(),number=p.B(),extra=number>>6;
                    number&=63;
                    if(extra>2||extra!=0&&number!=Laser)return;
                    var r=new Report{owner=owner,number=number,state=extra==0?(Response)p.B():Response.Paint,
                        stock=p.B(),colour=p.B(),range=p.H(),receivers=p.B(),unit=p.U()};
                    // Roster binding can lag a reliable tool snapshot. Never
                    // restart the wind-up or replay its pin sound on binding.
                    int swing=extra==0?p.B():0;
                    if(extra>0){
                        r.second=p.U();
                        if(r.unit==0||r.second==0||r.unit==r.second)return;
                        if(extra>1){
                            r.third=p.U();
                            if(r.third==0||r.third==r.unit||r.third==r.second)return;
                        }
                    }
                    r.release=swing>0?receipt+swing/255f-.4f:-10;
                    if(!p.ok||r.number<1||r.number>Lower||r.state>Response.Thrown||
                        r.colour<1||r.colour>4||r.range>LaserRange+1||
                        (r.stock&3)>2||(r.stock>>3)>4)return;
                    pending[i]=r;
                }
                if(!p.Done)return;
                snapshots.Clear();
                for(int i=0;i<count;i++)snapshots.Add(pending[i]);
                refresh=0;Resolve(receipt);
                return;
            }
            if(kind!=1&&kind!=2)return;
            uint serial=p.U();
            int tool=p.B(),colour=p.B();
            V end=p.At(),normal=p.Small();
            float age=p.F();
            float duration=kind==1?p.F():0;
            V origin=kind==1?p.At():end,velocity=kind==1?p.Short():V.zero;
            if(!p.Done||normal.sqrMagnitude<.8f||normal.sqrMagnitude>1.2f||normal.y<.45f||
                tool<Smoke||tool>Chem||colour<1||colour>4||age< -duration-.01f||
                duration<0||duration>4.7f||age>125||velocity.sqrMagnitude>25*25)return;
            for(int i=markers.Count-1;i>=0;i--)if(markers[i].serial==serial)return;
            for(int i=waiting.Count-1;i>=0;i--)if(waiting[i].serial==serial)return;
            if(!Flight.action)Flight.NewMap();
            float now=Time.time;
            Admit(new Marker{tool=(byte)tool,colour=(byte)colour,
                serial=serial,origin=new GlobalPosition(origin),end=new GlobalPosition(end),velocity=velocity,
                normal=normal.normalized,duration=duration,released=now-age-duration,
                lit=age>.48f,sounded=age>.15f},now);
        }
        static int mirrorVersion;
        static void Resolve(float now){
            if(refresh>now||snapshots.Count==0&&active.Count==0)return;
            refresh=now+.191f;
            if(!GameManager.GetLocalHQ(out var side)||!side)return;
            // Roster and native identities can finish binding later than our
            // snapshot. Retry just the active handful until both are present.
            ++mirrorVersion;
            for(int i=0;i<snapshots.Count;i++){
                var r=snapshots[i];
                if(!AirNetwork.copies.TryGetValue(r.owner,out var mirror))continue;
                var p=mirror.member;
                if(p?.team==null||p.team.faction!=side||p.state!=State.Field||!p.rig.Exists)continue;
                var k=Equip(p);
                if(k.tool==0)active.Add(k);
                k.serial=mirrorVersion;
                if(k.tool!=r.number||k.state!=r.state||k.targetId!=r.unit||k.distance!=r.range||
                    k.receivers!=r.receivers||(r.number==Laser?k.code:k.colour)!=r.colour||k.Count(k.tool)!=(r.number==Smoke?r.stock&3:
                        r.number==Infrared?(r.stock>>2)&1:r.number==Chem?r.stock>>3:0)){
                    if(k.tool!=r.number){
                        HideHand(k);Handle(p,(byte)r.number);
                    }
                    if(r.number==Laser&&(k.tool!=Laser||k.state==Response.Idle)&&r.state!=Response.Idle)
                        p.Foley(Noise.Lock,.146f,6);
                    if(r.number>=Smoke&&r.number<=Chem&&r.state==Response.Thrown&&r.release>now&&
                        (k.tool!=r.number||k.state!=Response.Thrown||k.smoke!=(r.stock&3)||
                         k.strobe!=((r.stock>>2)&1)||k.sticks!=(r.stock>>3)))Prime(p,(byte)r.number);
                    k.tool=(byte)r.number;k.state=r.state;k.status=null;k.targetId=r.unit;
                    k.release=r.release;
                    k.distance=r.range;k.receivers=r.receivers;
                    if(r.number==Laser)k.code=(byte)r.colour;else k.colour=(byte)r.colour;
                    k.smoke=(byte)(r.stock&3);k.strobe=(byte)((r.stock>>2)&1);k.sticks=(byte)(r.stock>>3);
                }
                k.side=side;
                var u=k.targetId==0?null:k.spot&&k.spot.NetId==k.targetId?k.spot:AirNetwork.Entity<Unit>(k.targetId);
                var second=r.second==0?null:AirNetwork.Entity<Unit>(r.second);
                var third=r.third==0?null:AirNetwork.Entity<Unit>(r.third);
                RestoreMarks(k,u&&Identified(side,u)?u:null,second&&Identified(side,second)?second:null,
                    third&&Identified(side,third)?third:null);
            }
            for(int i=active.Count-1;i>=0;i--){
                var k=active[i];
                if(k.serial!=mirrorVersion)Finish(k);
            }
        }
    }
}
