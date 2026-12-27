using HarmonyLib;
using NuclearOption.MissionEditorScripts;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AH16N.Airborne {
    internal sealed partial class InfantryPanel : IPlacingMenu {
        // Use the editor's own raycast, snap, world cursor, UI exclusion, click
        // and Escape handling. StartPlaceUnit clears the very selection we
        // need to edit, so acquire just its placement slot while pinning.
        static readonly AccessTools.FieldRef<UnitSelection,IPlacingMenu> placing =
            AccessTools.FieldRefAccess<UnitSelection,IPlacingMenu>("placingMenu");
        UnitSelection picker;
        SelectionDetails editing;
        Button picking;
        TMP_Text caption;
        string prior;
        bool activePin;
        bool CurrentPin => activePin && picker && ReferenceEquals(placing(picker),this) &&
            editing!=null && picker.SelectionDetails==editing && picking && picking.gameObject.activeInHierarchy &&
            selection!=null && selection.Targets.Count==plans.Count && plans.Count>0 && row && row.activeInHierarchy;
        void StartPin(Button button){
            if(writing||pending!=0||!button||!button.isActiveAndEnabled||GameManager.gameState!=GameState.Editor)return;
            bool cancel=activePin&&picking==button;
            StopPin();
            var cursor=UnitSelection.i;
            if(cancel||!cursor||cursor.SelectionDetails==null||placing(cursor)!=null)return;
            picker=cursor;editing=cursor.SelectionDetails;picking=button;
            caption=button.GetComponentInChildren<TMP_Text>(true);
            prior=caption.text;
            activePin=true;
            conflict.gameObject.SetActive(false);
            caption.text=(button==setZone?"Click deployment point":"Click troop destination")+"  ·  Esc cancels";
            placing(cursor)=this;
        }
        void StopPin(){
            if(!activePin)return;
            activePin=false;
            if(picker&&ReferenceEquals(placing(picker),this))picker.StopPlacingUnit(this);
            if(caption)caption.text=prior;
            caption=null;prior=null;picking=null;picker=null;editing=null;
        }
        void OnDisable()=>StopPin();
        void IPlacingMenu.CancelPlace()=>StopPin();
        void IPlacingMenu.MoveCursor(Transform cursor){
            if(!CurrentPin)StopPin();
        }
        (bool placeMore,IEditorSelectable placedObject) IPlacingMenu.Place(bool shift){
            if(!CurrentPin){StopPin();return(false,null);}
            var spot=picker.placementTransform.position;
            bool deployment=picking==setZone;
            StopPin();
            if(deployment){
                int i=delivery.value;
                if(i>=0&&i<modes.Count)ApplyZone(rappel.gameObject.activeSelf&&rappel.isOn?Sortie.Rope:modes[i],true,spot);
            }else if(groundOrder.value>0&&groundOrder.value<OrderChoices.actions.Length){
                ApplyLanding(OrderChoices.actions[groundOrder.value],true,null,spot);
            }
            return(false,null);
        }
    }
}
