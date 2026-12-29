using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
using static AH16N.Airborne.Person;

namespace AH16N.Airborne {
    internal sealed partial class Flight {
        // Only outstanding drops, never a scan over everyone or every body.
        readonly List<LostKit> looseTubes=new List<LostKit>(4);
        internal void LeaveTube(Person who){
            if(who.launcher==TubeRole.None||who.remainingTubes<1||!who.rig.HasTube||
                who.on||who.van!=null||who.team==null||who.state!=State.Field)return;
            var kit=new LostKit(who);
            if(kit.floor)looseTubes.Add(kit);
        }
        void RecoveryTick(float now){
            for(int i=looseTubes.Count-1;i>=0;i--){
                var drop=looseTubes[i];
                if(!drop.UpdateTube(now))looseTubes.RemoveAt(i);
            }
        }
    }
    internal sealed partial class Team {
        internal void RefitAT(Person p){
            if(sectionAT==null||sectionAT.state==State.Gone||sectionAT.remainingTubes==0)sectionAT=p;
            var paired=sectionPeer;
            if(paired!=null&&paired.faction==faction&&(paired.sectionAT==null||
                paired.sectionAT.state==State.Gone||paired.sectionAT.remainingTubes==0))
                paired.sectionAT=p;
        }
        Team sectionPeer;
        internal void RedirectRecovery(LostKit kit)=>kit.RedirectTube(Time.time,this,sectionPeer);
        internal bool CanRecover(){
            if(order==Instruction.Ride||order==Instruction.Recall||truck!=null)return false;
            return true;
        }
    }
    internal sealed partial class LostKit {
        internal readonly TubeRole tube;
        readonly Team source;
        Team redirected,pairedOrder;
        float orderGrace;
        readonly StingerArt.Fold sight;
        readonly float reuseAt;
        readonly int rounds;
        bool taken;
        float lastRange;
        float gainBy;
        internal LostKit(Person p){
            source=p.team;
            tube=p.launcher;
            rounds=p.remainingTubes;
            reuseAt=p.readyAgain;
            p.StandDown();
            item=p.rig.RemoveTube(out sight);
            p.remainingTubes=0;p.launcher=TubeRole.None;
            item.SetParent(Flight.action.transform,true);
            since=Time.time;
            origin=item.position.ToGlobalPosition();from=item.rotation;
            V right=p.facing*V.right;
            V across=right*.88f;
            V loc=p.point;
            if(!Physics.SphereCast(loc+V.up*.44f,.146f,right,out _,across.magnitude,
                PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore))loc+=across;
            // Rest on a side, with the axis tangent to the actual ground.
            if(!Transport.Support(loc+V.up*.64f,1.4f,out var g,out var normal)||g.y<=Datum.LocalSeaY+.02f){
                UnityEngine.Object.Destroy(item.gameObject);return;
            }
            V axis=V.ProjectOnPlane(p.direction,normal).normalized;
            angle=Q.LookRotation(axis,normal)*Q.Euler(0,0,-90);
            float thickness=tube==TubeRole.Stinger?.094f:.153f;
            at=(g+normal*thickness).ToGlobalPosition();
            floor=true;
            duration=Clamp(Sqrt(2*Max(.07f,item.position.y-g.y)/9.81f),.24f,.71f);
            next=since+duration+.09f;
        }
        static bool Eligible(Person p){
            return p!=null&&p.state==State.Field&&!p.on&&p.van==null&&!p.ride&&p.health>0&&
                p.body&&!p.body.disabled&&p.launcher==TubeRole.None&&p.crew==null&&p.team!=null&&
                p.team.order!=Instruction.Recall&&p.team.order!=Instruction.Ride&&
                !p.vaulting&&!p.stationKeeping&&p.collect==null&&!p.RaisingOrder&&!p.stores.changing&&
                p.ClearOfLanding&&!p.Sheltered&&p.CanReachKit&&!FieldMedical.Busy(p);
        }
        internal static bool Reachable(Person p,GlobalPosition where,float limit,float back){
            V diff=Flat(where-p.boots);
            if(diff.sqrMagnitude>limit*limit)return false;
            return !p.team.Pushing||V.Dot(diff,p.team.push)>=-back;
        }
        // A loose tube can be reached from either broad side. Do not divert
        // people through walls or wait for a path round a building.
        bool TakeSide(Person p,V unit){
            V where=at.ToLocalPosition();
            V arm=unit*.378f;
            if(!GunStand.At(where-arm,out var step,out _)||Abs(step.y-where.y)>.39f||
               !Reachable(p,step.ToGlobalPosition(),11.5f,1.48f)||
               !TerrainFit.Free(step,p,null,.67f)||!TerrainFit.Walkable(p.point,step)||
               Physics.Linecast(step+V.up*.58f,where+V.up*.079f,
                   PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore))return false;
            if(Flat(step-p.point).sqrMagnitude>.4f&&!Footing.Leg(p.point,step,out _,.31f))return false;
            spot=step.ToGlobalPosition();face=unit;
            return true;
        }
        void OfferTube(float now){
            next=now+.72f+Min(1.84f,(now-since)*.054f);
            var nearby=Flight.action.space.Near(at,11);
            float best=float.PositiveInfinity;
            var broad=Flat(V.Cross(V.up,angle*V.forward)).normalized;
            while(nearby.Take(out var p)){
                if(now<orderGrace&&(p.team==redirected||p.team==pairedOrder))continue;
                if(p.team==null||p.team.faction!=source.faction||!Eligible(p)||p.Shifting(now)||
                    !p.team.CanRecover()||!Reachable(p,at,11,1.59f))continue;
                V offset=Flat(at-p.boots);
                float d=offset.sqrMagnitude;
                if(p.fear>.65f&&d>6.25f||p.Follows&&p.stores.lastReport>now-.52f&&d>25)continue;
                float score=d+(p.team==source?0:7)+(p.Follows?6:0);
                if(score>=best)continue;
                V first=V.Dot(broad,offset)>=0?broad:-broad;
                if(!TakeSide(p,first)&&!TakeSide(p,-first))continue;
                carrier=p;best=score;
            }
            if(carrier==null)return;
            assigned=now;gainBy=now+1.54f;
            lastRange=Flat(spot-carrier.boots).magnitude;
            carrier.Unwatch();carrier.WatchPost(now);
            carrier.collect=this;carrier.meeting=spot;
            carrier.wantShoulder=false;carrier.ClearPlant();
        }
        internal void RedirectTube(float now,Team team,Team peer){
            // Give this section time to clear the pickup on an explicit order.
            // A different section walking past may still take it.
            redirected=team;pairedOrder=peer;orderGrace=now+7.5f;
            AbandonTube(now);
        }
        internal void AbandonTube(float now){
            if(carrier!=null&&carrier.collect==this){
                carrier.collect=null;carrier.meeting=carrier.boots;carrier.wantShoulder=false;
            }
            if(action>.29f&&item){
                origin=item.position.ToGlobalPosition();from=item.rotation;
                since=now;duration=.35f;
            }
            carrier=null;action=0;next=now+.94f;
        }
        internal bool UpdateTube(float now){
            if(taken)return false;
            if(!item){AbandonTube(now);return false;}
            if(carrier==null&&now-since>52f){
                UnityEngine.Object.Destroy(item.gameObject);return false;
            }
            if(now<since+duration){
                float u=Clamp01((now-since)/duration);
                item.SetPositionAndRotation(V.Lerp(origin.ToLocalPosition(),at.ToLocalPosition(),u*u),
                    Q.Slerp(from,angle,Ease(u)));
                return true;
            }
            if(carrier!=null){
                if(carrier.state!=State.Field||carrier.on||!carrier.body||carrier.body.disabled||
                   carrier.collect!=this||!carrier.team.CanRecover()||now-assigned>10){
                    AbandonTube(now);return true;
                }
                if(now>=gainBy&&action==0){
                    float r=Flat(spot-carrier.boots).magnitude;
                    if(r>.28f&&r>lastRange-.16f){AbandonTube(now);return true;}
                    lastRange=r;gainBy=now+1.4f;
                }
            }
            if(action==0)item.SetPositionAndRotation(at.ToLocalPosition(),angle);
            if(carrier==null&&now>=next)OfferTube(now);
            return true;
        }
        internal void AcceptTube(float now){
            Person p=carrier;
            if(p==null||taken||!item||p.collect!=this||p.state!=State.Field||p.launcher!=TubeRole.None){
                AbandonTube(now);return;
            }
            p.rig.AttachTube(item,sight,tube==TubeRole.Stinger);
            p.launcher=tube;p.remainingTubes=rounds;p.readyAgain=Max(reuseAt,now+.18f);
            p.collect=null;p.meeting=p.boots;p.pace=0;
            if(tube==TubeRole.Javelin)p.team.RefitAT(p);
            taken=true;carrier=null;p.Foley(Noise.Lock,.31f);
        }
    }
}
