using System.Collections.Generic;
using NuclearOption.Networking;
using UnityEngine;
using P=UnityEngine.Vector2;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal static partial class AirNetwork {
        internal sealed partial class Peer {
            internal float nextCrewOrder;
            internal List<FieldGunner.Known> windows;
        }
        internal static void PostGunner(Packet packet,bool reliable=true){
            if(CanSend)packet.Post(network.Client.Player,Kind.Gunner,reliable);
        }
        internal static void ClearWindows(){
            foreach(var peer in peers){peer.windows?.Clear();peer.nextCrewOrder=0;}
        }
    }
    internal static partial class FieldGunner {
        static readonly AirNetwork.Packet send=new AirNetwork.Packet();
        static float waiting;
        static uint joining;
        static ushort sequence;
        static void Request(Order command,uint key){
            if(!installed||key==0)return;
            float now=Time.unscaledTime;
            if(command!=Order.Leave&&waiting>now)return;
            if(AirNetwork.Host){Notify(Command(null,Local(),command,key,now));return;}
            if(!AirNetwork.CanSend){Notify(Result.Offline);return;}
            waiting=now+2;
            joining=command==Order.Join?key:0;
            var p=send.Begin(AirNetwork.Version);
            p.B((byte)command);p.U(key);
            AirNetwork.PostGunner(p);
        }
        static void SendAim(Seat s,P aim,bool pressed,bool reliable,float now,bool change){
            if(AirNetwork.Authority){
                s.aim=aim;s.hasAim=true;s.lastInput=now;s.trigger=pressed;
                if(change&&Live(s)&&Present(s,now))BeginReload(s);
                return;
            }
            if(!AirNetwork.CanSend)return;
            var p=send.Begin(AirNetwork.Version);
            p.B((int)Order.Aim);p.U(s.ticket);p.H(++sequence);
            p.H(GunnerRules.Angle(aim.x));p.H(GunnerRules.Angle(aim.y));p.B(change?2:pressed?1:0);
            AirNetwork.PostGunner(p,reliable);
        }
        internal static void Input(AirNetwork.Peer peer,Player player,ref AirNetwork.Input p){
            if(!installed||!AirNetwork.Host||!player||!peer.ready||!peer.side||peer.side!=player.HQ)return;
            var op=(Order)p.B();uint key=p.U();
            float now=Time.unscaledTime;
            if(key==0)return;
            if(op==Order.Aim){
                ushort seq=(ushort)p.H();
                float yaw=GunnerRules.Read(p.H()),pitch=GunnerRules.Read(p.H());
                int buttons=p.B();
                if(!p.Done||!GunnerRules.Aim(yaw,pitch,buttons))return;
                var s=ByTicket(key);
                if(s==null||s.gunner!=player||s.crewLink!=peer||!Live(s)||!Present(s,now)||
                   s.hasAim&&!GunnerRules.Newer(seq,s.inputSequence))return;
                s.lastInput=now;s.inputSequence=seq;s.hasAim=true;
                s.aim=Constrain(s,new P(yaw,pitch));s.trigger=buttons==1;
                if(buttons==2)BeginReload(s);
                return;
            }
            if(!p.Done||op<Order.Open||op>Order.Leave)return;
            if(op!=Order.Leave&&now<peer.nextCrewOrder)return;
            peer.nextCrewOrder=now+.18f;
            var result=Command(peer,player,op,key,now);
            var tx=peer.reply.Begin(peer.epoch);
            tx.B((int)Order.Notice);tx.B((int)result);
            tx.Post(peer.connection,AirNetwork.Kind.Gunner);
        }
        internal struct Sample {
            internal P joint;
            internal ushort count;
            internal Gate gate;
            internal int ammo,clip;
            internal float reload;
            internal void Write(AirNetwork.Packet p,bool friend){
                p.H(GunnerRules.Angle(joint.x));p.H(GunnerRules.Angle(joint.y));p.H(count);
                if(!friend)return;
                // A final handoff still in the last half centisecond must
                // not look like an empty belt waiting to start a fresh load.
                p.B((int)gate);p.H(ammo);p.B(clip);p.H(reload>0?Max(1,RoundToInt(reload*100f)):0);
            }
            internal bool Read(ref AirNetwork.Input p,bool friend,bool contact=false){
                joint=new P(GunnerRules.Read(p.H()),GunnerRules.Read(p.H()));count=(ushort)p.H();
                if(friend){
                    gate=(Gate)p.B();ammo=p.H();clip=p.B();reload=p.H()*.01f;
                    if(gate>Gate.Firing||ammo>600||clip>100||clip>ammo||reload>30)return false;
                }
                return (p.Done||contact&&p.ok&&p.Left==16)&&GunnerRules.Aim(joint.x,joint.y,0);
            }
            internal bool Same(in Sample other)=>count==other.count&&gate==other.gate&&
                ammo==other.ammo&&clip==other.clip&&(joint-other.joint).sqrMagnitude<.0025f;
        }
        static Sample ReadSeat(Seat s)=>new Sample{
            joint=s.Angles,count=s.shots,gate=s.gate,ammo=s.gun.ammo,
            clip=s.gun.GetAmmoLoaded(),reload=Max(0,reload(s.gun))
        };
        internal sealed class Known {
            internal Seat seat;
            internal uint ticket,epoch;
            internal bool friendly,seen;
            internal float due;
            internal Sample sent;
            internal ushort sequence;
        }
        // Permission and handoffs travel reliably. During motion only the
        // actual joint angles and cumulative shot counter are needed to draw
        // opposing crews. Never send a hidden aircraft or its reserve status.
        internal static void Frame(AirNetwork.Peer peer,Player player,float now){
            if(!installed||!AirNetwork.Host||!peer.side)return;
            var list=peer.windows;
            if(seats.Count==0&&(list==null||list.Count==0))return;
            if(list==null)peer.windows=list=new List<Known>(4);
            for(int i=0;i<list.Count;i++)list[i].seen=false;
            foreach(var s in seats){
                if(!s.Valid)continue;
                bool friend=peer.side==s.air.NetworkHQ;
                if(!friend&&(s.occupant==0||peer.side.GetTrackingData(s.air.persistentID)?.Observed()!=true))continue;
                Known k=null;
                for(int i=0;i<list.Count;i++)if(list[i].seat==s){k=list[i];break;}
                if(k==null){k=new Known{seat=s};list.Add(k);}
                k.seen=true;
                bool setup=k.epoch!=peer.epoch||k.ticket!=s.ticket||k.friendly!=friend;
                if(!setup&&s.occupant==0)continue;
                var status=ReadSeat(s);
                if(!setup&&now<k.due&&status.Same(in k.sent))continue;
                var p=peer.reply.Begin(peer.epoch);
                p.B((int)(setup?Order.Set:Order.Sample));p.U(s.ticket);
                if(setup){
                    p.U(s.id);p.B(s.side<0?0:1);p.B((int)s.fit);p.B(friend?1:0);
                    if(friend)p.U(s.occupant);
                    k.epoch=peer.epoch;k.ticket=s.ticket;k.friendly=friend;
                }
                p.H(++k.sequence);
                status.Write(p,friend);
                // At most one contact per already scheduled gun update.
                if(!setup&&friend&&s.crewLink==peer&&s.crewEpoch==peer.epoch&&
                   s.impactTicket==s.ticket&&s.gunner==player){
                    p.B(s.hitSurface);p.At(s.hitPoint);p.Small(s.hitFacing);
                    s.impactTicket=0;
                }
                p.Post(peer.connection,AirNetwork.Kind.Gunner,setup);
                k.due=now+.35f;k.sent=status;
            }
            for(int i=list.Count-1;i>=0;i--){
                var k=list[i];if(k.seen)continue;
                if(k.epoch==peer.epoch){
                    var p=peer.reply.Begin(peer.epoch);
                    p.B((int)Order.Remove);p.U(k.ticket);
                    if(k.friendly&&k.seat.Valid&&k.seat.air.NetworkHQ==peer.side)ReadSeat(k.seat).Write(p,true);
                    p.Post(peer.connection,AirNetwork.Kind.Gunner);
                }
                list.RemoveAt(i);
            }
        }
        static void Accept(Seat s,Sample sample,ushort seq,float now,bool initial){
            bool visible=s.linked&&s.Valid;
            if(visible&&!initial){
                int pulses=GunnerRules.Playback(sample.count,s.shots);
                if(s.friendly||s.air.displayDetail>1)Play(s,pulses);
                if(s.friendly)AlignAmmo(s,sample.ammo,sample.clip,sample.reload);
            }
            s.reported=sample.joint;s.shots=sample.count;s.gate=sample.gate;
            s.newest=sample;s.received=now;s.sampleSequence=seq;
        }
        internal static void Receive(ref AirNetwork.Input p){
            if(!installed||!AirNetwork.CanSend)return;
            float now=Time.unscaledTime;
            var op=(Order)p.B();
            if(op==Order.Notice){
                var r=(Result)p.B();
                if(!p.Done||r>Result.Revoked)return;
                if(r!=Result.Taken){joining=0;waiting=0;}
                else waiting=now+2;
                Notify(r);return;
            }
            uint key=p.U();if(key==0)return;
            if(op==Order.Remove){
                var old=ByTicket(key);if(old==null)return;
                if(!p.Done){
                    var final=new Sample();
                    if(!old.friendly||!final.Read(ref p,true))return;
                    Accept(old,final,old.sampleSequence,now,false);
                }
                Remove(seats.IndexOf(old));return;
            }
            if(op==Order.Set){
                uint id=p.U();int index=p.B();var fit=(Fit)p.B();int friend=p.B();
                uint occupant=friend==1?p.U():uint.MaxValue;
                ushort seq=(ushort)p.H();
                var status=new Sample();
                if(id==0||index>1||fit==Fit.Empty||fit>Fit.Grenade||friend>1||!status.Read(ref p,friend==1))return;
                var s=new Seat{id=id,side=index==0?-1:1,fit=fit,friendly=friend==1,occupant=occupant,
                    ticket=key,grace=now+3};
                var old=Find(id,s.side);
                if(old!=null){
                    if(s.occupant==0&&old.linked&&old.friendly&&s.friendly)
                        Accept(old,status,seq,now,false);
                    s.firstSample=old.ticket==joining&&joining!=0;
                    Remove(seats.IndexOf(old));
                }
                // The host can assign the local passenger directly, without
                // an earlier public offer or a CREW join request. A stale
                // sample must never pull the player into another aircraft.
                if(occupant!=0&&s.friendly&&FieldPassenger.Active&&FieldPassenger.Carrier&&
                   FieldPassenger.Carrier.NetId==id){
                    var rider=Local();
                    if(rider&&occupant==rider.NetId)s.firstSample=s.viaPassenger=true;
                }
                seats.Add(s);
                if(!Flight.action)Flight.NewMap();
                Accept(s,status,seq,now,true);
                return;
            }
            if(op==Order.Sample){
                var s=ByTicket(key);if(s==null||s.occupant==0)return;
                ushort seq=(ushort)p.H();
                var status=new Sample();
                if(!status.Read(ref p,s.friendly,s==mine&&s.friendly)||!GunnerRules.Newer(seq,s.sampleSequence))return;
                Accept(s,status,seq,now,false);
                if(!p.Done&&mine==s&&s.linked){
                    int surface=p.B();
                    var point=new GlobalPosition(p.At()).ToLocalPosition();
                    var facing=p.Small();
                    if(p.Done&&surface<4&&facing.sqrMagnitude>.9f&&facing.sqrMagnitude<1.1f&&
                       (point-s.muzzle.position).sqrMagnitude<36000000f)
                        ShowContact(surface,point,facing);
                }
            }
        }
        static bool Mirror(Seat s,float now){
            if(s.linked){
                if(s.Valid&&now-s.received<3f)return true;
                if(s==mine){Exit();Request(Order.Leave,s.ticket);}
                Unbind(s);
                if(!s.Valid)return false;
                // Do not let a stalled feed look active. A fresh sample can
                // rebind spectators. The local user must explicitly join again.
                s.firstSample=false;
            }
            if(s.air&&s.Valid&&s.occupant==0){if(!s.pilot)s.pilot=s.air.Player;return true;}
            // Reliable offers may arrive well before a late joiner's aircraft.
            // Keep the dormant offer until the host removes it. Never present
            // stale occupied positions, even if the aircraft is still nearby.
            if(s.occupant!=0&&now-s.received>=3f)return true;
            if(now<s.retry)return true;
            s.retry=now+(now>s.grace?1:.2f);
            var a=AirNetwork.Entity<Aircraft>(s.id);
            if(!a||!a.NetworkHQ||!GameManager.GetLocalHQ(out var side)||!side||
               s.friendly!=(side==a.NetworkHQ)||!Resolve(s,a))return true;
            s.pilot=a.Player;
            if(s.occupant==0)return true;
            s.aim=s.reported;
            Bind(s);
            if(s.friendly){
                AlignAmmo(s,s.newest.ammo,s.newest.clip,s.newest.reload);
                var local=Local();
                s.gunner=AirNetwork.Entity<Player>(s.occupant);
                if(local&&s.occupant==local.NetId){
                    waiting=0;joining=0;s.gunner=local;
                    if(!s.firstSample||!Enter(s))Request(Order.Leave,s.ticket);
                }
            }
            return true;
        }
    }
}
