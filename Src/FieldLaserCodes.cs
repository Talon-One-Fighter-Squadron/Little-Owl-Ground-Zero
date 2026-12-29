using System.Collections.Generic;
using Mirage;
using NuclearOption.Networking;
using UnityEngine;

namespace AH16N.Airborne {
    internal static partial class AirNetwork {
        internal static void RequestPilotCode(Aircraft aircraft,int code){
            if(!CanSend)return;
            var m=uplink.Begin(epoch);
            m.B(FieldSignals.PilotCodeSignal);m.Id(aircraft);m.B(code);
            m.Post(network.Client.Player,Kind.Signals);
        }
        internal static void SharePilotCode(FactionHQ side,uint aircraft,uint pilot,int code){
            if(!Host||!side)return;
            for(int i=0;i<peers.Count;i++){
                var peer=peers[i];
                // Peers still joining get a baseline on their first signals frame.
                if(!peer.ready||peer.signalEpoch!=peer.epoch||peer.side!=side)continue;
                var c=peer.connection;
                if(!c.IsConnected||!c.IsAuthenticated||!c.SceneIsReady||
                   !c.TryGetPlayer<Player>(out var player)||!player||player.HQ!=side)continue;
                FieldSignals.SendPilotCode(peer,aircraft,pilot,code);
            }
        }
    }

    internal static partial class FieldSignals {
        internal const int PilotCodeSignal=4;
        // A channel belongs to one live pilot/airframe pairing. Keep the ids
        // for a reliable removal even after the native objects have gone away.
        struct PilotSetting {
            internal uint aircraft,pilot,epoch;
            internal int code;
            internal Aircraft plane;
            internal Player owner;
            internal FactionHQ side;
            internal AirNetwork.Peer link;
            internal bool Current(){
                if(!PilotOwns(plane,owner)||plane.NetId!=aircraft||owner.NetId!=pilot||owner.HQ!=side)return false;
                if(link==null)return GameManager.IsLocalPlayer(owner);
                var c=link.connection;
                return link.ready&&link.epoch==epoch&&link.side==side&&c.IsConnected&&c.IsAuthenticated&&
                    c.SceneIsReady&&c.TryGetPlayer<Player>(out var actual)&&actual==owner;
            }
        }
        static readonly List<PilotSetting> pilotCodes=new List<PilotSetting>(4);
        static float nextPilotCheck;
        static bool PilotOwns(Aircraft a,Player player)=>a&&player&&a.rb&&!a.disabled&&
            a.Player==player&&player.Aircraft==a&&player.HQ&&a.NetworkHQ==player.HQ&&
            !player.PilotDismounted&&!a.HasEjected()&&
            (a.pilots==null||a.pilots.Length==0||!a.pilots[0]||!a.pilots[0].dead);

