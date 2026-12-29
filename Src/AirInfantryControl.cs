using System;
using System.Linq;
using HarmonyLib;
using Rewired;
using NuclearOption.UI;
using NuclearOption.MissionEditorScripts;

namespace AH16N {
    public sealed partial class LittleOwl {
        internal const string infantryButton="Ground Zero Infantry Menu";
        internal static int infantryAction=-1;
        // Assign the new ID after the existing helmet action. The native
        // controller mapper owns bindings, conflict handling, save and reset.
        static void InfantryControl(InputManager_Base manager){
            infantryAction=-1;
            try{
                var u=manager.userData;
                if(u==null)return;
                var old=u.GetAction(infantryButton);
                if(old!=null){infantryAction=old.id;return;}
                var map=u.GetAction("Map");
                if(map==null)return;
                var fields=new[]{"_name","_descriptiveName","_type","_behaviorId","_userAssignable","_categoryId"}
                    .Select(name=>AccessTools.Field(typeof(InputAction),name)).ToArray();
                if(fields.Any(f=>f==null))return;
                var ids=u.GetActionIds();
                u.AddAction(map.categoryId);
                var action=u.GetActionById(u.GetActionIds().Except(ids).Single());
                object[] values={infantryButton,"Toggle Infantry Menu",InputActionType.Button,map.behaviorId,true,map.categoryId};
                for(int n=0;n<fields.Length;n++)fields[n].SetValue(action,values[n]);
                infantryAction=action.id;
                Log.LogInfo("Registered Toggle Infantry Menu as map action "+action.id);
            }catch(Exception ex){Log.LogWarning("Infantry control unavailable: "+ex);}
        }
    }
}
namespace AH16N.Airborne {
    internal static partial class AirCargo {
        static void InfantryInput(Rewired.Player ___player){
            int action=LittleOwl.infantryAction;
            if(action<0||___player==null||!Ready||!___player.GetButtonDown(action)||!FieldKeys.AssignedFree(action))return;
            if(!GameManager.flightControlsEnabled||InputFieldChecker.InsideInputField||LeaderboardMenu.IsOpen()||
               !DynamicMap.i||!DynamicMap.AllowedToOpen)return;
            bool wasOpen=DynamicMap.mapMaximized;
            if(!wasOpen)DynamicMap.i.Maximize();
            if(!DynamicMap.mapMaximized)return;
            if(Flight.action)Flight.action.ToggleInfantry(!wasOpen);
            else if(!wasOpen)DynamicMap.i.Minimize();
        }
    }
    internal sealed partial class Flight {
        internal void ToggleInfantry(bool fromCockpit){
            if(page==null||!page.Valid){retryPage=0;PageTick();}
            if(page!=null&&page.Valid)page.Shortcut(fromCockpit);
            else if(fromCockpit&&DynamicMap.i)DynamicMap.i.Minimize();
        }
    }
    internal sealed partial class ConsolePage {
        bool closeWithMap;
        internal void Shortcut(bool fromCockpit){
            if(!key||!key.isActiveAndEnabled)return;
            bool wasActive=screen.isActive;
            bool minimize=wasActive&&closeWithMap;
            display.PressLeftButton(key);
            closeWithMap=!wasActive&&fromCockpit&&screen.isActive;
            if(minimize&&!screen.isActive)map.Minimize();
        }
    }
}
