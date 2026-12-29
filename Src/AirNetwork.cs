using System;
using System.Collections.Generic;
using HarmonyLib;
using Mirage;
using Mirage.Serialization;
using NuclearOption.Networking;
using NuclearOption.Networking.Lobbies;
using UnityEngine;

namespace AH16N.Airborne {
    // Uses the authenticated game connection. Clients send input intents only.
    // Do not start a second transport or send custom messages to a stock server.
    internal static partial class AirNetwork {
        const string Tag="ground_zero_build";
        internal static readonly string Build=typeof(AirNetwork).Module.ModuleVersionId.ToString("N");
        static readonly byte[] token=typeof(AirNetwork).Module.ModuleVersionId.ToByteArray();
        static readonly System.Reflection.FieldInfo hosted=AccessTools.Field(typeof(SteamLobby),"_hostedLobby");
        static readonly System.Reflection.MethodInfo data=AccessTools.Method(typeof(PlayerLobbyInstance),"GetData");
        const int MaxPayload=1100;
        internal enum Kind:byte { Hello=1, Accept, Mission, Action, Ack, Team, Pose, Effect, Remove, Vehicle, Load, Area, Order, Road, Control, Medical, Signals, Gunner, Stand, Passenger, OwlSeat }
        internal struct GZDatagram {
            internal Kind kind;
            internal ArraySegment<byte> bytes;
        }
        internal sealed partial class Peer {
            internal INetworkPlayer connection;
            internal float actionAt;
            internal int actions;
            internal bool ready;
        }
        static readonly List<Peer> peers=new List<Peer>(4);
        internal static int Guests=>peers.Count;
        static NetworkManagerNuclearOption network;
        static bool candidate;
        internal static bool Host {get;private set;}
        internal static bool Client {get;private set;}
        internal static bool Authority=>GameManager.gameState==GameState.SinglePlayer||Host&&GameManager.gameState==GameState.Multiplayer;
        internal static bool Playing=>Authority||Client&&GameManager.gameState==GameState.Multiplayer;
        static void Write(NetworkWriter w,GZDatagram m){
            w.WriteByte((byte)m.kind);
            w.WriteUInt16((ushort)m.bytes.Count);
            if(m.bytes.Count>0)w.WriteBytes(m.bytes.Array,m.bytes.Offset,m.bytes.Count);
        }
        static GZDatagram Read(NetworkReader r){
            if(!r.CanReadBytes(3))return default;
            var kind=(Kind)r.ReadByte();int length=r.ReadUInt16();
            if(length>MaxPayload||!r.CanReadBytes(length))return default;
            return new GZDatagram{kind=kind,bytes=r.ReadBytesSegment(length)};
        }
        internal static void Install(Harmony patch){
            Writer<GZDatagram>.Write=Write;
            Reader<GZDatagram>.Read=Read;
            MessagePacker.RegisterMessage<GZDatagram>();
            void After(string member,string method){
                patch.Patch(AccessTools.Method(typeof(NetworkManagerNuclearOption),member),
                    postfix:new HarmonyMethod(typeof(AirNetwork),method));
            }
            patch.Patch(AccessTools.Method(typeof(SteamLobby),"TryJoinLobby"),prefix:new HarmonyMethod(typeof(AirNetwork),nameof(Joining)));
            if(!GameManager.IsHeadless)InstallBrowser(patch);
            After("OnServerStarted",nameof(Started));
            patch.Patch(AccessTools.Method(typeof(NetworkManagerNuclearOption),"HandleSceneReadyMessage"),
                prefix:new HarmonyMethod(typeof(AirNetwork),nameof(Admit)));
            After("ClientStarted",nameof(Listen));
            After("OnClientAuthenticated",nameof(Authenticated));
            After("OnServerDisconnect",nameof(Lost));
            After("ServerStopped",nameof(Close));
            After("ClientDisconnected",nameof(Disconnected));
            LittleOwl.Log.LogInfo("Ground Zero session build "+Build);
        }
        static bool Joining(LobbyInstance __0){
            candidate=false;
            if(!(__0 is PlayerLobbyInstance lobby))return true;
            var value=data.Invoke(lobby,new object[]{Tag}) as string;
            if(string.IsNullOrEmpty(value))return true;
            if(value!=Build){
                LittleOwl.Log.LogWarning("Ground Zero host uses a different build.");
                JoinLobbyOverlay.Open(JoinProgress.Fail("Ground Zero and Little Owl builds must match"));
                return false;
            }
            candidate=true;
            return true;
        }
        static void Started(NetworkManagerNuclearOption __instance){
            // Server.Start runs before the game switches from the menu to Multiplayer.
            if(GameManager.IsHeadless||!SteamLobby.instance)return;
            if(!(hosted.GetValue(SteamLobby.instance) is HostedLobbyInstance lobby)||!lobby.IsValid)return;
            network=__instance;
            ((IMessageReceiver)network.Server.MessageHandler).RegisterHandler<GZDatagram>(FromPlayer,false);
            lobby.SetData(Tag,Build);
            Host=true;
            StartLink();
            LittleOwl.Log.LogInfo("Ground Zero player host listening");
        }
        static bool Admit(INetworkPlayer __0){
            if(!Host||__0.IsHost||Find(__0)!=null)return true;
            LittleOwl.Log.LogWarning("Ground Zero requires the same build on both sides. A player without the matching handshake was disconnected before spawning.");
            __0.Disconnect();
            return false;
        }
        static void Listen(NetworkManagerNuclearOption __instance){
            if(!candidate||__instance.Server.Active)return;
            network=__instance;
            ((IMessageReceiver)network.Client.MessageHandler).RegisterHandler<GZDatagram>(FromHost,false);
        }
        static void Authenticated(INetworkPlayer __0){
            if(!candidate||__0.IsHost||!network||Host)return;
            Send(__0,Kind.Hello,token,token.Length);
        }
        internal static void Send(INetworkPlayer to,Kind kind,byte[] bytes,int count,bool reliable=true){
            if(to==null||!to.IsConnected||!to.IsAuthenticated||count<0||count>MaxPayload||count>bytes.Length)return;
            to.Send(new GZDatagram{kind=kind,bytes=new ArraySegment<byte>(bytes,0,count)},reliable?Channel.Reliable:Channel.Unreliable);
        }
        static bool Matches(ArraySegment<byte> b){
            if(b.Count!=token.Length)return false;
            for(int i=0;i<b.Count;i++)if(token[i]!=b.Array[b.Offset+i])return false;
            return true;
        }
        static Peer Find(INetworkPlayer p){
            for(int i=0;i<peers.Count;i++)if(peers[i].connection==p)return peers[i];
            return null;
        }
        static void FromPlayer(INetworkPlayer p,GZDatagram msg){
            if(!Host||p.IsHost||!p.IsAuthenticated||GameManager.gameState!=GameState.Multiplayer)return;
            var peer=Find(p);
            if(msg.kind==Kind.Hello){
                if(!Matches(msg.bytes)||peer!=null)return;
                peers.Add(new Peer{connection=p});
                Send(p,Kind.Accept,token,token.Length);
                LittleOwl.Log.LogInfo("Ground Zero peer matched "+Build);
                return;
            }
            if(peer==null||!p.TryGetPlayer<Player>(out var player)||!player)return;
            float now=Time.unscaledTime;
            if(now-peer.actionAt>=1){peer.actionAt=now;peer.actions=0;}
            if(++peer.actions<=48)ServerInput(peer,player,msg);
        }
        static void FromHost(INetworkPlayer p,GZDatagram msg){
            if(Host||!network||!candidate||p!=network.Client.Player||!p.IsAuthenticated)return;
            if(msg.kind==Kind.Accept){
                if(Client||!Matches(msg.bytes))return;
                Client=true;
                StartLink();
                LittleOwl.Log.LogInfo("Ground Zero host matched "+Build);
                return;
            }
            if(Client)ClientInput(msg);
        }
        static partial void ServerInput(Peer peer,Player player,GZDatagram msg);
        static partial void ClientInput(GZDatagram msg);
        static partial void ResetScene();
        static void Lost(INetworkPlayer __0){
            var peer=Find(__0);
            if(peer!=null){FieldControl.Disconnect(peer);peers.Remove(peer);}
        }
        static void Disconnected(){if(!Host)Close();}
        internal static void Close(){
            if(Host||Client)ResetScene();
            StopLink();
            Host=Client=candidate=false;
            peers.Clear();network=null;
        }
    }
}
