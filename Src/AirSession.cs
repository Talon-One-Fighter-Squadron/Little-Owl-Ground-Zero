using System;
using Mirage;
using NuclearOption.Networking;
using UnityEngine;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    [DefaultExecutionOrder(870)]
    internal sealed class SessionDriver : MonoBehaviour {
        void LateUpdate(){ AirNetwork.Pump(); }
    }
    internal static partial class AirNetwork {
        static SessionDriver driver;
        static uint sequence,epoch,sideId;
        static bool joined,prepared,recovering;
        static float retry,replayDue;
        static readonly Packet uplink=new Packet();
        internal static bool Connected=>joined&&Client&&network&&network.Client.IsConnected&&epoch!=0;
        internal static bool CanSend=>Connected&&GameManager.GetLocalHQ(out var side)&&side&&side.NetId==sideId;
        internal static uint Version=>epoch;
        internal sealed partial class Peer {
            internal FactionHQ side;
            internal uint epoch;
            internal float nextStep,advertise,replayAfter;
            internal readonly Packet reply=new Packet();
            internal void Restart(FactionHQ faction){
                ready=false;side=faction;actions=0;advertise=nextStep=0;
                epoch=++sequence;if(epoch==0)epoch=++sequence;
                FieldControl.Disconnect(this);ClearPeer();
            }
            partial void ClearPeer();
        }
        static void StartLink(){
            if(!driver)driver=network.gameObject.AddComponent<SessionDriver>();
            prepared=false;retry=0;
            Prefetch();
        }
        static void StopLink(){
            if(driver){driver.enabled=false;UnityEngine.Object.Destroy(driver);}
            driver=null;
        }
        static void Prefetch(){
            if(prepared||!Encyclopedia.i||Encyclopedia.Lookup==null||Encyclopedia.WeaponLookup==null)return;
            AirCargo.Register(Cabin.Ibis);
            if(!AirCargo.model)return;
            AirCargo.Register(Cabin.Tarantula);
            AirCargo.Register(Cabin.Mercator);
            AirCargo.Register(Cabin.Shore);
            prepared=true;
        }
        internal static void MapCleared(){
            if(Host||Client)ResetScene();
        }
        static partial void ResetScene(){
            FieldRuntime.Reset();
            joined=prepared=recovering=false;retry=0;epoch=sideId=0;
            liveDecks.Clear();
            for(int i=0;i<peers.Count;i++)peers[i].Restart(null);
            ClearLocal();
        }
        static partial void ClearLocal();
        internal static void Pump(){
            if(!network||GameManager.gameState!=GameState.Multiplayer)return;
            float now=Time.unscaledTime;
            if(!prepared&&now>=retry){Prefetch();retry=now+.5f;}
            if(!prepared)return;
            if(Host){
                FieldSignals.PrunePilotCodes(now);
                for(int i=peers.Count-1;i>=0;i--){
                    var g=peers[i];var c=g.connection;
                    if(!c.IsConnected||!c.IsAuthenticated)continue;
                    if(!c.SceneIsReady||!c.TryGetPlayer<Player>(out var player)||!player||!player.HQ){
                        if(g.epoch!=0&&(g.ready||g.side))g.Restart(null);
                        continue;
                    }
                    if(player.HQ!=g.side)g.Restart(player.HQ);
                    if(!g.ready){
                        if(now>=g.advertise){
                            var send=g.reply.Begin(g.epoch);send.Id(g.side);
                            send.Post(c,Kind.Mission);g.advertise=now+1;
                        }
                        continue;
                    }
                    if(now>=g.nextStep){
                        g.nextStep=now+.048f;
                        Frame(g,player,now);
                    }
                }
            }else if(Client&&network.Client.IsConnected){
                if(sideId!=0&&GameManager.GetLocalHQ(out var side)&&side&&side.NetId==sideId){
                    // A second transient HQ loss can fall inside the host's
                    // replay cooldown. Stay unjoined until a fresh epoch arrives
                    // and retry at most once a second while the same HQ is live.
                    if(recovering){
                        if(now>=replayDue){
                            var replay=uplink.Begin(epoch);replay.B(1);
                            replay.Post(network.Client.Player,Kind.Mission);
                            replayDue=now+1;
                        }
                        return;
                    }
                    if(!joined){
                        joined=true;
                        var ack=uplink.Begin(epoch);
                        ack.Post(network.Client.Player,Kind.Mission);
                        LittleOwl.Log.LogInfo("Ground Zero squad link ready");
                    }
                    ClientTick(now);
                }else if(joined){
                    // A transient local HQ loss can happen between server
                    // frames. Request a fresh baseline only on that recovery.
                    joined=false;recovering=true;replayDue=0;ClearLocal();
                }
            }
        }
        static partial void ServerInput(Peer peer,Player player,GZDatagram msg){
            var p=new Input(msg.bytes);
            if(p.U()!=peer.epoch||!p.ok||!peer.side||!player||player.HQ!=peer.side||!peer.connection.SceneIsReady)return;
            if(msg.kind==Kind.Mission){
                bool replay=!p.Done&&p.B()==1;
                if(!p.Done)return;
                if(peer.ready){
                    if(replay&&Time.unscaledTime>=peer.replayAfter){
                        peer.replayAfter=Time.unscaledTime+1;
                        peer.Restart(player.HQ);
                    }
                    return;
                }
                peer.ready=true;peer.nextStep=0;
                LittleOwl.Log.LogInfo("Ground Zero player ready "+player.PlayerIndex);
                return;
            }
            if(!peer.ready)return;
            if(msg.kind==Kind.Action)Orders(peer,player,ref p);
            else if(msg.kind==Kind.Control)FieldControl.Input(peer,player,ref p);
            else if(msg.kind==Kind.Gunner)FieldGunner.Input(peer,player,ref p);
            else if(msg.kind==Kind.Passenger)FieldPassenger.Input(peer,player,ref p);
            else if(msg.kind==Kind.OwlSeat)OwlSeat.Input(peer,player,ref p);
            else if(msg.kind==Kind.Signals)FieldSignals.PilotCodeInput(peer,player,ref p);
        }
        static partial void ClientInput(GZDatagram msg){
            var p=new Input(msg.bytes);uint version=p.U();
            if(!p.ok||version==0)return;
            if(msg.kind==Kind.Mission){
                uint side=p.U();
                if(!p.Done||side==0)return;
                if(epoch!=version||sideId!=side){
                    if(joined)ClearLocal();
                    epoch=version;sideId=side;joined=recovering=false;
                }else if(joined)uplink.Begin(epoch).Post(network.Client.Player,Kind.Mission);
                return;
            }
            if(epoch!=version||!CanSend)return;
            switch(msg.kind){
                case Kind.Control:FieldControl.Receive(ref p);break;
                case Kind.Medical:FieldMedical.Receive(ref p);break;
                case Kind.Signals:FieldSignals.Receive(ref p);break;
                case Kind.Gunner:FieldGunner.Receive(ref p);break;
                case Kind.Stand:FieldStand.Receive(ref p);break;
                case Kind.Passenger:FieldPassenger.Receive(ref p);break;
                case Kind.OwlSeat:OwlSeat.Receive(ref p);break;
                default:Snapshot(msg.kind,ref p);break;
            }
        }
        static partial void Frame(Peer peer,Player player,float now);
        static partial void ClientTick(float now);
        static partial void Snapshot(Kind k,ref Input p);
        static partial void Orders(Peer peer,Player player,ref Input p);
    }
    internal sealed partial class Deck {
        void RemoteDeck(float now){
            if(mirrored){
                if(remoteRamp)KeepOpen();else if(boardingStop)RestoreRampTravel();
                return;
            }
            if(!mirrored)foreach(var p in seats)if(p!=null&&p.on==this&&p.state==State.Seated&&p.rig.Exists)p.SitStill(now,sway);
        }
        internal bool mirrored;
    }
    internal sealed partial class Flight {
        void ReceiveFrame(){
            if(!AirNetwork.CanSend)return;
            Rider.StartFieldFrame();
            if(fieldSolves==null&&people.Count>=96&&System.Environment.ProcessorCount>=6)fieldSolves=new Rider.PosePass();
            contacts?.Begin();
            try{AirNetwork.Present();}
            finally{fieldSolves?.End();}
            contacts?.Commit();
            sound?.Tick(Time.deltaTime);
            arsenal?.light.Tick(Time.deltaTime);
            Chute.Age(Time.time);
        }
    }
}
