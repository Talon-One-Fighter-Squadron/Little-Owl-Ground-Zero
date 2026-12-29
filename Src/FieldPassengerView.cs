using System;
using UnityEngine;
using UnityEngine.Rendering;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal static partial class FieldPassenger {
        // A world snapshot survives the native state's brief restoration and
        // an origin shift between relinquishing and claiming the camera.
        struct ViewStart {
            internal int id;
            internal float until,fov;
            internal GlobalPosition point;
            internal Q turn;
            internal bool night;
            internal bool Near(Person p,V eye)=>p!=null&&p.id==id&&until>Time.unscaledTime&&
                (point.ToLocalPosition()-eye).sqrMagnitude<4f;
        }
        static ViewStart incoming,outgoing;
        static Person viewer;
        static Transform cabin;
        static V cabinEye;
        static Q cabinTurn;
        static float headYaw,headPitch,viewFov,checkBody;
        static Renderer[] passengerBody;
        static ShadowCastingMode[] passengerShadows;
        static bool atWindow;
        static float shiftUntil,shiftFov;
        static V shiftEye;
        static Q shiftTurn;
        const float ShiftTime=.3f;
        internal static bool ChangingWindow=>viewer!=null&&Time.unscaledTime<shiftUntil;

        static ViewStart CaptureView(Person p){
            var cam=FieldView.Lens;
            if(p==null||!FieldView.Active||!cam)return default;
            var t=cam.transform;
            return new ViewStart{id=p.id,until=Time.unscaledTime+.65f,point=t.position.ToGlobalPosition(),
                turn=t.rotation,fov=cam.fieldOfView,night=FieldView.Night};
        }
        internal static void RememberView()=>incoming=CaptureView(FieldControl.local);

        // Keep the natural rise, crouch and lean of the moving torso. The eyes
        // are centred over the neck, independent of idle AI glances and sights.
        static V PassengerEye(Rider rider,Transform hip){
            var neck=rider.AirBone(2);
            if(neck.sqrMagnitude<.05f)neck=new V(0,.59f,.048f);
            return hip.TransformPoint(neck+new V(0,.123f,.123f));
        }
        static void ConcealPassenger(){
            for(int i=0;i<passengerBody.Length;i++){
                var r=passengerBody[i];
                if(r&&r.shadowCastingMode!=ShadowCastingMode.ShadowsOnly)
                    r.shadowCastingMode=ShadowCastingMode.ShadowsOnly;
            }
            checkBody=Time.unscaledTime+.3f;
        }
        internal static bool BeginView(Person p,Unit carrier){
            var prior=incoming;
            incoming=outgoing=default;
            if(viewer!=null||p==null||!p.rig.Exists||!carrier||!FieldView.Claim())return false;
            viewer=p;
            try{
                cabin=carrier.transform;
                var hip=p.rig.Root;
                var eye=PassengerEye(p.rig,hip);
                var facing=hip.rotation;
                viewFov=FieldView.fieldOfView.Value;
                if(prior.Near(p,eye)){
                    eye=prior.point.ToLocalPosition();facing=prior.turn;viewFov=prior.fov;
                    if(NightVision.i&&FieldView.Night!=prior.night)NightVision.Toggle();
                }
                cabinEye=cabin.InverseTransformPoint(eye);
                cabinTurn=Q.Inverse(cabin.rotation)*facing;
                headYaw=headPitch=0;
                passengerBody=hip.GetComponentsInChildren<Renderer>(true);
                passengerShadows=new ShadowCastingMode[passengerBody.Length];
                for(int i=0;i<passengerBody.Length;i++)passengerShadows[i]=passengerBody[i].shadowCastingMode;
                ConcealPassenger();
                FieldView.Pose(eye,facing,viewFov);
                return true;
            }catch(Exception e){
                LittleOwl.Log.LogWarning("Passenger view unavailable: "+e.Message);
                EndView();outgoing=default;
                return false;
            }
        }
        internal static void ReadLook(float dt){
            if(viewer==null||atWindow||FieldView.Blocked)return;
            if(FieldKeys.Down(FieldKey.Night)&&NightVision.i&&!(GameManager.playerInput?.GetButtonDown("Night Vis")??false))
                NightVision.Toggle();
            float normal=FieldView.fieldOfView.Value;
            var look=FieldView.LookDelta(dt,Lerp(1,Min(60f,normal)/normal,aaBlend));
            headYaw=Clamp(headYaw+look.x,-109,109);
            headPitch=Clamp(headPitch+look.y,-65,78);
        }
        internal static void ShowView(float dt){
            if(viewer==null||atWindow||!FieldView.Active||!viewer.rig.Exists)return;
            if(Time.unscaledTime>=checkBody)ConcealPassenger();
            var hip=viewer.rig.Root;
            if(underChute||InJump(viewer)){
                ShowJump(hip,Clamp(Time.deltaTime,0,.1f));
                return;
            }
            if(!cabin)return;
            var target=cabin.InverseTransformPoint(PassengerEye(viewer.rig,hip));
            var turn=Q.Inverse(cabin.rotation)*hip.rotation;
            // Filter only movement within the carrier. Travel, roll, pitch and
            // the player's own look input apply in full on this render frame.
            dt=Clamp(dt,0,.1f);
            bool line=PassengerRope.OnLine(viewer);
            RopeMotion(line,target.y,dt);
            ropeLean=MoveTowards(ropeLean,line?1:0,dt*(line?2.7f:3.1f));
            if((target-cabinEye).sqrMagnitude>4f){
                cabinEye=target;cabinTurn=turn;
            }else{
                cabinEye=V.LerpUnclamped(cabinEye,target,1-Exp(-dt*(line?66:20)));
                float arc=Q.Angle(cabinTurn,turn);
                cabinTurn=Q.Slerp(cabinTurn,turn,Min(1-Exp(-dt*11),dt*315/Max(.001f,arc)));
            }
            viewFov=Lerp(viewFov,FieldView.fieldOfView.Value,1-Exp(-dt*15));
            // Lift the eyes with the step off the line, before control returns to walking.
            float down=SmoothStep(0,1,ropeLean)*(1-SmoothStep(0,1,InverseLerp(.086f,.465f,ropeFoot)));
            float take=Sin(PI*SmoothStep(0,1,Clamp01((ropeTime-.085f)/.397f)));
            float settle=Sin(PI*SmoothStep(0,1,Clamp01(ropeFoot/.422f)));
            float weight=take+.65f*settle;
            V head=cabinEye+cabinTurn*new V(-.009f*take,-.015f*weight,-.115f*down-.011f*ropeLoad);
            CabinPose(cabin.TransformPoint(head),cabin.rotation*cabinTurn*
                Q.Euler(Min(82,headPitch+20*down+1.7f*weight-.9f*ropeLoad),headYaw,-1.1f*take+.56f*settle),
                Lerp(viewFov,Min(60f,viewFov),aaBlend));
            UpdateLamp(dt);
            if(line||ropeLean>0)PresentRope(line);
            else PresentAA(dt);
        }
        // The passenger lends the window the same camera state. No native
        // map, FOV or night-vision reset between two points in this cabin.
        static void WindowShift(){
            var t=FieldView.Lens.transform;
            shiftEye=cabin.InverseTransformPoint(t.position);
            shiftTurn=Q.Inverse(cabin.rotation)*t.rotation;
            shiftFov=FieldView.Lens.fieldOfView;
            shiftUntil=Time.unscaledTime+ShiftTime;
        }
        internal static bool HideViewForGun(){
            if(atWindow||viewer==null||viewer!=Local||!Active||!cabin||!FieldView.Active||!FieldView.Lens)return false;
            DropLamp();WindowShift();atWindow=true;
            return true;
        }
        internal static void ReturnFromGun(){
            if(!atWindow)return;
            atWindow=false;
            if(viewer==null||viewer!=Local||!Active||!cabin||!FieldView.Active||!FieldView.Lens){EndView();return;}
            WindowShift();
        }
        internal static void CabinPose(V eye,Q turn,float fov){
            if(ChangingWindow&&cabin){
                float t=SmoothStep(0,1,1-(shiftUntil-Time.unscaledTime)/ShiftTime);
                eye=V.Lerp(cabin.TransformPoint(shiftEye),eye,t)-cabin.up*(.068f*Sin(t*PI));
                turn=Q.Slerp(cabin.rotation*shiftTurn,turn,t);
                fov=Lerp(shiftFov,fov,t);
            }
            FieldView.Pose(eye,turn,fov);
        }
        // The ride has ended. Keep only the view through the short gap
        // between a return and the ordinary field control grant.
        static float landingUntil;
        static bool WaitAtLanding(Person p){
            if(!underChute||chuteArms==null||p!=viewer||!FieldView.Active||atWindow)return false;
            landingUntil=Time.unscaledTime+.65f;
            return true;
        }
        static void AwaitFootView(){
            if(viewer==null||!viewer.rig.Exists||viewer.state==State.Gone||!FieldView.Active||
                Time.unscaledTime>=landingUntil||restore!=viewer&&!FieldControl.ClaimingFoot(viewer)){
                EndView();return;
            }
            ShowView(Time.unscaledDeltaTime);
        }
        internal static bool TakeLandingView(Person p,out FieldArms arms){
            arms=null;
            if(landingUntil<=0)return false;
            if(viewer!=p||!FieldView.Active||Time.unscaledTime>=landingUntil){
                EndView();return false;
            }
            arms=chuteArms;chuteArms=null;
            CloseView(true);
            return true;
        }
        internal static void EndView()=>CloseView(false);
        static void CloseView(bool handover){
            landingUntil=0;
            var p=viewer;
            if(p==null)return;
            viewer=null;cabin=null;shiftUntil=0;
            try{
                DropLamp();StowAA();StowRope();StowChute();underChute=false;
                if(atWindow){atWindow=false;FieldGunner.LeavePassengerView();}
                outgoing=CaptureView(p);
                if(passengerShadows!=null)for(int i=0;i<passengerBody.Length;i++){
                    var r=passengerBody[i];
                    if(r&&r.shadowCastingMode==ShadowCastingMode.ShadowsOnly)r.shadowCastingMode=passengerShadows[i];
                }
            }finally{
                passengerBody=null;passengerShadows=null;
                if(!handover)FieldView.Release(p);
            }
        }
        internal static void ResumeView(Person p){
            var prior=outgoing;
            outgoing=default;
            if(!FieldView.Active||!prior.Near(p,p.boots.ToLocalPosition()+V.up*1.48f))return;
            if(NightVision.i&&FieldView.Night!=prior.night)NightVision.Toggle();
            FieldControl.ResumePassengerLook(prior.turn,prior.point.ToLocalPosition());
        }
    }
}
