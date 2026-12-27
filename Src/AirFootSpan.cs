using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;
namespace AH16N.Airborne {
    internal sealed partial class Person {
        // Short proof segment for the centre under the boots. Each end must
        // hit the same static face. Leave the sole and obstacle probes alone.
        // Coordinates are local, so a change of floating origin invalidates it.
        struct FootSpan {
            V at,edge,plane;
            // Both chord endpoints must remain inside the same triangle.
            const float strideLength=.43f;
            float budget;
            bool live;
            static bool Down(V p,out RaycastHit h)=>
                Physics.Raycast(p+V.up*.495f,V.down,out h,1.14f,PhysicsLayers.StaticsMask,
                    QueryTriggerInteraction.Ignore)&&h.normal.y>.77f;
            static bool Interior(in RaycastHit hit){
                V a=hit.barycentricCoordinate;
                return a.x>.024f&&a.y>.024f&&a.z>.024f;
            }
            internal bool Find(V p,V dir,float travel,bool field,float room,out V hit){
                if(live){
                    float u=p.x-at.x,v=p.z-at.z;
                    if(field&&room>.36f&&travel<=budget&&Abs(p.y-at.y)<.22f&&
                       u*edge.x+v*edge.z>=0&&Abs(u*edge.z-v*edge.x)<.002f&&
                       u*u+v*v<=strideLength*strideLength){
                        hit=p;hit.y=at.y+plane.x*u+plane.z*v;
                        budget-=travel;return true;
                    }
                    live=false;
                }
                if(!Down(p,out var from)){hit=p;return false;}
                hit=from.point;
                if(!field||room<=.60f||travel>.082f||from.normal.y<.84f||
                   from.triangleIndex<0||from.colliderInstanceID==0||dir.sqrMagnitude<.99f||!Interior(in from))return true;
                at=hit;
                if(!Down(hit+dir*strideLength,out var to)||to.colliderInstanceID!=from.colliderInstanceID||
                   to.triangleIndex!=from.triangleIndex||!Interior(in to)||V.Dot(from.normal,to.normal)<.999995f)return true;
                var n=from.normal;
                plane=new V(-n.x/n.y,0,-n.z/n.y);
                if(Abs(at.y+plane.x*(to.point.x-at.x)+plane.z*(to.point.z-at.z)-to.point.y)>.001f)return true;
                // A raised seam (notably a helipad edge) can cross the interior
                // even when both support rays land on one terrain triangle.
                var chord=to.point-at;
                if(Physics.Raycast(at+V.up*.0015f,chord,chord.magnitude+.001f,PhysicsLayers.StaticsMask,
                       QueryTriggerInteraction.Ignore))return true;
                edge=dir;live=true;budget=strideLength;return true;
            }
        }
        FootSpan strideSpan;
    }
}
