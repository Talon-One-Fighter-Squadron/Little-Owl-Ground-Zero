using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using M=UnityEngine.Matrix4x4;
using static UnityEngine.Mathf;

namespace AH16N {
    internal sealed partial class Rider {
        // The uniform's inverse bind transforms are rigid. Cache the basis in
        // quaternion form and transform just the translated origin per pose.
        static readonly Q[] localFrames=new Q[16];
        static readonly V[] localOrigins=new V[16];
        static void RestFrame(int i,Q bindRotation,M inv){
            localFrames[i]=Q.Inverse(bindRotation)*Q.Euler(0,180,0);
            localOrigins[i]=new V(inv.m03,inv.m13,inv.m23);
        }
        static void RigidPose(ref M dst,int i,V position,Q frame){
            var origin=frame*localOrigins[i];
            dst=M.Rotate(frame*localFrames[i]);
            dst.m03=position.x+origin.x;
            dst.m13=position.y+origin.y;
            dst.m23=position.z+origin.z;
        }
        // The native holstered prop is replaced by the carried kit. Preserve
        // its tiny uniform scale without a second matrix multiply.
        static void TinyProp(ref M dst,V position,Q frame){
            RigidPose(ref dst,3,V.zero,frame);
            const float k=.001f;
            dst.m00*=k;dst.m10*=k;dst.m20*=k;
            dst.m01*=k;dst.m11*=k;dst.m21*=k;
            dst.m02*=k;dst.m12*=k;dst.m22*=k;
            dst.m03=position.x+k*dst.m03;
            dst.m13=position.y+k*dst.m13;
            dst.m23=position.z+k*dst.m23;
        }
        static Q LinkRotation(V delta){
            // Shortest arc from down. Preserve Unity's handling of a zero
            // vector or a limb pointing exactly back along the reference axis.
            float mag=Sqrt(delta.x*delta.x+delta.y*delta.y+delta.z*delta.z);
            float w=mag-delta.y;
            if(w<.005f*mag||w>1.99995f*mag||mag<.0001f)return Q.FromToRotation(V.down,delta);
            float norm=1f/Sqrt(delta.x*delta.x+delta.z*delta.z+w*w);
            return new Q(-delta.z*norm,0,delta.x*norm,w*norm);
        }
        void FieldChain(int i,V a,V goal,V pole,Q end,bool compress=false){
            float r=lengths[i],s=lengths[i+1];
            V f=goal-a;
            float len=f.magnitude;
            float d=Clamp(len,Abs(r-s)+.001f,r+s-.0003f);
            f=len>.00001f?f/len:V.zero;
            V side=pole-f*V.Dot(pole,f);
            float dot=side.sqrMagnitude;
            float k=(d*d+r*r-s*s)/(2*d);
            V bend=f*k;
            if(dot>1e-10f)bend+=side*Sqrt(Max(0,r*r-k*k)/dot);
            V b=a+bend,c=a+f*d;
            Bone(i,a,LinkRotation(b-a));Bone(i+1,b,LinkRotation(c-b));
            // Closed field gloves cover the hand. AirHand builds that
            // compressed skin transform once, directly from this result.
            if(compress){poseP[i+2]=c;poseR[i+2]=end;}
            else Bone(i+2,c,end);
        }
    }
}
