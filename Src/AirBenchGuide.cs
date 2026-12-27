using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;
namespace AH16N.Airborne {
    // A cancelled ticket may leave a walker touching a moving skid.
    // Re-enabling collisions in penetration launches the aircraft. Only
    // that exceptional case needs a temporary, low-frequency recheck.
    internal sealed class SkidRelease : MonoBehaviour {
        internal BoxCollider walker;
        internal List<Collider> pending;
        internal Aircraft leaving;
        internal float releaseBy;
        float next;
        internal static bool Clear(BoxCollider a,Collider b){
            if(!a||!b||!a.enabled||!b.enabled||!b.gameObject.activeInHierarchy)return true;
            if(!Physics.GetIgnoreCollision(a,b))return true;
            if(a.bounds.Intersects(b.bounds)&&Physics.ComputePenetration(
                a,a.transform.position,a.transform.rotation,b,b.transform.position,b.transform.rotation,
                out _,out _))return false;
            Physics.IgnoreCollision(a,b,false);
            return true;
        }
        void FixedUpdate(){
            if(Time.time<next)return;
            next=Time.time+.14f;
            if(pending.Count>0&&leaving&&Time.time<releaseBy&&leaving.rb&&
                leaving.rb.linearVelocity.sqrMagnitude<.36f&&
                (transform.position-leaving.transform.position).sqrMagnitude<7.25f*7.25f)return;
            for(int j=pending.Count-1;j>=0;j--)
                if(Clear(walker,pending[j]))pending.RemoveAt(j);
            if(pending.Count==0)Destroy(this);
        }
    }
    internal sealed partial class Person {
        // Staging points belong to the pickup, never to the field AI.
        // Pass the nose on a side change. Approach perpendicular to the
        // runner instead of asking a diagonal line to cross the front skid.
        internal float benchGate,benchBlocked;
        // A skidding strut can move into the edge of the clearance capsule
        // after a ticket is issued. A cast from inside then has distance zero
        // in every direction. Find a free foothold and check the same face
        // from outside. A deeper overlap or a second obstacle stays blocked.
        bool LeaveSkid(Transform root,V feet,V local,float now){
            if(pace>.15f||Abs(local.x)>2f||Abs(local.z)>3.3f)return false;
            const float half=.277f,reach=.54f;
            var outwards=Flat(root.right).normalized*(local.x<0?-1:1);
            if(Footing.Sweep(feet,outwards,reach,half,out float gap,out var hit)||gap>.001f)return false;
            var rail=hit.collider;
            if(!rail||!rail.transform.IsChildOf(root)||(rail.name!="SkidL"&&rail.name!="SkidR"))return false;
            V ahead=Flat(root.forward).normalized*(local.z<0?-1:1);
            for(int k=0;k<3;k++){
                V dir=k==0?outwards:k==1?ahead:(ahead+outwards).normalized;
                if(!Footing.Ground(feet+dir*reach,.46f,out var mark)||
                   Abs(mark.y-feet.y)>.1f||Footing.Riser(feet,mark-feet))continue;
                // The reverse sweep may also be completely clear because
                // the runner is below normal shin height. In that case the
                // distance-zero hit had a synthetic normal, not a wall.
                if(!Footing.Sweep(mark,-dir,reach+.04f,half,out var back,out var edge)&&
                   (edge.collider!=rail||back<.36f||V.Dot(edge.normal,dir)<.52f))continue;
                // Reserve only that checked step, using the existing stride
                // and neighbour tests. Do not shift the body or the aircraft.
                way?.Clear();meeting=mark.ToGlobalPosition();advancing=true;
                marchSpeed=.61f;clearOfEdge=0;prefer=lastAhead=dir;
                stepCheck=.36f;stepGap=reach;
                checkQueue=arrange=now+.44f;
                return true;
            }
            return false;
        }
        internal bool GuideToBench(Transform root,V door,float now,int rank){
            V pos=root.InverseTransformPoint(point);
            float x=pos.x*queueSide;
            if(pos.sqrMagnitude>15f*15f||x>3.95f)return false;
            float z=root.InverseTransformPoint(door).z;
            V mark;
            // Keep an overtaking lane for each place in the queue. The
            // gate can move out around a stationary dismount, but never
            // folds back across the nose when the line advances.
            if(x<.27f){
                benchGate=Max(benchGate,5.17f+rank*1.52f+(queueSide>0?.76f:0));
                if(pos.z>3.05f&&advancing&&pace<.14f){
                    if(benchBlocked==0)benchBlocked=now+.69f;
                    else if(now>=benchBlocked){
                        benchGate=Min(12.5f,Max(pos.z,benchGate)+1.27f);
                        benchBlocked=now+1.05f;
                    }
                }else benchBlocked=0;
                float side=pos.x<0?-1:1;
                if(Abs(pos.x)<2.02f&&pos.z<2.89f)
                    mark=new V(side*2.66f,pos.y,pos.z);
                else if(pos.z<benchGate-.46f){
                    float lateral=Abs(pos.x)<2.02f?pos.x:side*(2.63f+rank*.59f);
                    mark=new V(lateral,pos.y,benchGate);
                }else mark=new V(queueSide*(2.65f+rank*.59f),pos.y,pos.z);
            }else if(x<1.43f||x<1.92f&&Abs(pos.z-z)>.465f){
                mark=new V(queueSide*(2.65f+rank*.59f),pos.y,pos.z);
            }else if(x<2.41f&&Abs(pos.z-z)>1.28f){
                mark=new V(queueSide*2.72f,pos.y,z);
            }else return false;
            if(now<arrange||Shifting(now))return true;
            V target=root.TransformPoint(mark);
            if(!Footing.Leg(point,target,out var step,.277f)){
                if(LeaveSkid(root,point,pos,now))return true;
                ApproachRamp(target,false,now);
                return true;
            }
            arrange=now+.159f;
            way?.Clear();meeting=step.ToGlobalPosition();advancing=true;
            marchSpeed=1.93f;checkQueue=clearOfEdge=0;
            return true;
        }
    }
}
