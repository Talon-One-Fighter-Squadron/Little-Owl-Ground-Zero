using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N {
    internal sealed partial class Rider {
        // Measured from the helmet mesh relative to joint 2. This lens ring is
        // angled in the source pose, including the forward tilt of the visor.
        internal static readonly V ViewSocket=new V(.0635f,.13484f,.16576f);
        internal static readonly V LensAxis=new V(.48707f,-.15305f,.85985f).normalized;
        internal static readonly Q AtSight=Q.Inverse(Q.LookRotation(LensAxis,V.up));
        // Second centre aperture of the same visor, surveyed in the bind mesh.
        internal static readonly V StockEye=new V(.115683f,.138991f,.129291f);
        internal static readonly V StockAxis=new V(.65568f,-.13968f,.74201f).normalized;
        internal static readonly Q AtStock=Q.Inverse(Q.LookRotation(StockAxis,V.up));
        internal static V GazeRest(Q torso,Q skull){
            return Dir(1)+torso*(Dir(2)-Dir(1)+new V(0,-.018f,.006f))+skull*ViewSocket;
        }
        internal V AimEye=>poseP[2]+poseR[2]*(kit.sight.x==0?StockEye:ViewSocket);
        internal bool AtGlass(){
            var optic=kit.weapon;
            var bore=optic.localRotation;
            bool right=kit.sight.x==0;
            var delta=Q.Inverse(bore)*(AimEye-optic.localPosition)-kit.sight;
            return delta.x*delta.x+delta.y*delta.y<.00072f&&Abs(delta.z)<.048f&&
                   V.Dot(poseR[2]*(right?StockAxis:LensAxis),bore*V.forward)>.995f;
        }
    }
}

namespace AH16N.Airborne {
    internal sealed partial class Person {
        // Resolve the two horizontal axes by leaning the trunk. Let the
        // adjustable post take up the vertical difference while the feet of
        // the stand stay planted. There is no stretch on the neck joint.
        void SettleBehind(ref Posture p,V support,Q aim,float weight,float dt,Crew station=null,Gear gun=null){
            var post=station??crew;
            p.handheld*=1-post.mount;
            p.cheek*=1-post.mount;
            // Retain the pre-mount pose as the cradle first takes the load.
            // Replacing it at the first fraction of mount travel causes a one
            // frame jump between the free and supported eyelines.
            float free=p.line*(1-post.mount);
            p.line=free+weight;
            Q mounted=aim*Q.Euler(0,0,-5.2f)*Rider.AtSight;
            p.eyeFrame=free>.0001f?Q.Slerp(p.eyeFrame,mounted,weight/p.line):mounted;
            // Keep the pedestal extended while the head leaves the ring
            // to change drums. Retract it only for packing or towing.
            float baseLift=post.cart?.23f*post.mount*(1-E(.019f,.492f,post.rolling)):0;
            if(weight<.001f){
                post.slide=MoveTowards(post.slide,baseLift,dt*1.1f);
                return;
            }
            // Let the gunner move over the forward knee as the mount tilts.
            // The stand and both planted contacts remain in world space.
            float steep=E(.30f,.824f,(aim*V.forward).y);
            float climb=steep*weight;
            p.shift=new V(0,-.012f,.143f)*climb;
            V brace=new V(-.009f,-.025f-.015f*steep,-.047f);
            support-=p.shift;
            p.inHand-=p.shift;
            V offset=aim*((gun??rig.kit).sight-post.Fulcrum);
            V target=support+offset-p.eyeFrame*Rider.ViewSocket-new V(0,.101f,-.003f);
            float yaw=Clamp(Atan2((aim*V.forward).x,(aim*V.forward).z)*Rad2Deg,-30,30);
            float twist=22f+yaw*.72f;
            V local=Q.AngleAxis(-twist,V.up)*target;
            float roll=-Asin(Clamp((local.x-brace.x)/(.489f+brace.y),-.382f,.382f));
            float y=(.489f+brace.y)*Cos(roll)+brace.x*Sin(roll),z=.054f+brace.z;
            float pitch=Asin(Clamp(local.z/Sqrt(y*y+z*z),-.36f,.481f))-Atan2(z,y);
            Q body=Q.Euler(pitch*Rad2Deg,twist,roll*Rad2Deg);
            var ideal=Rider.GazeRest(body,p.eyeFrame)+body*brace;
            float goal=Clamp(ideal.y-(support.y+offset.y),0,.592f);
            if(post.cart)goal=Max(goal,.23f+.335f*steep);
            post.slide=MoveTowards(post.slide,Max(baseLift,goal*weight),dt*1.08f);
            // At the stand's travel limit, a small neck adjustment covers the
            // residual across the glass. Preserve relief along the sight axis.
            V across=V.ProjectOnPlane(support+offset+V.up*post.slide-ideal,aim*V.forward);
            p.cheek+=(brace+Q.Inverse(body)*V.ClampMagnitude(across,.029f))*weight;
            p.pitch=Lerp(p.pitch,pitch*Rad2Deg,weight);
            p.twist=LerpAngle(p.twist,twist,weight);
            p.lean=LerpAngle(p.lean,roll*Rad2Deg,weight);
        }
    }
}
