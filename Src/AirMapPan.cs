using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using P=UnityEngine.Vector2;

namespace AH16N.Airborne {
    internal sealed partial class ConsolePage {
        internal MapInput gestures;
    }
    internal sealed partial class MapInput {
        static readonly AccessTools.FieldRef<DynamicMap,P> offset=AccessTools.FieldRefAccess<DynamicMap,P>("positionOffset");
        static readonly AccessTools.FieldRef<DynamicMap,bool> follow=AccessTools.FieldRefAccess<DynamicMap,bool>("followingCamera");
        static readonly AccessTools.FieldRef<DynamicMap,Action> changed=AccessTools.FieldRefAccess<DynamicMap,Action>("onMapChanged");
        bool rightHeld,panning;
        P rightAt;
        void BeginPan(P pos){
            rightHeld=true;panning=false;rightAt=pos;
        }
        void UpdatePan(P pos,bool up,bool pressed){
            if(!rightHeld)return;
            if(!pressed&&!up||!page.Visible){rightHeld=panning=false;return;}
            var d=pos-rightAt;
            if(!panning&&d.sqrMagnitude>=100f){
                panning=true;
                armed=dragged=false;
                page.HideBox();
            }
            if(panning&&d.sqrMagnitude>0){
                rightAt=pos;
                var map=page.map;
                float s=map.mapImage.transform.lossyScale.x;
                if(s>.001f){
                    offset(map)-=d/s;
                    follow(map)=false;
                    changed(map)?.Invoke();
                }
            }
            if(!up)return;
            bool cancel=!panning;
            rightHeld=panning=false;
            if(cancel){Stop();page.Cancel();}
        }
        // Filter only the two camera-axis reads in view states. No changes to flight controls,
        // cursor visibility, input bindings, or camera tracking when the panel is closed.
        static float MapLook(float original){
            if(!DynamicMap.mapMaximized||original==0||!Flight.action)return original;
            var ui=Flight.action.page;
            return ui!=null&&ui.Visible&&(ui.gestures.rightHeld||Input.GetMouseButton(1))?0:original;
        }
        internal static void BindLook(Harmony h){
            var patch=new HarmonyMethod(typeof(MapInput),nameof(LookAxes));
            void View(Type owner,string method){
                var call=AccessTools.DeclaredMethod(owner,method);
                if(call!=null)h.Patch(call,transpiler:patch);
            }
            View(typeof(CameraFreeState),"UpdateState");
            View(typeof(CameraOrbitState),"Inputs");
            View(typeof(CameraControlledState),"UpdateState");
            View(typeof(CameraSelectionState),"MoveCamera");
            View(typeof(CameraCockpitState),"UpdateState");
            View(typeof(CameraTVState),"UpdateState");
        }
        static IEnumerable<CodeInstruction> LookAxes(IEnumerable<CodeInstruction> instructions){
            var filter=AccessTools.DeclaredMethod(typeof(MapInput),nameof(MapLook));
            bool axis=false;
            foreach(var op in instructions){
                yield return op;
                if(axis&&(op.opcode==OpCodes.Callvirt||op.opcode==OpCodes.Call)&&
                    op.operand is MethodInfo m&&m.Name=="GetAxis"&&m.ReturnType==typeof(float))
                    yield return new CodeInstruction(OpCodes.Call,filter);
                axis=op.opcode==OpCodes.Ldstr&&(op.operand as string=="Pan View"||op.operand as string=="Tilt View");
            }
        }
    }
}
