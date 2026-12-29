using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal sealed partial class SortiePilot {
        FieldSignals.Arrival guidance;
        // AUTO can collect WIA at their current position. Do not call them
        // to the waiting point or touch orders, reservations or aid timers.
        List<(Team team,int order,float distance)> aidSignals;
        void WatchAid(Team g,float sq){
            if(g.LiveSeats()<2)return;
            if(aidSignals==null)aidSignals=new List<(Team,int,float)>(4);
            int at=0;
            while(at<aidSignals.Count&&aidSignals[at].distance<=sq)at++;
            if(at>=4)return;
            if(aidSignals.Count==4)aidSignals.RemoveAt(3);
            aidSignals.Insert(at,(g,g.redirections,sq));
        }
        internal void MarkApproach(float now){
            bool inbound=MapFlying&&PilotOK&&!waitingAtLZ&&!unloading&&!releasing&&collectingFlight&&
                (calls!=null||aidSignals!=null)&&survey!=null&&survey.valid&&!air.IsLanded()&&!air.disabled;
            if(!inbound){
                guidance?.Stop();
                return;
            }
            var g=guidance??(guidance=new FieldSignals.Arrival());
            if(!g.Prepare(air,survey.site,now))return;
            if(calls!=null)for(int i=0;i<calls.Count;i++){
                var t=calls[i].team;
                if(t.rendezvous==this)g.Consider(t,now,calls[i].concealed);
            }
            if(automatic&&aidSignals!=null)foreach(var item in aidSignals){
                var t=item.team;
                if(!t.rendezvous&&t.redirections==item.order&&FieldMedical.ForPickup(t)&&PickupDistance(t)<=100*100)
                    g.Consider(t,now,t.guardPost&&t.script!=null&&t.script.conditional);
            }
            g.Signal(now);
        }
    }

    internal static partial class FieldSignals {
        static float checkPickup;
        static void Approaches(Flight f,float now){
            checkPickup=now+.204f;
            for(int i=0;i<f.liftOrders.Count;i++){
                var job=f.liftOrders[i];
                if(job)job.MarkApproach(now);
            }
        }
        internal sealed class Arrival {
            Aircraft inbound;
            GlobalPosition pad;
            Person previous,candidate;
            float radius,range,rank,check,attempt;
            bool placed,quiet;
            int edges;
            internal void Interrupted(byte tool){
                if(tool==Chem)edges=Max(0,edges-1);
                else placed=false;
            }
            internal void Stop(){
                if(previous!=null&&previous.signals!=null&&previous.signals.auto&&previous.signals.tool>=Smoke)
                    Finish(previous.signals);
                previous=null;
            }
            internal bool Prepare(Aircraft air,GlobalPosition site,float now){
                if(check>now)return false;
                check=now+.17f;
                V offset=air.GlobalPosition()-site;
                float sq=offset.sqrMagnitude;
                if(sq>395*395||offset.y>160||offset.y<-.9f||
                   sq>115*115&&air.rb&&V.Dot(offset,air.rb.linearVelocity)>6*Sqrt(sq)){
                    Stop();return false;
                }
                // A pilot may change pads after a failed survey. Reuse any
                // markers still covering the new area, even on a replacement lift.
                if(inbound!=air||(pad-site).sqrMagnitude>30*30){
                    placed=false;edges=0;attempt=0;
                    var cabin=Cabin.Find(air);
                    radius=cabin==Cabin.Tarantula?19:cabin==Cabin.Ibis?14:9;
                }
                inbound=air;pad=site;range=Sqrt(sq);
                rank=float.PositiveInfinity;candidate=null;quiet=false;
                return true;
            }
            internal void Consider(Team team,float now,bool concealed=false){
                if(team.faction!=inbound.NetworkHQ||team.truck!=null||team.recall)return;
                if(Danger(team,now)){quiet=true;return;}
                quiet|=concealed;
                // No visible plume beside a cover position or a fresh enemy sighting.
                for(int i=0;i<team.memory.Length;i++){
                    var c=team.memory[i];
                    if(c.source!=null&&now-c.updated<8&&(c.last-pad).sqrMagnitude<950*950){quiet=true;break;}
                }
                for(int i=0;i<team.members.Length;i++){
                    var p=team.members[i];
                    if(p==null||p.state!=State.Field)continue;
                    quiet|=p.Sheltered||p.DirectLow>.64f&&!FieldMedical.Wounded(p);
                    if(!FieldReady(p)||!p.CanSignal||Busy(p)&&p!=previous)continue;
                    V leg=Person.Flat(p.boots-pad);
                    if(Max(Abs(leg.x),Abs(leg.z))<radius||leg.sqrMagnitude>52*52)continue;
                    float score=leg.sqrMagnitude-(p==previous?3500:p==team.chief?110:0);
                    if(score>=rank)continue;
                    rank=score;candidate=p;
                }
            }
            internal void Signal(float now){
                if(previous!=candidate)Stop();
                if(candidate==null)return;
                previous=candidate;
                var k=Equip(candidate);
                V to=inbound.transform.position-candidate.Eye;
                if(!Person.CanView(candidate.Eye,inbound,inbound.transform.position)){Stop();return;}
                k.deadline=now+.79f;
                if(k.auto&&k.tool>=Smoke&&k.tool<=Chem&&now<k.release+.42f)return;
                bool night=LevelInfo.i&&(LevelInfo.i.timeOfDay<5.6f||LevelInfo.i.timeOfDay>18.4f);
                if(!placed)placed=NearMarker(pad,now,candidate.team.faction);
                if(now>=attempt&&range>36&&range<355&&now>=k.nextThrow&&(!placed||night&&!quiet&&edges<2)){
                    byte tool=!placed?(night||quiet?Infrared:Smoke):Chem;
                    attempt=now+1.45f;
                    if(k.Count(tool)>0&&Begin(k,tool,true,now)){
                        k.deadline=now+.79f;
                        if(Cast(k,tool,now,inbound,pad,radius,edges)){
                            k.pending.arrival=this;
                            if(tool==Chem)edges++;else placed=true;
                            k.nextThrow=now+1.48f;k.deadline=now+1.1f;
                            return;
                        }
                        Finish(k);
                    }
                }
                if(range>165){Stop();return;}
                if(!Begin(k,range<40&&inbound.radarAlt<26?Lower:Guide,true,now))return;
                k.deadline=now+.79f;k.direction=to.normalized;
                candidate.Notice(to);
            }
        }

        const float Gravity=9.81f;
        const int MaxMarkers=48;
        static readonly List<Marker> markers=new List<Marker>(12);
        static uint nextMarker;
        internal sealed class Marker {
            internal uint serial;
            internal FactionHQ side;
            internal byte tool,colour;
            internal float released,duration,queuedAt;
            internal GlobalPosition origin,end;
            internal V velocity,normal;
            internal MarkerView view;
            internal bool cocked,hostSeen;
            internal Arrival arrival;
            internal bool castSound,sounded,lit;
            internal float Life=>tool==Smoke?38:tool==Infrared?95:125;
            internal V Point(float t){
                if(t>=duration)return end.ToLocalPosition();
                return origin.ToLocalPosition()+Arc(velocity,Max(0,t));
            }
        }
        static bool NearMarker(GlobalPosition site,float now,FactionHQ side){
            for(int i=markers.Count-1;i>=0;i--){
                var m=markers[i];
                if(m.side==side&&m.tool!=Chem&&now-m.released<m.Life-9&&
                   Person.Flat(m.end-site).sqrMagnitude<40*40)return true;
            }
            return false;
        }
        // Same camera-space release as the glove. Keep scripted landing
        // zone throws on their surveyed path.
        internal static V ThrowSocket(byte tool)=>tool==Smoke?
            new V(-.061f,-.024f,.49f):new V(-.063f,-.103f,.475f);
        static bool ThrowPoint(Kit k,byte tool,bool auto,out V start){
            Person p=k.owner;
            V eye=auto?p.Eye:p.DirectEye;
            V reach=auto?.265f*p.direction+V.down*.135f:Q.LookRotation(k.direction,V.up)*ThrowSocket(tool);
            start=eye+reach;
            return FieldMotor.Ray(p,eye,reach.normalized,reach.magnitude,out _)>=reach.magnitude;
        }
        static V ThrowVelocity(Kit k,byte tool){
            Person p=k.owner;
            V carry=Person.Flat(p.travelDir)*Min(4.6f,p.pace);
            return k.direction*(tool==Smoke?15.8f:12.25f)+V.up*3.65f+carry;
        }
        // Resample at release, including a change of direction even when
        // the thrower has stayed on the same spot. No sweep per frame.
        static bool FollowThrow(Kit k,Marker m){
            if(!ThrowPoint(k,m.tool,false,out var at))return false;
            V velocity=ThrowVelocity(k,m.tool);
            if((at-m.origin.ToLocalPosition()).sqrMagnitude<.0001f&&
                (velocity-m.velocity).sqrMagnitude<.0001f)return true;
            if(!Sweep(at,velocity,out var end,out var normal,out var duration)||
                duration<.035f||end.y<=Datum.LocalSeaY+.012f)return false;
            m.origin=at.ToGlobalPosition();m.end=end.ToGlobalPosition();
            m.velocity=velocity;m.duration=duration;m.normal=normal;
            return true;
        }
        static void ReleaseThrow(Kit k,bool commit){
            var m=k.pending;
            if(!commit||!k.auto&&!FollowThrow(k,m)){
                // Interrupted before release. Refund locally before the
                // updated stock snapshot. No marker was sent to any peer.
                markers.Remove(m);
                if(m.tool==Smoke)k.smoke++;else if(m.tool==Infrared)k.strobe++;else k.sticks++;
                m.arrival?.Interrupted(m.tool);
                k.release=-10;k.state=Response.Unsafe;Change(k);
            }
            else if(!k.auto)releaseRevision++;
            m.cocked=false;m.arrival=null;k.pending=null;
        }
        static bool Cast(Kit k,byte tool,float now,Aircraft air,GlobalPosition pad,float radius,int edge){
            if(markers.Count>=MaxMarkers)return false;
            Person p=k.owner;
            if(!ThrowPoint(k,tool,air,out var start))return false;
            V velocity,normal,end;
            float duration;
            if(air){
                V approach=Person.Flat(p.boots-pad).normalized;
                V lateral=V.Cross(V.up,approach);
                float side=V.Dot(LevelInfo.i?LevelInfo.i.GetWind():V.zero,lateral)<0?-1:1;
                if(tool==Chem&&edge==0)side=-side;
                // Aim outboard of the waiting file. A near-side throw never
                // crosses the surveyed rotor box, crew queue or approach.
                float width=tool==Chem?6.1f:10.6f;
                V target=p.point+side*width*lateral+approach*(tool==Chem?1.8f:4f);
                V across=Person.Flat(target-pad.ToLocalPosition());
                if(Max(Abs(across.x),Abs(across.z))<radius||!Footing.Ground(target,2.1f,out var ground)||
                    !TerrainFit.Place(ground)||!TerrainFit.Free(ground,p,null,2f))return false;
                V delta=ground-start;
                float t=tool==Chem?.91f:1.24f;
                velocity=delta/t+V.up*(Gravity*.5f*t);
                if(!Sweep(start,velocity,out end,out normal,out duration)||
                    (ground-end).sqrMagnitude>1||normal.y<.82f)return false;
                k.direction=velocity.normalized;
            }else{
                velocity=ThrowVelocity(k,tool);
                if(!Sweep(start,velocity,out end,out normal,out duration))return false;
            }
            if(end.y<=Datum.LocalSeaY+.012f||duration<.035f)return false;
            k.release=now+.328f;
            var m=new Marker{
                tool=tool,colour=(byte)k.Colour,side=p.team.faction,serial=++nextMarker,
                origin=start.ToGlobalPosition(),end=end.ToGlobalPosition(),velocity=velocity,
                normal=normal,duration=duration,released=k.release
            };
            markers.Add(m);
            k.pending=m;m.cocked=true;
            Prime(k.owner,tool);
            k.Consume(tool);
            k.state=Response.Thrown;Change(k);
            return true;
        }
        static V Arc(V velocity,float t)=>velocity*t+V.down*(.5f*Gravity*t*t);
        // Integrate once on the host. Reject walls and moving hulls rather
        // than pin a device to open air after a vehicle has driven away.
        static bool Sweep(V start,V velocity,out V end,out V normal,out float duration){
            V at=start;
            for(int i=1;i<=44;i++){
                float t=i*.105f;
                V next=start+Arc(velocity,t);
                V step=next-at;
                if(Physics.SphereCast(at,.038f,step,out var h,step.magnitude,Person.ray,QueryTriggerInteraction.Ignore)){
                    duration=t-.105f+.105f*(h.distance/Max(.001f,step.magnitude));
                    if(h.normal.y<.5f||h.rigidbody){
                        end=normal=default;
                        return false;
                    }
                    end=h.point;normal=h.normal;
                    return true;
                }
                at=next;
            }
            end=normal=default;duration=0;
            return false;
        }
    }
}
