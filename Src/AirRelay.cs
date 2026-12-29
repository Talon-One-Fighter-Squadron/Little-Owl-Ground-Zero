using System;
using System.Collections.Generic;
using Mirage;
using NuclearOption.Networking;
using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal static partial class AirNetwork {
        // Changes to identity, seats and orders travel reliably. Samples can be
        // discarded when out of date, and are numbered within a membership.
        internal struct Roster {
            internal uint side,team,body,carrier,origin,ride;
            internal int slot,row,splitKey;
            internal State state;
            internal Job job;
            internal byte medical;
            internal bool claimed;
            internal TubeRole tube;
            internal int remaining,hp,assistingId;
            internal bool Same(in Roster s)=>side==s.side&&team==s.team&&body==s.body&&carrier==s.carrier&&origin==s.origin&&
                ride==s.ride&&splitKey==s.splitKey&&row==s.row&&slot==s.slot&&state==s.state&&job==s.job&&tube==s.tube&&remaining==s.remaining&&hp==s.hp&&medical==s.medical&&assistingId==s.assistingId&&claimed==s.claimed;
            internal void Put(Packet m,int id,int revision,Person seed){
                m.U((uint)id);m.H(revision);
                m.U(side);m.U(team);m.U(body);m.U(carrier);m.U(origin);m.U(ride);
                m.B(slot+1);m.B(row|(claimed?64:0)|(splitKey==0?0:128));m.B((int)state|(seed!=null?128:0));
                // Eight weapon jobs leave five bits for the friendly medical
                // state. Changes are reliable, including the initial snapshot.
                m.B((int)job|(medical<<3));m.B((int)tube);m.B(remaining);m.B(hp);
                if((medical&Triage.Helping)!=0)m.U((uint)assistingId);
                if(splitKey!=0)m.U((uint)splitKey);
                // A reliable roster entry may arrive a frame ahead of the first
                // pose. Seed the map at the real location, never at map zero.
                if(seed!=null){
                    if(state==State.Field||state==State.Approaching)m.At(seed.boots.AsVector3());
                    else {seed.rig.ReadTransform(out var at,out _);m.At(at.ToGlobalPosition().AsVector3());}
                }
            }
            internal void Get(ref Input p,out V initial){
                side=p.U();team=p.U();body=p.U();carrier=p.U();origin=p.U();ride=p.U();
                slot=p.B()-1;row=p.B();claimed=(row&64)!=0;row&=~64;int flags=p.B();state=(State)(flags&127);
                int role=p.B();job=(Job)(role&7);medical=(byte)(role>>3);
                if(!Triage.Fits(medical))p.ok=false;
                tube=(TubeRole)p.B();remaining=p.B();hp=p.B();
                if((medical&Triage.Helping)!=0)assistingId=(int)p.U();
                if((row&128)!=0){
                    row&=127;splitKey=(int)p.U();
                    if(splitKey<4||splitKey%3==0)p.ok=false;
                }
                initial=(flags&128)==0?V.zero:p.At();
                if(row>=4||side==0||slot>=64||team>int.MaxValue||state>State.LineClear||state==State.Gone||job>Job.Loader||tube>TubeRole.Stinger)p.ok=false;
            }
        }
        internal sealed class Sent {
            internal byte loss;
            internal V impulse;
            internal Q stand;
            internal Roster info;
            internal float due;
            internal ushort revision;
            internal bool linked;
            internal V last;
            internal int seen;
        }
        internal sealed partial class Peer {
            internal readonly Dictionary<int,Sent> known=new Dictionary<int,Sent>(128);
            internal readonly List<int> obsolete=new List<int>();
            internal readonly Packet changes=new Packet(),poses=new Packet();
            internal int tick,cursor;
            internal ushort serial;
            internal float credit;
            partial void ClearPeer(){
                known.Clear();obsolete.Clear();cursor=tick=0;credit=14000;
                ClearExtra();
            }
            partial void ClearExtra();
        }
        static uint Ref(NetworkBehaviour u)=>u?u.NetId:0u;
        static bool View(FactionHQ side,Person p){
            if(p.team==null||!p.team.faction||p.state==State.Gone||!p.rig.Exists)return false;
            if(p.team.faction==side)return true;
            // Do not send the opposing commander positions of hidden units,
            // reserved seats, team orders, or passengers travelling in vehicles.
            return p.body&&!p.body.disabled&&!p.on&&p.state!=State.Road&&(p.medical&Triage.Sling)==0&&
                side.GetTrackingData(p.body.persistentID)?.Observed()==true;
        }
        static Roster Describe(Person s,bool own){
            var t=s.team;
            int r=0;
            while(r<4&&t.members[r]!=s)r++;
            var d=s.on;
            var rider=s.van;
            return new Roster{
                side=Ref(t.faction),team=(uint)t.id,body=Ref(s.body),row=r,
                splitKey=own&&(t.detached||t.leadPair!=null)?t.MapKey:0,
                origin=own?Ref(t.origin):0,carrier=!d?0u:d.plane?d.plane.NetId:d.shore?Ref(d.shore.ship):0u,
                ride=own&&rider!=null?Ref(rider.mount):own&&s.injury!=null&&s.injury.basket?s.injury.basket.MedicalId:0u,
                state=s.state,slot=d?s.slot:-1,job=s.role,tube=s.launcher,medical=own?s.medical:(byte)0,
                assistingId=own?(s.assisting?.patient.id??0):0,claimed=own&&(s.directControlled||FieldPassenger.Viewing(s)),
                remaining=own?Clamp(s.remainingTubes,0,255):0,hp=own?RoundToInt(Clamp01(s.health)*255):255
            };
        }
        static partial void Frame(Peer g,Player player,float now){
            var flight=Flight.action;
            var people=flight?flight.people:null;
            int length=people?.Count??0;
            var updates=g.changes.Begin(g.epoch);
            g.tick++;
            float clock=Time.time;
            var moves=g.poses.Begin(g.epoch);moves.F(clock);
            g.credit=Min(28000,g.credit+7400);
            int next=-1;
            var viewer=FieldGunner.Viewer(player);
            if(!viewer)viewer=player.Aircraft;
            var passenger=FieldPassenger.Viewer(player);
            var driver=FieldControl.Viewer(player)??passenger;
            V camera=driver!=null?driver.point:viewer?viewer.transform.position:V.zero;
            // Boots still point at the pickup until touchdown. Keep the
            // existing near-field sample budget centred on the actual rider.
            if(passenger!=null&&passenger.rig.Exists)passenger.rig.ReadTransform(out camera,out _);
            if(g.cursor>=length)g.cursor=0;
            for(int n=0;n<length;n++){
                int index=g.cursor+n;if(index>=length)index-=length;
                var s=people[index];
                if(!View(g.side,s))continue;
                if(!g.known.TryGetValue(s.id,out var mem)){
                    mem=new Sent();g.known.Add(s.id,mem);
                }
                mem.seen=g.tick;
                bool own=g.side==s.team.faction;
                var v=Describe(s,own);
                if(v.row==4||v.side==0)continue;
                bool first=!mem.linked||!v.Same(mem.info);
                if(first){
                    var seed=mem.linked?null:s;
                    // A former half can be reused under the same server ID. Resend
                    // its brief even if the orders match the last time it existed.
                    if(own&&(!mem.linked||mem.info.team!=v.team))g.briefs.Remove((int)v.team);
                    mem.linked=true;mem.info=v;mem.revision=++g.serial;
                    int required=37+(seed!=null?12:0)+(v.splitKey==0?0:4)+((v.medical&Triage.Helping)!=0?4:0);
                    if(updates.Space<required){updates.Post(g.connection,Kind.Team);updates.Begin(g.epoch);}
                    v.Put(updates,s.id,mem.revision,seed);
                    mem.due=0;
                }
                if(now<mem.due)continue;
                if(g.credit<0&&!first&&s!=passenger){
                    if(next<0)next=index;
                    continue;
                }
                if(moves.Space<225){
                    if(updates.used>4){updates.Post(g.connection,Kind.Team);updates.Begin(g.epoch);}
                    moves.Post(g.connection,Kind.Pose,false);
                    moves.Begin(g.epoch);moves.F(clock);
                }
                int start=moves.used;
                float dist=WriteSample(moves,mem,s,camera,driver!=null||viewer!=null,now);
                g.credit-=moves.used-start;
                mem.due=now+dist;
            }
            g.cursor=next>=0?next:0;
            if(updates.used>4)updates.Post(g.connection,Kind.Team);
            if(moves.used>8)moves.Post(g.connection,Kind.Pose,false);
            foreach(var x in g.known)if(x.Value.seen!=g.tick)g.obsolete.Add(x.Key);
            if(g.obsolete.Count>0){
                updates.Begin(g.epoch);
                foreach(int id in g.obsolete){
                    if(updates.Space<17){updates.Post(g.connection,Kind.Remove);updates.Begin(g.epoch);}
                    var final=g.known[id];
                    updates.U((uint)id);updates.H(final.revision);updates.B(final.loss);
                    if(final.loss!=0)updates.Short(final.impulse,80);
                    if(final.loss>1)updates.Turn(final.stand);
                    g.known.Remove(id);
                }
                updates.Post(g.connection,Kind.Remove);g.obsolete.Clear();
            }
            SendExtras(g,player,now);
            FieldControl.Frame(g,player,now);
            FieldSignals.Frame(g,player,now);
            FieldBarricade.Frame(g);
            FieldStand.Frame(g);
            FieldMedical.Frame(g,player,now);
            FieldGunner.Frame(g,player,now);
        }
        static partial void SendExtras(Peer g,Player player,float now);
        static partial void Snapshot(Kind k,ref Input p){
            switch(k){
                case Kind.Ack:Receipt(ref p);break;
                case Kind.Road:ReadRoad(ref p);break;
                case Kind.Order:Briefs(ref p);break;
                case Kind.Team:
                    while(p.Left>=37){
                        int id=(int)p.U(),serial=p.H();
                        var v=new Roster();v.Get(ref p,out var initial);
                        if(!p.ok||id<=0)return;
                        UpdateMember(id,serial,v,initial);
                    }
                    break;
                case Kind.Remove:
                    while(p.Left>=7){
                        int id=(int)p.U(),serial=p.H();
                        int loss=p.B();
                        var push=loss==0?V.zero:p.Short(80);
                        var turn=loss>1?p.Turn():Q.identity;
                        if(!p.ok||loss>3)return;
                        if(copies.TryGetValue(id,out var actor)&&actor.serial==serial)Retire(actor,loss,push,turn);
                    }
                    break;
                case Kind.Pose:
                    float stamp=p.F();
                    while(p.Left>7)ReadSample(ref p,stamp);
                    break;
                default:ExtraMessage(k,ref p);break;
            }
        }
        static partial void ExtraMessage(Kind k,ref Input p);
    }
}
