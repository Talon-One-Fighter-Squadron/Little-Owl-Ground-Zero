using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal sealed partial class Person {
        internal bool CanReachKit=>prone<.02f&&knee<.04f&&!managedKnee&&!team.guardPost;
        // Set the rifle across the webbing, take a wide two-handed grip, then
        // guide the rear end past the right elbow before engaging the sling.
        void RecoverTube(ref Posture p,float height,LostKit k,float t){
            float reach=E(.035f,.31f,t);
            float free=E(.72f,.935f,t);
            float bent=reach*(1-E(.418f,.753f,t));
            p.pitch+=bent*44;
            p.nod+=bent*9;
            p.look=Lerp(p.look,0,bent);
            p.secure=E(0,.206f,t)*(1-E(.746f,.997f,t));
            p.brace=E(.063f,.311f,t)*(1-E(.516f,.768f,t));
            p.release=E(.124f,.316f,t)*(1-free);
            p.openRight=E(.445f,.71f,t)*(1-free);
            bool aa=k.tube==TubeRole.Stinger;
            V root=point+V.up*height+facing*p.shift;
            var inv=Q.Inverse(facing);
            V basePoint=inv*(k.at.ToLocalPosition()-root);
            Q rest=inv*k.angle;
            bool reverse=(rest*V.forward).x>0;
            float rise=E(.329f,.702f,t),round=E(.662f,.968f,t);
            // Intermediate keys are all in the body frame. Exiting on either
            // side of the tube must not flip the intermediate shortest arc.
            float hand=reverse?1:-1;
            float sign=aa?0:121;
            Q upright=Q.Euler(-71,hand*62,0)*Q.AngleAxis(sign+hand*58,V.forward);
            Rider.PickupRack(in p,aa,out var home,out var rack);
            V high=new V(.32f,aa?.237f:.182f,.385f);
            V local=V.Lerp(basePoint,high,rise)+new V(-.052f,.083f,.13f)*Sin(PI*rise);
            local=V.Lerp(local,home,round)+new V(.126f,.057f,.018f)*Sin(PI*round);
            Q rot=Q.Slerp(Q.Slerp(rest,upright,rise),rack,round);
            k.item.SetPositionAndRotation(root+facing*local,facing*rot);
            float width=aa?.054f:.083f;
            p.leftGoal=local+rot*new V(0,0,-hand*.227f)+new V(-.026f,width*.71f,-width*.51f);
            p.rightGoal=local+rot*new V(0,0,hand*.146f*(1-rise))+
                new V(.017f,width*.67f,-width*.49f);
            p.rightGoal=V.Lerp(p.rightGoal,new V(.285f,.265f,.054f),E(.68f,.899f,t));
            p.leftFacing=Q.Slerp(Q.Euler(56,55,-28),Q.Euler(19,26,13),rise);
            p.rightFacing=Q.Slerp(Q.Euler(54,-55,21),Q.Euler(0,-84,0),rise);
        }
    }
}
