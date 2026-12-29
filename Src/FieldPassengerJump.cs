using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace AH16N.Airborne {
    internal static partial class FieldPassenger {
        static bool underChute;
        static Q jumpTurn;
        static V jumpNeck;
        static float harness;
        static bool InJump(Person p)=>p!=null&&(p.state==State.Freefall||p.state==State.Canopy);

        // Once clear, move with the replicated skeleton. Filtering relative to
        // the aircraft at jet speed would drag the eye metres behind the body.
        static void ShowJump(Transform hip,float dt){
            var rotation=hip.rotation;
            var neck=Q.Inverse(rotation)*(PassengerEye(viewer.rig,hip)-hip.position);
            if(!underChute){
                underChute=true;harness=0;
                jumpNeck=neck;
                jumpTurn=cabin?cabin.rotation*cabinTurn:rotation;
                shiftUntil=0;
                DropLamp();StowAA();StowRope();
            }
            bool canopy=viewer.state==State.Canopy;
            var pivot=viewer.chute?.RiserAnchor;
            float loaded=canopy&&pivot?SmoothStep(0,1,InverseLerp(.22f,.96f,viewer.bloom)):0;
            harness=Lerp(harness,loaded,1-Exp(-dt*10));
            jumpNeck=V.Lerp(jumpNeck,neck,1-Exp(-dt*21));
            var eye=hip.position+rotation*jumpNeck;
            if(pivot&&harness>.001f){
                V seat=pivot.TransformPoint(new V(0,.215f,-.145f));
                // As the canopy collapses its pivot can drift off the shoulder.
                eye+=V.ClampMagnitude(seat-eye,.42f)*harness;
            }
            // Derive heading from the shoulders through the belly-down phase.
            // The forward axis can pass through vertical at opening.
            V right=rotation*V.right;
            V heading=V.Cross(right,V.up);
            if(heading.sqrMagnitude>.01f){
                Q level=Q.LookRotation(heading,V.up);
                V nose=rotation*V.forward;
                float pitch=Atan2(-nose.y,V.Dot(nose,level*V.forward))*Rad2Deg;
                float roll=Asin(Clamp(right.y,-1,1))*Rad2Deg;
                Q aim=level*Q.Euler(Clamp(pitch*.63f,-19,53)+5*harness,0,Clamp(.55f*roll,-9,9));
                jumpTurn=Q.Slerp(jumpTurn,aim,1-Exp(-dt*11));
            }
            viewFov=Lerp(viewFov,FieldView.fieldOfView.Value,1-Exp(-dt*15));
            var look=jumpTurn*Q.Euler(headPitch,headYaw,0);
            FieldView.Pose(eye,look,viewFov);
            PresentChute(dt,eye,look);
        }
    }
}