        static int ValidCode(Aircraft plane,int index){
            var setting=pilotCodes[index];
            if(AirNetwork.Client){
                // A reliable baseline may precede native aircraft binding.
                var owner=plane.Player;
                return AirNetwork.CanSend&&PilotOwns(plane,owner)&&owner.NetId==setting.pilot&&
                    plane.NetworkHQ==setting.side?setting.code:0;
            }
            if(setting.Current())return setting.plane==plane?setting.code:0;
            DropPilotCode(index);
            return 0;
        }
        internal static int PilotCode(Aircraft plane){
            if(!plane||pilotCodes.Count==0||!AirNetwork.Playing)return 0;
            for(int i=0;i<pilotCodes.Count;i++)
                if(pilotCodes[i].aircraft==plane.NetId)return ValidCode(plane,i);
            return 0;
        }
        internal static void SetPilotCode(Aircraft plane,int code){
            if(code<0||code>4||!AirNetwork.Playing||!GameManager.GetLocalPlayer<Player>(out var pilot)||
               !PilotOwns(plane,pilot)||!GameManager.IsLocalAircraft(plane))return;
            if(AirNetwork.Client){
                if(PilotCode(plane)!=code)AirNetwork.RequestPilotCode(plane,code);
            }else if(AirNetwork.Authority)AssignPilotCode(plane,pilot,null,code);
        }
        // AirSession has checked the authenticated connection, mission epoch,
        // scene readiness and faction. Only the sender's own aircraft qualifies.
        internal static void PilotCodeInput(AirNetwork.Peer peer,Player player,ref AirNetwork.Input p){
            if(!AirNetwork.Host||p.B()!=PilotCodeSignal)return;
            uint id=p.U();int code=p.B();
            if(!p.Done||code>4||id==0||!player||player.NetId==0||player.HQ!=peer.side)return;
            var plane=player.Aircraft;
            if(!PilotOwns(plane,player)||plane.NetId!=id||!plane.IsServer)return;
            AssignPilotCode(plane,player,peer,code);
        }
        static void AssignPilotCode(Aircraft plane,Player pilot,AirNetwork.Peer link,int code){
            for(int i=pilotCodes.Count-1;i>=0;i--){
                var prev=pilotCodes[i];
                if(prev.aircraft!=plane.NetId&&prev.pilot!=pilot.NetId)continue;
                if(prev.plane==plane&&prev.owner==pilot&&prev.Current()){
                    if(prev.code==code)return;
                    if(code==0){DropPilotCode(i);return;}
                    pilotCodes.RemoveAt(i);
                }else DropPilotCode(i);
            }
            if(code==0)return;
            pilotCodes.Add(new PilotSetting{plane=plane,owner=pilot,aircraft=plane.NetId,
                pilot=pilot.NetId,side=pilot.HQ,link=link,epoch=link?.epoch??0,code=code});
            AirNetwork.SharePilotCode(pilot.HQ,plane.NetId,pilot.NetId,code);
        }
        static void DropPilotCode(int index){
            var old=pilotCodes[index];
            pilotCodes.RemoveAt(index);
            AirNetwork.SharePilotCode(old.side,old.aircraft,old.pilot,0);
        }
        internal static void PrunePilotCodes(float now){
            if(pilotCodes.Count==0||now<nextPilotCheck)return;
            nextPilotCheck=now+.12f;
            for(int i=pilotCodes.Count-1;i>=0;i--)if(!pilotCodes[i].Current())DropPilotCode(i);
        }
        static void ClearPilotCodes(){
            pilotCodes.Clear();nextPilotCheck=0;
        }
        // Only a changed setting or a new teammate needs a reliable 14-byte
        // message. Emit no empty list or heartbeat when all pilots are off.
        internal static void SendPilotCode(AirNetwork.Peer peer,uint aircraft,uint pilot,int code){
            var m=peer.reply.Begin(peer.epoch);
            m.B(PilotCodeSignal);m.U(aircraft);m.U(pilot);m.B(code);
            m.Post(peer.connection,AirNetwork.Kind.Signals);
        }
        static void SendPilotCodes(AirNetwork.Peer peer){
            for(int i=0;i<pilotCodes.Count;i++){
                var item=pilotCodes[i];
                if(item.side==peer.side&&item.Current())SendPilotCode(peer,item.aircraft,item.pilot,item.code);
            }
        }
        static void ReceivePilotCode(ref AirNetwork.Input p){
            uint aircraft=p.U(),pilot=p.U();int code=p.B();
            if(!p.Done||aircraft==0||pilot==0||code>4||!GameManager.GetLocalHQ(out var side)||!side)return;
            for(int i=pilotCodes.Count-1;i>=0;i--){
                var old=pilotCodes[i];
                if(code==0?old.aircraft==aircraft&&old.pilot==pilot:old.aircraft==aircraft||old.pilot==pilot)
                    pilotCodes.RemoveAt(i);
            }
            if(code!=0)pilotCodes.Add(new PilotSetting{aircraft=aircraft,pilot=pilot,code=code,side=side});
        }
    }
}
