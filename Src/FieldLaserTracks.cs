using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;
namespace AH16N.Airborne {
    internal static partial class FieldSignals {
        // Three manually acquired contacts per player. No world search and no
        // target IDs accepted from the operator. A lock follows the visible
        // point on a hull even when its transform centre is below ground.
        internal struct Patch {
            internal Unit unit;
            internal V local;
            internal V Point=>unit.transform.TransformPoint(local);
        }
        internal sealed class Tracks {
            internal readonly Patch[] points=new Patch[3];
        }
        internal static V MarkPoint(Kit k,int slot){
            var u=k.Mark(slot);
            if(!u)return default;
            if(!k.auto&&!AirNetwork.Client&&k.tracks!=null&&k.tracks.points[slot].unit==u)
                return k.tracks.points[slot].Point;
            return AirWatch.Centre(u);
        }
        internal static void CollectMarks(Aircraft a,int code,List<Unit> output){
            output.Clear();
            if(!a||a.disabled||!a.NetworkHQ||code<1||code>4)return;
            var side=a.NetworkHQ;
            V eye=a.transform.position,axis=a.transform.forward;
            for(int i=0;i<active.Count;i++){
                var k=active[i];
                if(k.side!=side||k.tool!=Laser||k.code!=code||k.state!=Response.Paint)continue;
                for(int j=0;j<3;j++){
                    var u=k.Mark(j);
                    if(!u||!side.IsTargetLased(u)||!Identified(side,u)||output.Contains(u))continue;
                    V delta=AirWatch.Centre(u)-eye;
                    if(delta.sqrMagnitude<=15000f*15000f&&V.Dot(delta,axis)>0)output.Add(u);
                }
            }
        }
        static Unit HitUnit(RaycastHit hit){
            var col=hit.collider;
            if(!col)return null;
            var unit=col.TryGetComponent<IDamageable>(out var part)?part.GetUnit():null;
            return unit?unit:col.GetComponentInParent<Unit>();
        }
        // Hold the visible surface instead of the transform origin. A
        // soldier's collider is much thinner than a vehicle's hull.
        static V LaserAnchor(Unit u,V point,V direction)=>
            u.transform.InverseTransformPoint(point+direction*(u is Container ? .02f : .08f));
        // SurveyRay has already resolved the first solid collider. A foot
        // proxy has its transform at the boots, below a visible torso.
        static bool VisibleHit(Unit u,V eye)=>u is Container||u.LineOfSight(eye,1000f);
        static bool StillVisible(Kit k,V eye,Patch patch){
            var u=patch.unit;
            if(!Identified(k.side,u))return false;
            V delta=patch.Point-eye;
            if(!(delta.sqrMagnitude>.01f&&delta.sqrMagnitude<=LaserRange*LaserRange))return false;
            var hit=SurveyRay(k.owner,eye,delta.normalized);
            return HitUnit(hit)==u&&VisibleHit(u,eye);
        }
        static void RemoveMark(Kit k,int index){
            if(index==0&&!k.Mark(1)){
                ClearSight(k,Response.Lost);
                return;
            }
            var all=k.tracks.points;
            FreeSpot(k,k.Mark(index));
            for(int j=index;j<2;j++)all[j]=all[j+1];
            all[2]=default;
            if(index==0){
                k.spot=all[0].unit;k.targetId=k.spot?k.spot.NetId:0;
            }
            Change(k);
        }
        static void Trace(Kit k,float now){
            k.recheck=now+.112f;
            V eye=FieldStand.Origin(k.owner);
            var hit=SurveyRay(k.owner,eye,k.direction);
            var pick=HitUnit(hit);
            if(!Identified(k.side,pick)||!VisibleHit(pick,eye))pick=null;
            bool lost=k.spot||k.state==Response.Lost||k.state==Response.Masked;
            // The central sample already verifies the current mark. Validate
            // just the other occupied slots at the existing sight cadence.
            if(k.tracks!=null){
                for(int i=2;i>=0;i--){
                    var patch=k.tracks.points[i];
                    if(ReferenceEquals(patch.unit,null)||pick&&patch.unit==pick)continue;
                    if(!StillVisible(k,eye,patch))RemoveMark(k,i);
                }
            }
            if(pick){
                var all=(k.tracks??(k.tracks=new Tracks())).points;
                for(int i=0;i<all.Length;i++){
                    var u=k.Mark(i);
                    if(u&&u!=pick)continue;
                    if(!u){
                        if(i==0)SetSpot(k,pick);
                        else RegisterSpot(k,pick);
                        Change(k);
                    }
                    all[i]=new Patch{unit=pick,local=LaserAnchor(pick,hit.point,k.direction)};
                    break;
                }
            }
            if(k.spot){
                var head=MarkPoint(k,0);
                int range=RoundToInt(pick==k.spot?hit.distance:(head-eye).magnitude);
                int air=Benefit(k.side,head);
                if(k.state!=Response.Paint||k.distance!=range||k.receivers!=air||k.targetId!=k.spot.NetId){
                    k.state=Response.Paint;k.targetId=k.spot.NetId;k.distance=range;k.receivers=air;
                    Change(k);
                }
                return;
            }
            int metres=RoundToInt(hit.distance);
            if(!hit.collider)ClearSight(k,lost?Response.Lost:Response.Scan);
            else ClearSight(k,lost?Response.Masked:Response.Range,metres);
        }
        static void RestoreMarks(Kit k,Unit first,Unit second,Unit third){
            // Resolve only identities the receiving faction already knows.
            // Collapse missing slots without ever double-registering a unit.
            if(!first){first=second;second=third;third=null;}
            if(!first){first=second;second=null;}
            if(!second){second=third;third=null;}
            if(ReferenceEquals(k.spot,first)&&ReferenceEquals(k.Mark(1),second)&&ReferenceEquals(k.Mark(2),third))return;
            if(!second&&k.tracks==null){SetSpot(k,first);return;}
            var all=(k.tracks??(k.tracks=new Tracks())).points;
            for(int i=0;i<3;i++){
                var u=k.Mark(i);
                if(!ReferenceEquals(u,null)&&!ReferenceEquals(u,first)&&!ReferenceEquals(u,second)&&!ReferenceEquals(u,third))
                    FreeSpot(k,u);
            }
            void Add(Unit u){
                if(u&&u!=k.spot&&u!=all[1].unit&&u!=all[2].unit)RegisterSpot(k,u);
            }
            Add(first);Add(second);Add(third);
            k.spot=first;all[0].unit=first;all[1].unit=second;all[2].unit=third;k.status=null;
        }
    }
}
