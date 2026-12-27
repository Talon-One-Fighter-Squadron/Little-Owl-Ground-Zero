using System.Collections.Generic;
using NuclearOption.SavedMission;
using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    // Authored deliveries use saved sites. Live map orders run a bounded
    // survey once when clicked, outside the pilot and troop updates.
    internal sealed partial class ZoneSurvey {
        readonly Aircraft air;
        readonly GlobalPosition[] pads;
        readonly float radius,ground;
        readonly bool rope;
        readonly bool drop;
        internal readonly bool elevated;
        Collider roof;
        static bool IsRoof(Collider c){
            if(!c||c is TerrainCollider||c.isTrigger)return false;
            if(c.attachedRigidbody&&!c.attachedRigidbody.isKinematic)return false;
            var unit=c.GetComponentInParent<Unit>();
            if(unit&&!(unit is Building))return false;
            return c is BoxCollider||unit is Building||c.GetComponentInParent<MapBuilding>();
        }
        internal static bool RoofAt(V point,out Collider roof){
            roof=null;
            if(!PathfindingAgent.RaycastTerrain(point,out var hit)||!IsRoof(hit.collider)||Abs(hit.point.y-point.y)>.6f)return false;
            roof=hit.collider;
            return true;
        }
        readonly float span;
        internal GlobalPosition site;
        internal bool valid,exhausted;
        internal int tested,replans;
        internal string reason;
        int next;
        // Scratch space and live reservations are shared on the main thread.
        static readonly Collider[] contacts=new Collider[96];
        static readonly List<ZoneSurvey> reserved=new List<ZoneSurvey>(4);
        static readonly int mask=PhysicsLayers.DefaultMask|PhysicsLayers.StaticsMask|PhysicsLayers.ShipsMask;
        static readonly V[] disk=Offsets();
        static V[] Offsets(){
            var d=new V[16];
            for(int j=0;j<16;j++){
                float a=j*PI*.25f+(j>=8?PI*.125f:0);
                d[j]=new V(Cos(a),0,Sin(a))*(j>=8?.51f:1f);
            }
            return d;
        }
        internal ZoneSurvey(Aircraft a,DropMark plan,Cabin c){
            air=a;pads=plan.pads;rope=plan.mode==Sortie.Rope;drop=plan.mode==Sortie.Jump;
            elevated=plan.elevated;
            // Space for rotors/wing tips, the entire tail and the open ramp.
            bool quad=c==Cabin.Tarantula;
            radius=drop?4:quad?17.5f:c==Cabin.Ibis?12f:7.25f;
            ground=drop?4:quad?11.8f:c==Cabin.Ibis?8.6f:4.75f;
            span=rope?38:drop?17:24;
        }
        internal void Clear(){
            if(valid)reserved.Remove(this);
            valid=false;
        }
        internal void Again(){
            Clear();replans++;
        }
        bool Blocked(V center,V half,Collider ownSurface,bool traffic=false){
            int n=Physics.OverlapBoxNonAlloc(center,half,contacts,Quaternion.identity,mask,QueryTriggerInteraction.Ignore);
            bool blocked=n==contacts.Length;
            for(int i=0;i<n;i++){
                var c=contacts[i];contacts[i]=null;
                if(blocked||!c||c==ownSurface)continue;
                if(air){
                    if(air.rb&&c.attachedRigidbody==air.rb||c.transform.IsChildOf(air.transform))continue;
                    // A pod may be mounted on a separately simulated fuselage
                    // part. Exclude only attached parts of this aircraft.
                    if(traffic||valid||GameManager.gameState==GameState.SinglePlayer){
                        var part=c.GetComponentInParent<UnitPart>();
                        if(part&&part.parentUnit==air&&!part.IsDetached())continue;
                    }
                }
                if(traffic&&c is TerrainCollider)continue;
                blocked=true;
            }
            return blocked;
        }
        bool Safe(V at,out GlobalPosition location,bool fromMap=false){
            location=default;
            if(GameManager.gameState!=GameState.Editor&&!(fromMap&&air&&AirCargo.Ready))return false;
            reason="No solid ground";
            if(!PathfindingAgent.RaycastTerrain(at,out var h))return false;
            var surface=h.collider;
            var basePoint=h.point;
            if(!surface)return false;
            if(roof){
                // Reject the street, adjacent buildings, parapets and roof edges.
                if(surface!=roof||Abs(basePoint.y-at.y)>.32f||h.normal.y<.999f)return false;
            }else{
                if(surface.attachedRigidbody||surface.GetComponentInParent<Unit>())return false;
                if(!(surface is TerrainCollider)&&!(surface is MeshCollider))return false;
                if(!drop&&surface is MeshCollider&&IsRoof(surface))return false;
            }
            if(!(surface is TerrainCollider)){
                var size=surface.bounds.size;
                if(size.x<ground*2||size.z<ground*2)return false;
            }
            float water=Max(Datum.LocalSeaY,WaterManager.GetPositionOnWater(basePoint).y)+.24f;
            if(h.normal.y<(drop?.88f:.995f)||basePoint.y<=water)return false;
            var here=basePoint.ToGlobalPosition();
            // Reject obstructions before the more expensive footprint pass.
            reason="Obstructed approach";
            if(Blocked(basePoint+V.up*(span*.5f+.36f),new V(radius,span*.5f,radius),null)){
                // Sloped ground can intersect the outer rotor square.
                if(Blocked(basePoint+V.up*(span*.5f+.36f),new V(radius,span*.5f,radius),surface))return false;
                if(Blocked(basePoint+V.up*(span*.5f+1.55f),new V(radius,span*.5f,radius),null))return false;
            }
            float low=basePoint.y,high=low;
            reason="Uneven footprint";
            for(int i=0;i<disk.Length;i++){
                V p=basePoint+disk[i]*(roof?ground+1.5f:ground)+V.up*2.4f;
                if(!Physics.Raycast(p,V.down,out var floor,4.8f,PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore)
                   ||floor.point.y<=water||floor.normal.y<(drop?.86f:.991f))return false;
                if(roof&&(floor.collider!=roof||Abs(floor.point.y-basePoint.y)>.15f))return false;
                high=Max(high,floor.point.y);low=Min(low,floor.point.y);
                if(high-low>(drop?1.65f:Min(.92f,ground*.117f)))return false;
            }
            reason=null;location=here;
            return true;
        }
        // A live click has a shorter search budget than a saved mission.
        // Both paths call the same landing-footprint validation.
        internal static bool MapPlan(Aircraft air,GlobalPosition wanted,out DropMark result){
            result=default;
            if(!air||!AirCargo.Ready)return false;
            var origin=wanted.ToLocalPosition();
            bool high=RoofAt(origin,out var surface);
            var s=new ZoneSurvey(air,new DropMark(Sortie.Land,wanted,null,high),Cabin.Find(air));
            if(high)s.roof=surface;
            var sites=new GlobalPosition[4];
            int n=0;
            // Bounded search: one centre plus at most 12 probes on each
            // of 10 rings. A rooftop click never falls back to the street.
            float step=high?2:4;
            float gap=s.radius*2+1.5f;
            for(int ring=0;ring<=10&&n<sites.Length;ring++){
                float r=step*ring+(ring>5?(ring-5)*(high?2:10):0);
                for(int k=0;k<(ring==0?1:12)&&n<sites.Length;k++){
                    float angle=(k+.5f*(ring%2))*(PI/6);
                    var sample=origin+new V(Cos(angle)*r,0,Sin(angle)*r);
                    var probe=sample.ToGlobalPosition();
                    if(s.Occupied(probe,reserved))continue;
                    bool used=false;
                    for(int j=0;j<n;j++)if(Near(probe,sites[j],gap)){used=true;break;}
                    if(used||!s.Safe(sample,out var found,true))continue;
                    sites[n++]=found;
                }
            }
            if(n==0)return false;
            if(n<sites.Length)System.Array.Resize(ref sites,n);
            result=new DropMark(Sortie.Land,sites[0],sites,high);
            return true;
        }
        internal static bool Plan(SavedAircraft entry,DropMark wanted,List<ZoneSurvey> busy,out DropMark result){
            result=wanted;
            if(wanted.mode==Sortie.Automatic||Cabin.Find(entry.type)==Cabin.Mercator&&wanted.mode==Sortie.Land)
                return true;
            var s=new ZoneSurvey(entry.Unit as Aircraft,wanted,Cabin.Find(entry.type));
            var sites=new List<GlobalPosition>(4);
            V origin=wanted.at.ToLocalPosition();
            bool high=!s.drop&&RoofAt(origin,out s.roof);
            if(wanted.elevated&&!high)return false;
            float end=high?Min(96,Max(s.roof.bounds.size.x,s.roof.bounds.size.z)):360;
            // One more metre than the full diameter keeps fallback landing
            // footprints independent even if the vehicle is off-centre.
            float spacing=2*s.radius+1.5f;
            for(float r=0;r<=end;r+=high&&r<12?2:r<24?4:r<72?8:r<160?14:24){
                int n=r==0?1:Clamp(CeilToInt(2*PI*r/(r<36?5:r<140?10:18)),8,96);
                for(int i=0;i<n;i++){
                    float angle=(i*Prime(n)%n)*(2*PI/n);
                    V pos=origin+new V(Sin(angle),0,Cos(angle))*r;
                    var point=pos.ToGlobalPosition();
                    // Save the very coordinates that passed. Unrounded boundary
                    // tests can move the aircraft back into a wall on reload.
                    point.x=Round(point.x*10)*.1f;point.z=Round(point.z*10)*.1f;
                    bool skip=!s.drop&&s.Occupied(point,busy);
                    for(int j=0;j<sites.Count&&!skip;j++)skip=Near(point,sites[j],spacing);
                    if(skip||!s.Safe(point.ToLocalPosition(),out var g))continue;
                    g.y=Round(g.y*10)*.1f;
                    sites.Add(g);
                    if(sites.Count==1)end=Min(end,r+Max(56,spacing*2.6f));
                    if(s.drop||sites.Count==4){end=-1;break;}
                }
            }
            if(sites.Count==0)return false;
            s.site=sites[0];
            if(!s.drop)busy.Add(s);
            result=new DropMark(wanted.mode,s.site,sites.ToArray(),high);
            return true;
        }
        static bool Near(GlobalPosition a,GlobalPosition b,float range){
            float x=a.x-b.x,z=a.z-b.z;
            return x*x+z*z<range*range;
        }
        bool Occupied(GlobalPosition p,List<ZoneSurvey> others){
            for(int i=0;i<others.Count;i++){
                var other=others[i];
                if(other!=this&&(!air||other.air!=air)&&Near(p,other.site,other.radius+radius+1.5f))return true;
            }
            return false;
        }
        // Reserve from the saved or click-time results. Approach checks cover
        // late traffic and loss of the intended rooftop, without a new survey.
        internal bool Search(){
            if(valid||exhausted)return valid;
            while(pads!=null&&next<pads.Length){
                site=pads[next++];tested++;
                if(!drop&&Occupied(site,reserved))continue;
                valid=true;
                if(!drop)reserved.Add(this);
                return true;
            }
            reason="No remaining prechecked site";exhausted=true;return false;
        }
        static int Prime(int n)=>n%31==0?17:31;
        internal bool Recheck(){
            if(!valid||drop)return valid;
            // Only the few final traffic checks need to notice a destroyed roof.
            if(elevated){
                if(!Physics.Raycast(site.ToLocalPosition()+V.up*1.1f,V.down,out var hit,1.6f,
                    PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore)||hit.normal.y<.995f||
                    Abs(hit.point.ToGlobalPosition().y-site.y)>.25f)return false;
            }
            return !Blocked(site.ToLocalPosition()+V.up*(span*.5f+.45f),new V(radius,span*.5f,radius),null,true);
        }
        internal bool RopeClear(V top){
            if(!Physics.Raycast(top,V.down,out var hit,32,PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore)||
               hit.point.y<Datum.LocalSeaY+.24f||hit.normal.y<.991f||top.y-hit.point.y<4f||
               top.y-hit.point.y>FastLine.Limit)return false;
            V q=hit.point;
            float high=(top.y-q.y-.45f)*.5f;
            return !Blocked(q+V.up*(high+.45f),new V(.78f,high,.78f),null);
        }
    }
}
