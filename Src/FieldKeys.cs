using System;
using System.Linq;
using HarmonyLib;
using Rewired;
using UnityEngine;
namespace AH16N.Airborne {
    internal enum FieldKey { Forward,Back,Left,Right,Sprint,Crouch,Prone,LeanLeft,LeanRight,Fire,Aim,Reload,
        Rifle,Launcher,Laser,Optics,Smoke,Infrared,Light,Medical,Drag,Next,Exit,Colour,Deploy,Night,Walk,GunnerReload,Cover,LaserCode,Orders,Board,Gunner,
        PilotOrders,PilotLaserCode }
    // The default keys are scoped to a borrowed view. Registering unbound native actions
    // avoids overwriting aircraft maps. A player binding replaces the scoped fallback.
    internal static class FieldKeys {
        static readonly KeyCode[] defaults={KeyCode.W,KeyCode.S,KeyCode.A,KeyCode.D,KeyCode.LeftShift,KeyCode.C,KeyCode.Z,KeyCode.Q,KeyCode.E,
            KeyCode.Mouse0,KeyCode.Mouse1,KeyCode.R,KeyCode.Alpha1,KeyCode.Alpha2,KeyCode.Alpha3,KeyCode.None,KeyCode.Alpha5,KeyCode.Alpha6,
            KeyCode.Alpha7,KeyCode.Alpha8,KeyCode.G,KeyCode.Tab,KeyCode.Backspace,KeyCode.V,KeyCode.F,KeyCode.N,KeyCode.Space,KeyCode.R,KeyCode.Alpha9,KeyCode.Semicolon,KeyCode.BackQuote,KeyCode.B,KeyCode.J,
            KeyCode.None,KeyCode.None};
        static readonly string[] labels={"Forward","Back","Strafe left","Strafe right","Sprint","Crouch","Prone","Lean left","Lean right","Fire / use","Aim",
            "Reload","Primary","Launcher","Designator",null,"Smoke","IR strobe","Chem light","Medical kit","Drag casualty","Next soldier","Leave position","Smoke color / optic zoom","Set up crew weapon","Night vision","Slow walk","Gunner reload","Deployable cover","Laser code","Quick orders","Board / dismount","Door gun / passenger",
            "Quick orders","Laser code"};
        static readonly int[] actions=new int[defaults.Length];
        static readonly bool[] bound=new bool[defaults.Length];
        static Rewired.Player mapped;
        internal static void Register(InputManager_Base manager){
            try{
                var u=manager.userData;if(u==null)return;
                var map=u.GetAction("Map");if(map==null)return;
                var flight=u.GetAction("Night Vis")??map;
                mapped=null;
                var members=new[]{"_name","_descriptiveName","_type","_behaviorId","_userAssignable","_categoryId"}.Select(n=>AccessTools.Field(typeof(InputAction),n)).ToArray();
                if(members.Any(x=>x==null))return;
                for(int i=0;i<labels.Length;i++){
                    string name="Ground Zero "+(FieldKey)i;
                    var a=u.GetAction(name);
                    if(a==null){
                        bool pilot=i>=(int)FieldKey.PilotOrders;
                        var sample=pilot?flight:map;
                        var ids=u.GetActionIds();u.AddAction(sample.categoryId);
                        a=u.GetActionById(u.GetActionIds().Except(ids).Single());
                        // Keep the retired action ID so existing custom bindings do not shift.
                        object[] v={name,labels[i]==null?name:(pilot?"Flight · ":"INF · ")+labels[i],InputActionType.Button,sample.behaviorId,labels[i]!=null,sample.categoryId};
                        for(int j=0;j<members.Length;j++)members[j].SetValue(a,v[j]);
                    }
                    actions[i]=a.id;
                }
                LittleOwl.Log.LogInfo("Registered "+labels.Length+" infantry and pilot actions");
            }catch(Exception e){LittleOwl.Log.LogWarning("Infantry defaults active: "+e.Message);}
        }
        internal static void Refresh(){
            var p=mapped=GameManager.playerInput;
            for(int i=0;i<actions.Length;i++)
                bound[i]=p!=null&&actions[i]>0&&p.controllers.maps.GetFirstElementMapWithAction(actions[i],true)!=null;
        }
        // Keep old profiles working. A pilot override never changes the on-foot binding.
        internal static FieldKey FlightKey(FieldKey shared){
            if(mapped!=GameManager.playerInput)Refresh();
            var pilot=shared==FieldKey.Orders?FieldKey.PilotOrders:FieldKey.PilotLaserCode;
            return bound[(int)pilot]?pilot:shared;
        }
        static bool Competing(int id){
            int other=Array.IndexOf(actions,id);
            if(other<0)return true;
            if(DynamicMap.mapMaximized)return other==(int)FieldKey.Orders;
            return other==(int)FlightKey(FieldKey.Orders)||other==(int)FlightKey(FieldKey.LaserCode);
        }
        static bool ModifiersHeld(ModifierKeyFlags flags){
            if(flags==ModifierKeyFlags.None)return true;
            bool Match(ModifierKeyFlags pair,KeyCode left,KeyCode right)=>
                (flags&pair)==0||Input.GetKey(left)||Input.GetKey(right);
            return Match(ModifierKeyFlags.LeftShift|ModifierKeyFlags.RightShift,KeyCode.LeftShift,KeyCode.RightShift)&&
                Match(ModifierKeyFlags.LeftControl|ModifierKeyFlags.RightControl,KeyCode.LeftControl,KeyCode.RightControl)&&
                Match(ModifierKeyFlags.LeftAlt|ModifierKeyFlags.RightAlt,KeyCode.LeftAlt,KeyCode.RightAlt)&&
                Match(ModifierKeyFlags.LeftCommand|ModifierKeyFlags.RightCommand,KeyCode.LeftCommand,KeyCode.RightCommand);
        }
        // Only inspect mappings on a shortcut press, never on every held frame.
        // Prefer a live native assignment over a fallback not visible to Rewired.
        internal static bool FlightDefaultFree(FieldKey shared){
            var p=GameManager.playerInput;
            if(p==null)return false;
            var key=defaults[(int)shared];
            foreach(var map in p.controllers.maps.GetAllMaps(ControllerType.Keyboard)){
                if(!map.enabled)continue;
                foreach(var e in map.AllMaps)
                    if(e.enabled&&e.keyCode==key&&e.actionId!=actions[(int)shared]&&
                        Competing(e.actionId)&&ModifiersHeld(e.modifierKeyFlags))return false;
            }
            return true;
        }
        internal static bool ShortcutFree(FieldKey k){
            if(bound[(int)k])return AssignedFree(actions[(int)k]);
            return FlightDefaultFree(k);
        }
        internal static bool AssignedFree(int action){
            var player=GameManager.playerInput;
            if(player==null)return false;
            // Check the control that was pressed, not unrelated mappings on a HOTAS.
            foreach(var input in player.GetCurrentInputSources(action)){
                var source=input.actionElementMap;
                if(source==null)continue;
                foreach(var map in player.controllers.maps.GetAllMaps(input.controllerType)){
                    if(!map.enabled||map.controller!=input.controller)continue;
                    foreach(var e in map.AllMaps){
                        if(!e.enabled||e.actionId==action||e.elementIdentifierId!=source.elementIdentifierId||
                           e.elementType!=source.elementType||!Competing(e.actionId))continue;
                        if(e.axisRange!=source.axisRange&&e.axisRange!=AxisRange.Full&&source.axisRange!=AxisRange.Full)continue;
                        if(ModifiersHeld(e.modifierKeyFlags))return false;
                    }
                }
            }
            return true;
        }
        internal static string Label(FieldKey k){
            int i=(int)k;
            var map=actions[i]>0?GameManager.playerInput?.controllers.maps.GetFirstElementMapWithAction(actions[i],true):null;
            if(map!=null&&!string.IsNullOrEmpty(map.elementIdentifierName))return map.elementIdentifierName;
            var d=defaults[i];
            return d==KeyCode.BackQuote?"`":d==KeyCode.Semicolon?";":d>=KeyCode.Alpha1&&d<=KeyCode.Alpha9?((int)d-(int)KeyCode.Alpha0).ToString():
                d==KeyCode.Mouse0?"LMB":d==KeyCode.Mouse1?"RMB":d.ToString();
        }
        internal static bool Down(FieldKey k){
            if(mapped!=GameManager.playerInput)Refresh();
            return bound[(int)k]?mapped.GetButtonDown(actions[(int)k]):Input.GetKeyDown(defaults[(int)k]);
        }
        internal static bool Held(FieldKey k)=>bound[(int)k]?GameManager.playerInput.GetButton(actions[(int)k]):Input.GetKey(defaults[(int)k]);
    }
}
