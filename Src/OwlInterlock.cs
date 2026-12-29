using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using NuclearOption.Networking;

namespace AH16N.Airborne {
    // The packed pilot has no aircraft yet. Bind only on the first native
    // cockpit poll so a guest can receive the spawn and seat messages in
    // either order. No timer can safely release a physically held button.
    internal static class OwlInterlock {
        static Player owner;
        static Aircraft owl;
        static Pilot reading;
        static bool fire,counter;

        internal static void Install(Harmony h){
            if(GameManager.IsHeadless)return;
            HarmonyMethod Hook(string name)=>new HarmonyMethod(typeof(OwlInterlock),name);
            h.Patch(AccessTools.DeclaredMethod(typeof(Aircraft),"SetLocalSim"),prefix:Hook(nameof(PrepareFlight)));
            h.Patch(AccessTools.DeclaredMethod(typeof(CombatHUD),"SetAircraft",new[]{typeof(Aircraft)}),
                prefix:Hook(nameof(AllowHud)));
            h.Patch(AccessTools.DeclaredMethod(typeof(Aircraft),"SetupLocalPlayerAndUI"),
                prefix:Hook(nameof(CockpitEntry)),transpiler:Hook(nameof(StagePanels)),finalizer:Hook(nameof(CockpitReady)));
            h.Patch(AccessTools.DeclaredMethod(typeof(DynamicMap),"Maximize"),prefix:Hook(nameof(MapAllowed)));
            h.Patch(AccessTools.DeclaredMethod(typeof(NuclearOption.ReflectionProbeManager),"UpdateReflectionProbe"),
                prefix:Hook(nameof(ProbeAllowed)));
            h.Patch(AccessTools.DeclaredMethod(typeof(CameraStateManager),"SwitchState"),prefix:Hook(nameof(ViewAllowed)));
            h.Patch(AccessTools.DeclaredMethod(typeof(PilotPlayerState),"PlayerControls"),
                prefix:Hook(nameof(BeginPoll)),postfix:Hook(nameof(EndPoll)));
            h.Patch(AccessTools.DeclaredMethod(typeof(Pilot),"Fire"),prefix:Hook(nameof(AllowFire)));
            h.Patch(AccessTools.DeclaredMethod(typeof(Aircraft),"Countermeasures"),prefix:Hook(nameof(AllowCounter)));
        }
        // Native spawn normally goes via an orbit camera, a new reflection
        // capture and the full respawn map before returning to the cockpit.
        // During a carried launch we are already at the pilot eye. Preserve
        // the existing minimap and the scene's regular probe refresh cadence.
        // A remote airframe never executes the owner's SpawnedInPosition.
        // The shaft reads radar altitude at InitializeUnit and otherwise
        // starts its full ground sequence in midair on every observer.
        static void PrepareFlight(Aircraft __instance,bool __0){
            var a=__instance;
            if(a.startingVelocity.sqrMagnitude<30*30||a.NetworkspawningHangar||
               !a.Player||!LittleOwl.IsBird(a))return;
            if(__0)OwlSeat.MatchExit(a);
            else if(!a.disabled&&a.playerRef.Valid()){
                a.CheckRadarAlt();
                if(a.radarAlt>15f)a.CheckSpawnedInPosition();
            }
        }
        static bool entering,finishing,canStage,panelsReady;
        static Aircraft mounting;
        static int first,commitFrame=-1;
        internal static bool BindingPanel=>Time.frameCount==commitFrame;
        static CombatHUD hud;
        static readonly System.Reflection.MethodInfo setup=AccessTools.DeclaredMethod(typeof(Aircraft),"SetupLocalPlayerAndUI");
        internal static bool Mounting=>mounting;
        internal static int Frame(Aircraft a)=>ReferenceEquals(mounting,a)?Time.frameCount-first:int.MaxValue;
        static bool Carried(Aircraft a)=>OwlSeat.Active&&FieldView.Active&&a&&a.Player==owner&&
            a.LocalSim&&LittleOwl.IsBird(a)&&!DynamicMap.mapMaximized&&a.cockpitViewPoint&&a.cockpit;
        static bool AllowHud(CombatHUD __instance,Aircraft __0){
            if(finishing||!Carried(__0))return true;
            hud=__instance;
            return false;
        }
        static bool CockpitEntry(Aircraft __instance){
            var a=__instance;
            if(finishing&&a==mounting){entering=true;return true;}
            if(!Carried(a))return true;
            // Bind controls now. SwitchState is idempotent for the same state.
            // The native HUD, markers and cockpit canvas then get separate
            // frames from the physics startup and from one another.
            a.Player.AttachToAircraft(a);
            a.pilots[0].SwitchState(a.pilots[0].playerState);
            foreach(var pilot in a.pilots)if(pilot)pilot.TogglePilotVisibility(false);
            a.SetCockpitRenderers(true);
            mounting=a;first=Time.frameCount;panelsReady=false;
            TrackEye(a);
            return false;
        }
        // The native setup creates and subscribes the aircraft instruments,
        // then switches the camera and activates the entire HUD canvas. Let
        // the carried pilot do the former one frame early under the parked
        // view. Resume at the original camera instructions, with no second
        // instrument creation, pilot attachment or event subscription.
        static IEnumerable<CodeInstruction> StagePanels(IEnumerable<CodeInstruction> body,ILGenerator generator){
            var code=new List<CodeInstruction>(body);
            canStage=false;
            var status=AccessTools.DeclaredMethod(typeof(StatusDisplay),"Initialize",new[]{typeof(Aircraft)});
            var follow=AccessTools.DeclaredMethod(typeof(CameraStateManager),"SetFollowingUnit",new[]{typeof(Unit)});
            if(status==null||follow==null||code.Exists(op=>op.blocks.Count!=0))return code;
            int end=code.FindIndex(op=>op.Calls(status));
            if(end<0||end+3>=code.Count||code.FindLastIndex(op=>op.Calls(status))!=end||
               code[end+1].opcode!=OpCodes.Ldsfld||code[code.Count-1].opcode!=OpCodes.Ret||
               code[end+2].opcode!=OpCodes.Ldarg_0||!code[end+3].Calls(follow))return code;
            // Both stages start with an empty evaluation stack. The tail
            // must not depend on any locals or branches from panel setup.
            for(int i=end+1;i<code.Count;i++){
                var op=code[i];
                if(op.labels.Count!=0||op.IsLdloc()||op.opcode==OpCodes.Ldloca||op.opcode==OpCodes.Ldloca_S||
                   op.opcode.FlowControl==FlowControl.Branch||op.opcode.FlowControl==FlowControl.Cond_Branch)return code;
            }
            var tail=generator.DefineLabel();
            var done=generator.DefineLabel();
            code[end+1].labels.Add(tail);
            code[code.Count-1].labels.Add(done);
            code.InsertRange(end+1,new[]{
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(OwlInterlock),nameof(PauseAfterPanels))),
                new CodeInstruction(OpCodes.Brtrue,done)
            });
            code.InsertRange(0,new[]{
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(OwlInterlock),nameof(ResumeCamera))),
                new CodeInstruction(OpCodes.Brtrue,tail)
            });
            canStage=true;
            return code;
        }
        static bool ResumeCamera(Aircraft a)=>panelsReady&&entering&&finishing&&ReferenceEquals(a,mounting);
        static bool PauseAfterPanels(Aircraft a){
            if(!entering||!finishing||!ReferenceEquals(a,mounting)||!FieldView.Active||Time.frameCount-first!=3)return false;
            panelsReady=true;
            return true;
        }
        static void TrackEye(Aircraft a){
            var eye=a.cockpitViewPoint;
            FieldView.Pose(eye.position,a.cockpit.transform.rotation,PlayerSettings.defaultFoV);
        }
        internal static void CancelMount(){
            mounting=null;hud=null;finishing=entering=panelsReady=false;
        }
        internal static void Advance(){
            if(ReferenceEquals(mounting,null))return;
            var a=mounting;
            if(!a||!a.Player||a.disabled||a.Player!=FieldControl.Local||a.Player.Aircraft!=a||a.HasEjected()){
                CancelMount();FieldView.Release();return;
            }
            if(FieldView.Active&&Time.frameCount-first<2){TrackEye(a);return;}
            finishing=true;
            try{
                if(hud){
                    var pending=hud;hud=null;
                    pending.SetAircraft(a);
                    // WeaponManager initialized while the canvas was parked.
                    // Replay its visual binding only. Never cycle the station.
                    if(a.weaponManager)pending.ShowWeaponStation(a.weaponManager.currentWeaponStation);
                }
                if(FieldView.Active&&Time.frameCount-first<(canStage&&!panelsReady?3:4)){TrackEye(a);return;}
                commitFrame=Time.frameCount;
                bool resume=panelsReady,waiting=false;
                try{
                    setup.Invoke(a,null);
                    if(!resume&&panelsReady){TrackEye(a);waiting=true;}
                }
                finally{
                    if(!waiting){
                        CancelMount();
                        if(FieldView.Active)FieldView.Release();else FieldView.IntoAircraft();
                    }
                }
            }finally{finishing=false;}
        }
        static void CockpitReady()=>entering=false;
        static bool MapAllowed()=>!entering;
        static bool ProbeAllowed()=>!entering;
        static bool ViewAllowed(CameraStateManager __instance,CameraBaseState __0)=>
            !entering||__0!=__instance.orbitState;
        internal static void Arm(){
            Reset();
            owner=FieldControl.Local;
            if(owner)fire=counter=true;
        }
        internal static void Reset(){
            reading=null;owl=null;owner=null;fire=counter=false;
        }

        static void BeginPoll(Pilot ___pilot,Rewired.Player ___player){
            if(!fire&&!counter)return;
            if(!owner||!GameManager.IsLocalPlayer(owner)){Reset();return;}
            if(!___pilot||!___pilot.aircraft||!___pilot.aircraft.LocalSim)return;
            var a=___pilot.aircraft;
            if(a.disabled||a.Player!=owner||owner.Aircraft!=a)return;
            if(ReferenceEquals(owl,null)){
                if(!LittleOwl.IsBird(a)){Reset();return;}
                owl=a;
            }else if(owl!=a){Reset();return;}
            reading=___pilot;
            // Rewired can report neutral during focus loss or a disabled
            // control map. Wait for a live cockpit sample for each action.
            if(___player==null||!UnityEngine.Application.isFocused||!GameManager.flightControlsEnabled)return;
            if(fire&&!___player.GetButton("Fire"))fire=false;
            if(counter&&!___player.GetButton("Countermeasures"))counter=false;
            if(!fire&&!counter)Reset();
        }
        static void EndPoll()=>reading=null;
        // Limit suppression to the native player poll. Other pilots, AI,
        // scripted launches and the countermeasure off signal always pass.
        static bool AllowFire(Pilot __instance)=>!fire||__instance!=reading;
        static bool AllowCounter(Aircraft __instance,bool __0){
            // On mission teardown the last pilot poll can outlive the local
            // transport. Do not send a countermeasure RPC to a closed client.
            if(!__instance.IsServer&&__instance.HasAuthority&&
               (__instance.Client==null||!__instance.Client.Active))return false;
            return !counter||!__0||!reading||__instance!=owl;
        }
    }
}
