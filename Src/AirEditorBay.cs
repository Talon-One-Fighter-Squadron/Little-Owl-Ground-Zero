using System.Collections.Generic;
using HarmonyLib;
using NuclearOption.MissionEditorScripts;
using NuclearOption.SavedMission;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AH16N.Airborne {
    // The native inventory inspector detaches from UnitPanel when it opens.
    internal sealed class BayInspectorLink:MonoBehaviour {
        internal InfantryPanel host;
    }

    internal sealed partial class InfantryPanel {
        static readonly AccessTools.FieldRef<AircraftOptions,List<WeaponSelector>> stations=
            AccessTools.FieldRefAccess<AircraftOptions,List<WeaponSelector>>("weaponSelectors");
        Button inventoryKey,manage;
        Button bayShortcut;
        static readonly AccessTools.FieldRef<WeaponSelector,Button> cargoKey=AccessTools.FieldRefAccess<WeaponSelector,Button>("cargoButton");
        static readonly AccessTools.FieldRef<WeaponSelector,TMP_Text> stationName=AccessTools.FieldRefAccess<WeaponSelector,TMP_Text>("hardpointName");
        TMP_Text heading,manageLabel,inventoryLabel;
        string inventoryTitle;
        bool expanded;

        void BindCargo(Button source,InventoryInspector inventory){
            expanded=false;
            if(bayShortcut)bayShortcut.gameObject.SetActive(false);
            if(inventoryKey!=source){
                inventoryKey=source;
                inventoryLabel=source.GetComponentInChildren<TMP_Text>(true);
                inventoryTitle=inventoryLabel.text;
            }
            inventoryLabel.text=inventoryTitle;
            if(inventory){
                if(!inventory.TryGetComponent<BayInspectorLink>(out var link))
                    link=inventory.gameObject.AddComponent<BayInspectorLink>();
                link.host=this;
            }
        }
        void BuildManage(Button source){
            manage=Instantiate(source,row.transform,false);
            manage.name="Manage Cargo";
            manage.interactable=true;
            manage.onClick=new Button.ButtonClickedEvent();
            manage.onClick.AddListener(()=>UseBay(false));
            manageLabel=manage.GetComponentInChildren<TMP_Text>(true);
            if(!manage.TryGetComponent<LayoutElement>(out var element))element=manage.gameObject.AddComponent<LayoutElement>();
            element.minHeight=34;
            manage.transform.SetSiblingIndex(size.transform.GetSiblingIndex());
        }
        internal void DetachRow(){
            if(row&&owner&&row.transform.parent!=owner.transform){
                row.SetActive(false);
                row.transform.SetParent(owner.transform,false);
            }
        }
        WeaponSelector Station(int slot){
            if(!aircraft||slot<0)return null;
            var list=stations(aircraft);
            return slot<list.Count?list[slot]:null;
        }
        void PlaceBay(EditorLoad load){
            var selector=Station(load.slot);
            var after=selector?selector.transform:load.bay?inventoryKey.transform.parent:null;
            var parent=after?after.parent:owner.transform;
            if(row.transform.parent!=parent)row.transform.SetParent(parent,false);
            if(!after){row.transform.SetAsLastSibling();return;}
            int i=after.GetSiblingIndex();
            if(row.transform.GetSiblingIndex()>i)i++;
            row.transform.SetSiblingIndex(i);
        }
        void OfferBay(EditorLoad first){
            var station=Station(first.slot);
            if(!station)return;
            var original=cargoKey(station);
            if(!bayShortcut||bayShortcut.transform.parent!=original.transform.parent){
                bayShortcut=Instantiate(original,original.transform.parent,false);
                bayShortcut.name="Manage Cargo";
                bayShortcut.onClick=new Button.ButtonClickedEvent();
                bayShortcut.onClick.AddListener(()=>UseBay(false));
            }
            stationName(station).text=first.owl?"Cabin":"Cargo Bay";
            bayShortcut.interactable=true;
            bayShortcut.GetComponentInChildren<TMP_Text>(true).text=first.owl?"Fit 8 INF · Ground Zero":"Manage Cargo";
            bayShortcut.gameObject.SetActive(true);
        }
        void ShowBay(EditorLoad first,bool mixed){
            if(bayShortcut)bayShortcut.gameObject.SetActive(false);
            if(first.bay)inventoryLabel.text="Manage Cargo";
            bool full=plans.TrueForAll(p=>p.count>0&&!p.blocked);
            bool conflictLoad=plans.Exists(p=>p.conflicts.Count!=0);
            bool blocked=plans.Exists(p=>p.blocked);
            bool usable=!first.bay&&!mixed&&!blocked&&first.count==0&&
                plans.TrueForAll(p=>((SavedAircraft)p.unit).savedLoadout.Selected[p.slot] is SavedEmptyMount);
            // On fitted bays the native selector and Manage Cargo button are
            // the only picker. The row below them is exclusively for orders.
            if(full){
                heading.text=mixed?"Troop Orders":first.count+" INF · Orders";
                ShowDelivery();ShowLandingOrder();Layout(true);return;
            }
            if(usable&&(!first.owl||conflictLoad)){
                OfferBay(first);
                Layout(false);return;
            }
            if(blocked&&!first.bay&&!first.owl){
                heading.text="Cargo Bay";
                conflict.text="Clear the split bays to use the full cargo bay.";
                conflict.gameObject.SetActive(true);Layout(true);return;
            }
            Layout(false);
        }
        internal void CargoEdited(){
            if(writing||selection==null||!owner||!row)return;
            for(int i=0;i<plans.Count&&i<selection.Targets.Count;i++){
                var p=plans[i];
                if(p.count<=0||p.layout!=null||selection.Targets[i]!=p.unit)continue;
                if(EditorLoad.Read(p.unit)?.count!=0)continue;
                MissionOrder.Set(p.unit,MissionOrder.Dismount,default);
                if(p.unit is SavedAircraft a)DropMark.Write(a,default);
            }
            Sync();
        }
        // Reveal an expanded group once on the user's click. Never poll the
        // scroll position or move the panel while the user is browsing.
        void RevealControls(){
            if(!row||!row.activeInHierarchy)return;
            var area=(RectTransform)row.transform;
            var scroll=area.GetComponentInParent<ScrollRect>();
            if(!scroll||!scroll.content||!scroll.vertical)return;
            var viewport=scroll.viewport?scroll.viewport:(RectTransform)scroll.transform;
            float travel=scroll.content.rect.height-viewport.rect.height;
            if(travel<1)return;
            float bottom=viewport.InverseTransformPoint(area.TransformPoint(new Vector3(0,area.rect.yMin))).y;
            float distance=viewport.rect.yMin+8-bottom;
            if(distance<=0)return;
            scroll.StopMovement();
            scroll.verticalNormalizedPosition=Mathf.Clamp01(scroll.verticalNormalizedPosition-distance/travel);
        }
        void UseBay(bool approved){
            if(writing||!row||!isActiveAndEnabled||selection==null||plans.Count==0||selection.Targets.Count!=plans.Count)return;
            var lead=plans[0];
            if(lead.layout!=null){expanded=!expanded;Sync();if(expanded)RevealControls();return;}
            if(!aircraft||lead.bay||approved&&pending==0)return;
            var names=new List<string>();
            for(int i=0;i<plans.Count;i++){
                var p=EditorLoad.Read(selection.Targets[i]);
                if(p==null||p.unit!=plans[i].unit||p.slot!=lead.slot||p.blocked||p.count!=0||
                   !System.Linq.Enumerable.SequenceEqual(p.names,plans[i].names)||
                   !System.Linq.Enumerable.SequenceEqual(p.conflicts,plans[i].conflicts)||
                   !(((SavedAircraft)p.unit).savedLoadout.Selected[p.slot] is SavedEmptyMount)){
                    Sync();return;
                }
                foreach(var name in p.names)if(!names.Contains(name))names.Add(name);
                plans[i]=p;
            }
            if(!approved&&names.Count!=0){
                pending=1;
                heading.text=lead.owl?"Troop Cabin":"Cargo Bay";
                conflict.text="Replace "+string.Join(", ",names)+"?";
                manage.gameObject.SetActive(false);
                conflict.gameObject.SetActive(true);buttons.SetActive(true);
                Layout(true);RevealControls();return;
            }
            writing=true;
            try{
                foreach(var p in plans){
                    owner.CheckOverride(p.unit);
                    var list=((SavedAircraft)p.unit).savedLoadout.Selected;
                    foreach(int j in p.conflicts)list[j]=SavedMount.Empty;
                    list[p.slot]=p.owl?(SavedMount)new SavedWeaponMount(Transport.Id):new SavedCargoMount();
                }
                aircraft.OnTargetsChanged();
            }finally{writing=false;Sync();}
            if(!lead.owl){
                var key=Station(lead.slot);
                if(key&&key.TryGetUnitCargo(out var bay)&&bay)key.ManageCargo();
            }
        }
    }
}

