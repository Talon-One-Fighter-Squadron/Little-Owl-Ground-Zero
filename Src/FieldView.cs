using System;
using BepInEx.Configuration;
using HarmonyLib;
using NuclearOption.UI;
using NuclearOption.MissionEditorScripts;
using UnityEngine;
using UnityEngine.Rendering;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal static class FieldRuntime {
        internal static void Tick(Flight f){
            if(!AirNetwork.Playing)return;
            float now=Time.time,dt=Time.deltaTime;
            FieldGunner.Tick(f,Time.unscaledTime,Time.unscaledDeltaTime);
            FieldPassenger.Tick(now,dt);
            QuickWheel.Tick();
            FieldLaserPilot.Tick();
            if(FieldControl.NeedsTick)
                FieldControl.Tick(f,now,dt);
            FieldMedical.Tick(f,now,dt);
            FieldStand.Tick();
            FieldSignals.Tick(f,now,dt);
            if(dt>0&&FieldBarricade.Count!=0)FieldBarricade.Tick(now);
        }
        internal static void Late(){
            if(FieldControl.Falling)FieldControl.FallFrame();
            else if(FieldControl.Active)FieldControl.Late();
            FieldPassenger.Late();
            OwlSeat.Late();
            FieldGunner.Late();
            FieldSignals.ShowBeams();
            FieldView.CheckRelease();
            FieldNight.Update(FieldView.Goggles);
        }
        internal static void Reset(){
            FieldNight.Reset();
            QuickWheel.Reset();
            OwlSeat.Reset();
            FieldPassenger.Reset();
            FieldControl.Reset();
            FieldHUD.Release();FieldArms.Release();
            FieldGunner.Reset();
            FieldView.Release();
            FieldView.ClearLatch();
            FieldMedical.Reset();
            FieldBarricade.Reset();
            FieldControl.CancelStand();
            FieldStand.Reset();
            FieldSignals.Reset();
        }
    }
    // A temporary native camera state keeps the HDR, terrain, NVG, audio listener
    // and origin shift belonging to the existing view. The auxiliary rifle
    // optic only renders the angle covered by the pupil while sighted.
    internal static class FieldView {
        sealed class DismountState:CameraBaseState {
            public override void EnterState(CameraStateManager c){
                c.cameraPivot.SetParent(null);
                c.transform.SetParent(null,true);
                CameraStateManager.cameraMode=CameraMode.free;
                if(c.cockpitCamRender)c.cockpitCamRender.enabled=false;
                FlightHud.EnableCanvas(false);
            }
            public override void UpdateState(CameraStateManager c){
                if(c.windNoiseExternal)c.windNoiseExternal.volume=0;
            }
            public override void LeaveState(CameraStateManager c){}
            public override void FixedUpdateState(CameraStateManager c){}
            public override void ChangeState(CameraStateManager c){}
        }
        static readonly DismountState state=new DismountState();
        static CameraStateManager owner;
        internal static void WheelAxes(){
            pan=Rewired.ReInput.mapping.GetActionId("Pan View");
            tilt=Rewired.ReInput.mapping.GetActionId("Tilt View");
        }
        internal static Vector2 WheelInput(){
            var p=GameManager.playerInput;
            if(p==null)return default;
            float Axis(int id)=>id<0?0:p.GetAxis(id)*(p.GetAxisCoordinateMode(id)==Rewired.AxisCoordinateMode.Relative?1.6f:740*Time.unscaledDeltaTime);
            return new Vector2(Axis(pan),-Axis(tilt));
        }
        internal static Camera Lens=>owner?owner.mainCamera:null;
        static CameraBaseState previous;
        static Unit following;
        static bool returnMap,nvg,frozen;
        static float oldFov,clip;
        static GlobalPosition location;
        static Q orientation;
        static int swallowUntil,lookAt,pan,tilt;
        static ControlInputs parked;
        static Aircraft departingTarget;
        static float detailUntil;
        // Leaving a remote soldier can cross the game's 22 km LOD boundary
        // in a single frame. Avoid merging the AI target's parts during that
        // same impact. The game retries this optional downgrade on its next
        // update. Player craft, ownership changes and damage are untouched.
        static bool AllowDetailChange(Aircraft __instance,bool __0){
            if(!__0||!ReferenceEquals(__instance,departingTarget))return true;
            if(Time.time<detailUntil&&!__instance.playerRef.Valid())return false;
            departingTarget=null;return true;
        }
        static void GuardReturn(Person p){
            if(p==null||p.launcher!=TubeRole.Stinger||!p.tubeFlight||!p.tubeFlight.IsServer||
                !UnitRegistry.TryGetUnit<Aircraft>(p.tubeFlight.targetID,out var target)||
                !target||target.simplePhysics||target.playerRef.Valid()||
                (target.transform.position-p.tubeFlight.transform.position).sqrMagnitude>225*225)return;
            departingTarget=target;detailUntil=Time.time+.34f;
        }
        static bool cancelHeld,triggerHeld;
        static AccessTools.FieldRef<NightVision,Volume> nightVolume;
        internal static Volume Goggles=>NightVision.i&&nightVolume!=null?nightVolume(NightVision.i):null;
        internal static bool Night=>Goggles&&Goggles.enabled;
        internal static bool Active=>frozen&&owner&&owner.currentState==state;
        internal static bool Blocked=>!Active||!Application.isFocused||Time.timeScale<=0||
            InputFieldChecker.InsideInputField||GameplayUI.GameIsPaused||LeaderboardMenu.IsOpen()||
            (CursorManager.GetFlags()&(CursorFlags.Chat|CursorFlags.Loading|CursorFlags.GameMenu|CursorFlags.Dialogue|CursorFlags.SelectionMenu|CursorFlags.CameraControlUI))!=0||DynamicMap.mapMaximized;
        internal static ConfigEntry<float> fieldOfView,sensitivity;
        internal static void Install(Harmony h,ConfigFile config){
            fieldOfView=config.Bind("Infantry","VerticalFOV",72f,new ConfigDescription("First-person vertical FOV before aiming.",new AcceptableValueRange<float>(48,100)));
            sensitivity=config.Bind("Infantry","LookSensitivity",1f,new ConfigDescription("First-person view sensitivity multiplier.",new AcceptableValueRange<float>(.1f,4)));
            if(GameManager.IsHeadless)return;
            OwlInterlock.Install(h);
            h.Patch(AccessTools.DeclaredMethod(typeof(Aircraft),"SetPhysicsMode"),
                prefix:new HarmonyMethod(typeof(FieldView),nameof(AllowDetailChange)));
            nightVolume=AccessTools.FieldRefAccess<NightVision,Volume>("postProcessing");
            h.Patch(AccessTools.Method(typeof(RadialMenuMain),"IsInUse"),postfix:new HarmonyMethod(typeof(QuickWheel),nameof(QuickWheel.Radial)));
            var gate=new HarmonyMethod(typeof(FieldView),nameof(AllowPilot));
            foreach(string k in new[]{"PlayerAxisControls","PlayerControls"}){
                var m=AccessTools.Method(typeof(PilotPlayerState),k);
                if(m!=null)h.Patch(m,prefix:gate);
            }
            h.Patch(AccessTools.DeclaredMethod(typeof(ControlsMenu),"CloseControlsMenu"),
                postfix:new HarmonyMethod(typeof(FieldView),nameof(OnRebind)));
            h.Patch(AccessTools.DeclaredMethod(typeof(Pilot),"Fire"),
                prefix:new HarmonyMethod(typeof(FieldView),nameof(AllowAircraftFire)));
            h.Patch(AccessTools.DeclaredMethod(typeof(ExtraUiInput),"Update"),
                prefix:new HarmonyMethod(typeof(FieldView),nameof(AllowExtraUi)));
        }
        static void OnRebind(){
            FieldKeys.Refresh();
            if(!frozen)return;
            FieldControl.RefreshHints();
        }
        // Native Cancel and Leave Position both use Backspace by default.
        // Cancel fires on release, often after the previous camera has returned.
        static bool AllowExtraUi(){
            if(!frozen&&!cancelHeld)return true;
            var player=GameManager.playerInput;
            if(player==null){cancelHeld=false;return true;}
            if(!cancelHeld&&Blocked)return true;
            cancelHeld=player.GetButton("Cancel");
            if(!cancelHeld&&!player.GetButtonUp("Cancel"))return true;
            // Cancel shares Backspace with leaving the position. Only the
            // simultaneous shortcut needs forwarding while Cancel is consumed.
            var map=DynamicMap.i;
            if(map&&player.GetButtonDown("Map")&&!LeaderboardMenu.IsOpen()&&!InputFieldChecker.InsideInputField){
                if(DynamicMap.mapMaximized)map.Minimize();else map.Maximize();
            }
            if(map&&map.HQ&&GameManager.flightControlsEnabled&&!InputFieldChecker.InsideInputField&&player.GetButtonDown("ToggleHoldSelectedUnits"))
                map.ToggleHoldSelectedUnits();
            return false;
        }
        internal static void ClearLatch(){
            departingTarget=null;detailUntil=0;
            parked=null;triggerHeld=cancelHeld=false;swallowUntil=-1;
        }
        static bool AllowAircraftFire(Pilot __instance){
            return !triggerHeld||parked==null||!__instance.aircraft||__instance.aircraft.GetInputs()!=parked;
        }
        internal static void CheckRelease(){
            if(frozen||parked==null||Time.frameCount<=swallowUntil)return;
            if(triggerHeld&&(GameManager.playerInput?.GetButton("Fire")??false))return;
            triggerHeld=false;parked=null;
        }
        static void ParkInputs(ControlInputs input){
            input.pitch=input.roll=input.yaw=input.throttle=0;
            input.brake=1; // Same parked input as PilotParkedState.
        }
        static bool AllowPilot(PilotPlayerState __instance,ControlInputs ___controlInputs,
            bool ___collective,ref float ___simulatedThrottle){
            if(!frozen&&Time.frameCount>swallowUntil)return true;
            if(parked==null||___controlInputs!=parked)return true;
            if(!frozen)return false;
            if(!Active||!GameManager.GetLocalAircraft(out var plane)||!plane||!plane.LocalSim||
               plane.GetInputs()!=parked||!plane.IsLanded())return true;
            ParkInputs(parked);
            __instance.pitchInput=__instance.rollInput=__instance.yawInput=0;
            // A released keyboard throttle holds the last simulated value.
            // Match idle after the native collective and negative-range maps.
            ___simulatedThrottle=___collective&&PlayerSettings.invertCollective?1:
                PlayerSettings.throttleUseNegative?-1:0;
            return false;
        }
        internal static bool Claim(){
            var c=CameraStateManager.i;
            if(!c||!c.mainCamera||c.currentState==null||!AirNetwork.Playing||frozen)return false;
            previous=c.currentState;following=c.followingUnit;
            returnMap=DynamicMap.mapMaximized;
            oldFov=c.mainCamera.fieldOfView;clip=c.mainCamera.nearClipPlane;
            c.GetCameraPosition(out location,out orientation);nvg=Night;
            owner=c;frozen=true;
            try{
                if(returnMap&&DynamicMap.i)DynamicMap.i.Minimize();
                c.SwitchState(state);
                c.mainCamera.nearClipPlane=.025f;
                FieldKeys.Refresh();
                pan=Rewired.ReInput.mapping.GetActionId("Pan View");
                tilt=Rewired.ReInput.mapping.GetActionId("Tilt View");
                lookAt=Time.frameCount;
                parked=null;triggerHeld=false;
                if(GameManager.GetLocalAircraft(out var plane)&&plane&&plane.LocalSim&&plane.IsLanded()){
                    parked=plane.GetInputs();
                    if(parked!=null)ParkInputs(parked);
                    if(PlayerSettings.virtualJoystickEnabled&&FlightHud.i&&FlightHud.i.virtualJoystickPos)
                        FlightHud.i.virtualJoystickPos.transform.localPosition=V.zero;
                }
                CursorManager.Refresh();
                return true;
            }catch(Exception e){
                LittleOwl.Log.LogWarning("Field camera: "+e.Message);Release();return false;
            }
        }
        // Rewired resolves the active binding on each axis and applies the
        // user's maps. A mouse supplies displacement, a stick supplies a rate.
        // Read the action just once, including when both devices are present.
        internal static Vector2 LookDelta(float dt,float zoom){
            var player=GameManager.playerInput;
            int frame=Time.frameCount;
            if(player==null||frame==lookAt)return default;
            bool resumed=frame!=lookAt+1;
            lookAt=frame;
            if(resumed)return default; // Cursor re-centered on map, focus or chat return.
            float gain=Max(.05f,PlayerSettings.viewSensitivity)*sensitivity.Value*zoom;
            float rate=120f*Clamp(dt,0,.1f);
            float Axis(int action){
                if(action<0)return 0;
                float input=player.GetAxis(action);
                if(input==0||float.IsNaN(input)||float.IsInfinity(input))return 0;
                bool relative=player.GetAxisCoordinateMode(action)==Rewired.AxisCoordinateMode.Relative;
                return input*gain*(relative?.30f:rate);
            }
            return new Vector2(Axis(pan),Axis(tilt)*(PlayerSettings.viewInvertPitch?-1:1));
        }
        internal static void Pose(V world,Q turn,float verticalFov){
            if(!Active||!owner.mainCamera)return;
            var c=owner;
            c.transform.SetPositionAndRotation(world,turn);
            var cam=c.mainCamera;
            if(cam.transform!=c.transform)cam.transform.SetPositionAndRotation(world,turn);
            c.SetDesiredFoV(Clamp(verticalFov,6,115),Clamp(verticalFov,6,115));
        }
        internal static void IntoAircraft(){
            // Native SetupLocalPlayerAndUI selects the cockpit. Never restore the
            // pre-seat map transform, its clip plane or its FOV during that switch.
            if(!frozen)return;
            owner=null;frozen=returnMap=false;following=null;previous=null;
            parked=null;triggerHeld=false;
            CursorManager.Refresh();
        }
        internal static void Release(Person returnTo=null){
            if(!frozen)return;
            var c=owner;owner=null;frozen=false;
            swallowUntil=Time.frameCount+2;
            triggerHeld=parked!=null&&(GameManager.playerInput?.GetButton("Fire")??false);
            try{
                if(!c||!c.mainCamera)return;
                c.mainCamera.nearClipPlane=clip;
                if(c.currentState!=state||!AirNetwork.Playing)return;
                if(c.followingUnit!=following&&following&&!following.disabled)c.SetFollowingUnit(following);
                GuardReturn(returnTo);
                c.transform.SetPositionAndRotation(location.ToLocalPosition(),orientation);
                c.SwitchState(previous!=null&&(!ReferenceEquals(following,null)?following&&!following.disabled:true)?previous:c.freeState);
                c.SetDesiredFoV(oldFov,oldFov);
                if(NightVision.i&&Night!=nvg)NightVision.Toggle();
                if(returnMap&&DynamicMap.i&&DynamicMap.AllowedToOpen){
                    DynamicMap.i.Maximize();
                    if(Flight.action){
                        var home=Flight.action;
                        if(home.page==null||!home.page.Visible)home.ToggleInfantry(false);
                        if(returnTo!=null)home.page?.ResumeAfterView(returnTo);
                    }
                }
                CursorManager.Refresh();
            }catch(Exception e){LittleOwl.Log.LogWarning("Field camera return: "+e.Message);}
            finally{following=null;previous=null;returnMap=false;}
        }
    }
}
