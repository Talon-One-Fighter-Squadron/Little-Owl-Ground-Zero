using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal static partial class AirNetwork {
        internal static readonly Dictionary<int,Mirror> copies=new Dictionary<int,Mirror>(128);
        internal static readonly Dictionary<uint,Team> units=new Dictionary<uint,Team>(32);
        internal sealed partial class Mirror {
            internal int id,serial;
            internal Roster info;
            internal Person member;
            internal Sample before,latest;
            internal float updated,duration,retry;
            internal bool fresh,active;
            internal Unit anchor;
            BoxCollider basketProxy;
            internal V initial;
            bool boardingCut,benchBlend;
            float boardingUntil;
            V hipOffset;
            Q headingOffset;
            internal void Accept(in Sample s){
                if(fresh&&s.clock<latest.clock)return;
                float gap=s.clock-latest.clock;
                if(active&&(s.frame!=latest.frame||s.seat!=latest.seat)){
                    boardingCut=s.frame!=0&&gap>=0&&gap<.65f&&
                        (s.seat||info.state==State.Climb||info.state==State.Mount||info.state==State.Road);
                    boardingUntil=0;
                }
                bool cut=!fresh||gap>.65f||s.frame!=latest.frame||s.seat!=latest.seat||
                     (latest.root-s.root).sqrMagnitude>400;
                before=cut?s:latest;
                duration=cut?0:Clamp(gap,.025f,.26f);
                latest=s;updated=Time.unscaledTime;
                fresh=true;
            }
            // The previous sample may be in global coordinates and the next
            // in the moving cabin. Ease the rendered residual in cabin space
            // only, leaving the reported feet, velocity and facing intact.
            void JoinBoarding(Rider rig,float now,ref V v,ref Q q){
                if(benchBlend&&(boardingUntil<=now||boardingCut)){
                    rig.Rise(1);benchBlend=false;
                }
                if(!anchor||latest.frame==0)return;
                var tr=anchor.transform;
                if(boardingCut){
                    boardingCut=false;
                    rig.ReadTransform(out V old,out Q turn);
                    if((old-v).sqrMagnitude>1.3f*1.3f)return;
                    hipOffset=tr.InverseTransformVector(old-v);
                    headingOffset=Q.Inverse(q)*turn;
                    boardingUntil=now+.17f;
                    if(latest.owl&&latest.bench){rig.Recover(rig);benchBlend=true;}
                }
                if(now>=boardingUntil)return;
                float u=Clamp01(1-(boardingUntil-now)/.17f);
                float weight=1-SmoothStep(0,1,u);
                v+=tr.TransformVector(hipOffset)*weight;
                q*=Q.Slerp(Q.identity,headingOffset,weight);
                if(benchBlend)rig.Rise(u);
            }
            internal void Unbind(){
                if(basketProxy)basketProxy.enabled=true;
                basketProxy=null;
                var b=member;if(b==null)return;
                if(b.team!=null){
                    var row=b.team.members;
                    for(int i=0;i<row.Length;i++)if(row[i]==b)row[i]=null;
                }
                if(b.body)Flight.RemoveBody(b);
                if(b.on&&b.on.seats!=null&&b.slot>=0&&b.slot<b.on.seats.Length&&b.on.seats[b.slot]==b){
                    b.on.seats[b.slot]=null;
                    if(!b.on.remoteCounts)b.on.aboard=Max(0,b.on.aboard-1);
                }
                b.on=null;b.body=null;b.slot=-1;
            }
            internal void Bind(){
                var side=Entity<FactionHQ>(info.side);
                if(!side||!Flight.action||!AirCargo.model)return;
                var flight=Flight.action;
                if(!units.TryGetValue(info.team,out var team)){
                    team=new Team((int)info.team,null,null,side);
                    units.Add(info.team,team);flight.groups.Add(team);
                }
                team.remoteMapKey=info.splitKey;
                if(info.origin!=0)team.origin=Entity<Aircraft>(info.origin);
                if(member==null){
                    bool pala=side.faction&&(Rider.IsPala(side.faction.factionName)||Rider.IsPala(side.faction.factionTag));
                    member=new Person(info.job,info.row,flight.transform,info.tube,id,pala);
                    flight.people.Add(member);member.rig.InWorld();
                    member.rig.Root.gameObject.SetActive(false);
                    member.boots=new GlobalPosition(initial);
                    member.rig.Root.position=member.boots.ToLocalPosition();
                }else if(member.launcher!=info.tube){
                    if(member.launcher!=TubeRole.None&&member.rig.HasTube){
                        var t=member.rig.RemoveTube(out _);if(t)Object.Destroy(t.gameObject);
                    }
                    member.launcher=info.tube;
                    if(info.tube!=TubeRole.None)member.FitLauncher(info.row);
                }
                var b=member;b.team=team;
                if(b.role!=info.job)b.simulation=null;
                b.role=info.job;b.health=info.hp*(1f/255);b.assistingId=info.assistingId;b.remoteOccupied=info.claimed;
                if(b.medical!=info.medical){
                    b.medical=info.medical;
                    FieldMedical.Fit(b);
                }
                b.remainingTubes=info.remaining;b.state=info.state;
                b.slot=info.slot;team.members[info.row]=b;
                if(info.body!=0&&!b.body){
                    b.body=Entity<Container>(info.body);
                    if(b.body){
                        Flight.AddBody(b);
                        if((b.medical&Triage.Sling)!=0&&b.body.TryGetComponent<BoxCollider>(out var proxy)&&proxy.enabled){
                            basketProxy=proxy;proxy.enabled=false;
                        }
                    }
                }
                if(info.carrier!=0&&!b.on){
                    anchor=Entity<Unit>(info.carrier);
                    if(anchor is Aircraft a){
                        var deck=AirCargo.LiftDeck(a);
                        if(deck&&deck.seats!=null&&info.slot>=0&&info.slot<deck.seats.Length){
                            deck.StartMirror();
                            if(!deck.remoteCounts&&deck.seats[info.slot]==null)deck.aboard++;
                            deck.seats[info.slot]=b;b.on=deck;
                        }
                    }
                }
                BindExtra();
            }
            partial void BindExtra();
            internal void Show(float now,float local){
                var b=member;
                if(now>=retry&&(b==null||info.body!=0&&!b.body||info.carrier!=0&&!b.on&&!(anchor is Ship)||info.origin!=0&&!b.team.origin)){
                    retry=now+.32f;Bind();b=member;
                }
                if(!fresh||b==null||!b.rig.Exists)return;
                var f=latest;
                if(f.frame!=0&&(!anchor||anchor.NetId!=f.frame)){
                    anchor=Entity<Unit>(f.frame);
                    if(!anchor)return;
                }
                float t=duration<=.001f?1:Clamp01((now-updated)/duration);
                V v=V.LerpUnclamped(before.root,f.root,t);
                Q q=Q.Lerp(before.turn,f.turn,t);
                if(f.frame!=0){
                    var parent=anchor.transform;
                    v=parent.TransformPoint(v);q=parent.rotation*q;
                }else v=new GlobalPosition(v).ToLocalPosition();
                if(!active){
                    b.rig.Place(v,q);
                    b.rig.Root.gameObject.SetActive(true);active=true;
                }
                b.facing=q;
                b.pace=duration<=.001f?0:Min(9,(latest.root-before.root).magnitude/duration);
                b.boots=(v-V.LerpUnclamped(before.rise,f.rise,t)).ToGlobalPosition();
                var rig=b.rig;
                rig.mirrorFrame=f.frame!=0?anchor:null;
                if(boardingCut||benchBlend||boardingUntil>now)JoinBoarding(rig,now,ref v,ref q);
                if(f.support.set||post!=null||f.support.backpack||stowed)ShowStand(t);
                if(f.seat){
                    if(f.owl&&anchor&&info.slot>=0&&info.slot<8){
                        if(f.bench){
                            var motion=f.pose.launch;
                            motion.idx=info.slot;motion.now=local;
                            float scale=f.benchScale;
                            if(before.bench&&t<1){
                                BlendBench(in before.pose.launch,ref motion,t);
                                scale=Lerp(before.benchScale,scale,t);
                            }
                            rig.Place(v,q,scale);rig.Pose(motion);
                        }else rig.Sit(info.slot,anchor.transform,local);
                        rig.Render();
                    }else{
                        var seated=b.SeatedPose(local,b.on?b.on.sway:V.zero);
                        rig.Place(v,q);rig.AirPose(ref seated);
                    }
                    return;
                }
                Posture anim=f.pose;
                if(t<1){
                    Mix(before.pose,f.pose,t,out anim);
                    if((b.medical&Triage.Helping)!=0)MixAssistance(before.pose,f.pose,t,ref anim);
                }
                anim.time=local+b.seed;anim.launch.now=anim.time;
                if(b.signals!=null&&b.signals.tool!=0)FieldSignals.Present(b.signals,ref anim);
                if(b.state==State.Field||b.state==State.Approaching)
                    rig.FieldPose(ref anim,v,q,true,Flight.action.fieldSolves,true);
                else {rig.Place(v,q);rig.AirPose(ref anim);}
                if(f.silk){
                    if(b.chute==null)b.chute=new Chute(b);
                    b.cord=Lerp(before.cord,f.cord,t);b.bloom=Lerp(before.bloom,f.bloom,t);
                    b.chute.Lift(v+q*new V(0,.39f,-.13f),Q.Lerp(before.canopy,f.canopy,t),b.cord,b.bloom,b.seed);
                }else if(b.chute!=null){
                    b.chute.Remove();b.chute=null;
                }
                ShowExtra(now,v,q);
            }
            partial void ShowExtra(float now,V v,Q q);
        }
        static void ForgetEmpty(Team team){
            if(team==null||ConsolePage.Alive(team))return;
            units.Remove((uint)team.id);
            var world=Flight.action;
            if(!world)return;
            world.groups.Remove(team);
            world.page?.chosen.Remove(team);
        }
        static void UpdateMember(int id,int serial,in Roster entry,V initial){
            if(!Flight.action)Flight.SetupFlight();
            bool keepSelected=false;
            if(!copies.TryGetValue(id,out var actor)){
                actor=new Mirror{id=id,initial=initial};copies.Add(id,actor);
            }else{
                actor.Unbind();
                if(actor.info.team!=entry.team){
                    var old=actor.member?.team;
                    // Transfer a selected B element to its own reunited team only.
                    int key=actor.info.splitKey;
                    keepSelected=key>0&&key%3==2&&key/3-1==(int)entry.team&&old!=null&&
                        !ConsolePage.Alive(old)&&Flight.action.page?.chosen.Contains(old)==true;
                    ForgetEmpty(old);
                }
                if(actor.info.carrier!=entry.carrier||actor.info.ride!=entry.ride)actor.fresh=false;
            }
            actor.serial=serial;actor.info=entry;
            actor.Bind();actor.retry=Time.unscaledTime+.12f;
            if(keepSelected&&actor.member?.team!=null)Flight.action.page?.chosen.Add(actor.member.team);
        }
        // Only an observed, authoritative loss becomes a body. Losing sight of a
        // hostile, reboarding a vehicle or leaving the session is not a death.
        internal static void Fell(Person s,V force,Crew post){
            for(int i=0;i<peers.Count;i++){
                var g=peers[i];
                if(!g.ready||!g.known.TryGetValue(s.id,out var sent)||!sent.linked)continue;
                sent.loss=(byte)(post==null?1:post.gun==s?2:3);
                sent.impulse=force;
                if(post!=null)sent.stand=post.heading;
            }
        }
        static void Retire(Mirror actor,int loss,V push,Q turn){
            var b=actor.member;
            actor.ReleaseStand();
            if(b!=null){
                var source=b.body?b.body.transform:null;
                actor.Unbind();
                ForgetEmpty(b.team);
                if(Flight.action)Flight.action.people.Remove(b);
                b.chute?.Remove();
                if(loss!=0&&actor.active&&b.rig.Exists){
                    // LastPose still draws this rider. Keep its skinning buffer and
                    // material until FormationLease.OnDestroy, just as on the host.
                    b.rig.FillPose();
                    var root=b.rig.Root;
                    root.SetParent(null,true);
                    var fall=root.gameObject.AddComponent<LastPose>();
                    fall.Begin(b.rig,b.id,source?source:root,push);
                    if(loss>1)fall.ReleaseStation(turn,loss==2);
                    b.health=0;b.state=State.Gone;
                }else b.Dispose();
            }
            copies.Remove(actor.id);
        }
        static partial void ClearLocal(){
            foreach(var e in copies.Values){
                e.ReleaseStand();
                e.Unbind();
                if(e.member!=null)e.member.chute?.Remove();
            }
            copies.Clear();units.Clear();roadView.Clear();
            if(Client)Flight.Clear();
            ClearExtras();
        }
        static partial void ClearExtras();
        internal static void Present(){
            var now=Time.unscaledTime;var local=Time.time;
            foreach(var a in copies.Values)a.Show(now,local);
            DisplayExtras(now);
        }
        static partial void DisplayExtras(float now);
    }
    internal sealed partial class Deck {
        internal void StartMirror(){
            if(mirrored)return;
            mirrored=true;
            // The physical rack and its load remain native. Its preview figures
            // are superseded by the network roster on the first seat assignment.
            for(int i=0;i<seats.Length;i++){
                if(seats[i]!=null&&seats[i].on==this)seats[i].Dispose();
                seats[i]=null;
            }
            aboard=0;
        }
    }
}
