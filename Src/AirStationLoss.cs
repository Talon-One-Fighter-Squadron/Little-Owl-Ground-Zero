using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N {
    internal sealed partial class LastPose {
        // The feed operator bends over the right side of the pedestal, the
        // gunner sits to its rear. On loss, slump to the free side of the
        // stand. This adds rolling momentum to the current pose. The floor,
        // links and limb contacts are still solved by the existing ragdoll.
        // A planted sole should not pin the body to the tripod when the
        // person's weight has come off it. Reapply grip as the boot settles.
        bool releasingPost;
        float StationFriction(int bone){
            if(!releasingPost||life>=.47f||bone<7||bone>18||bone>9&&bone<13||bone==16)
                return life<.62f?.29f:.55f;
            return Lerp(.014f,.29f,SmoothStep(0,1,InverseLerp(.285f,.47f,life)));
        }
        internal void ReleaseStation(Q heading,bool gunner){
            var origin=basePosition.ToLocalPosition();
            var side=heading*(gunner?V.left:V.right);
            var aft=heading*V.back;
            var dir=side;
            for(int i=0;i<3;i++){
                dir=i==0?side:i==1?(side+aft)*.70710678f:aft;
                if(Physics.SphereCast(origin+V.up*.50f,.26f,dir,out _,1.12f,
                    PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore))continue;
                if(!Transport.Support(origin+dir*.88f+V.up*.45f,.89f,out var floor,out var normal)||
                    Abs(floor.y-origin.y)>.215f||normal.y<.86f)continue;
                releasingPost=true;
                var roll=Q.Inverse(frame)*dir*(interval/Max(.75f,scale));
                for(int j=0;j<used;j++){
                    var here=pos[j];
                    float weight=Clamp01((here.y-.09f)*1.37f);
                    prev[j]-=roll*(1.28f+weight*1.035f);
                }
                return;
            }
        }
    }
}
