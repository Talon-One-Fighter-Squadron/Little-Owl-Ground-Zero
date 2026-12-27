using System;
using System.Collections.Generic;
using HarmonyLib;
using NuclearOption.MissionEditorScripts;
using NuclearOption.MissionEditorScripts.MultiSelect;
using NuclearOption.SavedMission;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AH16N.Airborne {
    internal static partial class AirCargo {
        static void InstallRoster(Action<Type,string,string,bool> hook){
            hook(typeof(Spawner),"TrySpawnVehicle",nameof(EditorCar),true);
            hook(typeof(Spawner),"TrySpawnShip",nameof(EditorShip),true);
            hook(typeof(AIHeloTransportState),"ChooseMission",nameof(CabinMission),false);
            hook(typeof(AIHeloTransportState),"ChooseTransportMode",nameof(CabinArrival),false);
            hook(typeof(UnitPanel),"OnTargetsChanged",nameof(ShowRoster),true);
            hook(typeof(AircraftOptions),"WeaponSelected",nameof(ChangedLoadout),true);
            hook(typeof(AircraftOptions),"CargoChanged",nameof(ChangedLoadout),true);
            hook(typeof(InventoryInspector),"RefreshUI",nameof(ChangedInventory),true);
        }
        static void ShowRoster(UnitPanel __instance,MultiSelect<SavedUnit> ___targets,GameObject ___factionPanel,
            TMP_Dropdown ___factionDropdown,UnitPanelOptions ___options,Button ___inventoryButton){
            if(GameManager.gameState!=GameState.Editor||!__instance||!___factionPanel||!___factionDropdown)return;
            var panel=__instance.GetComponent<InfantryPanel>();
            if(!panel)panel=__instance.gameObject.AddComponent<InfantryPanel>();
            panel.Bind(__instance,___targets,___factionPanel,___inventoryButton,___options as AircraftOptions);
        }
        static void ChangedLoadout(AircraftOptions __instance)=>__instance.GetComponentInParent<InfantryPanel>()?.Sync();
        static void ChangedInventory(InventoryInspector __instance)=>__instance.GetComponentInParent<InfantryPanel>()?.Sync();
    }

    // One clone per unit inspector. Reuse its native typeface, dropdown mask,
    // item highlight, scroll and tab navigation. No Update or scene scans.
    internal sealed class InfantryPanel:MonoBehaviour {
        UnitPanel owner;
        MultiSelect<SavedUnit> selection;
        AircraftOptions aircraft;
        GameObject row;
        internal TMP_Dropdown size,kind;
        readonly List<EditorLoad> plans=new List<EditorLoad>();
        readonly List<int> sizes=new List<int>(),kits=new List<int>();
        static readonly int[] counts={2,4,8,12,16,20,24,28,32,36,40,44,48,64};
        bool writing;
        TMP_Text conflict;
        GameObject buttons;
        int pending;
        void ConfirmUI(Button prototype){
            conflict=Instantiate(row.transform.GetChild(0).GetComponent<TMP_Text>(),row.transform,false);
            conflict.name="Conflicting Equipment";conflict.fontSize=15;
            conflict.textWrappingMode=TextWrappingModes.Normal;
            conflict.overflowMode=TextOverflowModes.Overflow;
            buttons=new GameObject("Infantry confirmation",typeof(RectTransform),typeof(HorizontalLayoutGroup),typeof(LayoutElement));
            buttons.layer=row.layer;buttons.transform.SetParent(row.transform,false);
            buttons.GetComponent<LayoutElement>().preferredHeight=32;
            var group=buttons.GetComponent<HorizontalLayoutGroup>();
            group.spacing=8;group.childControlWidth=true;group.childForceExpandWidth=true;group.childControlHeight=true;
            void Key(string title,UnityEngine.Events.UnityAction act){
                var b=Instantiate(prototype,buttons.transform,false);
                b.name=title;b.onClick=new Button.ButtonClickedEvent();
                b.GetComponentInChildren<TMP_Text>(true).text=title;b.onClick.AddListener(act);
                b.interactable=true;b.gameObject.SetActive(true);
            }
            Key("Cancel",Sync);Key("Replace",()=>{if(pending>0)Change(pending,-1,true);});
        }
        internal void Bind(UnitPanel panel,MultiSelect<SavedUnit> chosen,GameObject sample,Button source,AircraftOptions a){
            owner=panel;selection=chosen;aircraft=a;
            if(!row){
                row=Instantiate(sample,sample.transform.parent,false);
                row.name="InfantryPanel";
                row.transform.SetSiblingIndex(sample.transform.GetSiblingIndex()+1);
                size=row.GetComponentInChildren<TMP_Dropdown>(true);
                foreach(var t in row.GetComponentsInChildren<TMP_Text>(true))
                    if(!t.transform.IsChildOf(size.transform)){t.text="Infantry";break;}
                size.name="Infantry Count";
                size.onValueChanged=new TMP_Dropdown.DropdownEvent();
                size.ClearOptions();
                kind=Instantiate(size,size.transform.parent,false);
                kind.name="Infantry Equipment";
                kind.onValueChanged=new TMP_Dropdown.DropdownEvent();
                size.onValueChanged.AddListener(i=>{if(i>=0&&i<sizes.Count)Change(sizes[i],-1);});
                kind.onValueChanged.AddListener(i=>{if(i>=0&&i<kits.Count)Change(-1,kits[i]);});
                ConfirmUI(source);
            }
            Sync();
        }
        static void Fill(TMP_Dropdown field,List<string> labels,int pick){
            field.Hide();
            field.ClearOptions();
            field.AddOptions(labels);
            field.interactable=labels.Count>1;
            field.SetValueWithoutNotify(Math.Max(0,pick));
            field.RefreshShownValue();
            if(field.placeholder)field.placeholder.gameObject.SetActive(false);
        }
        void Layout(bool show){
            row.SetActive(show);
            FixLayout.RebuildRoot(owner.gameObject);
            FixLayout.RebuildRootEndOfFrame(owner.gameObject);
        }
        internal void Sync(){
            if(writing||!owner||!row||selection==null)return;
            pending=0;
            conflict.gameObject.SetActive(false);buttons.SetActive(false);
            plans.Clear();
            foreach(var target in selection.Targets){
                var item=EditorLoad.Read(target);
                if(item==null||plans.Count!=0&&
                   (plans[0].owl!=item.owl||plans[0].cabin!=item.cabin)){Layout(false);return;}
                plans.Add(item);
            }
            if(plans.Count==0){Layout(false);return;}
            var lead=plans[0];
            bool mixed=plans.Exists(p=>p.count!=lead.count);
            bool spread=plans.Exists(p=>p.kit!=lead.kit||p.custom);
            bool locked=plans.Exists(p=>p.blocked);
            sizes.Clear();kits.Clear();
            var options=new List<string>();
            if(mixed){sizes.Add(-1);options.Add("Different counts");}
            sizes.Add(0);options.Add(locked?"Loadout occupied":"None");
            foreach(int n in counts){
                if(!plans.TrueForAll(p=>p.Allows(n,p.kit)))continue;
                sizes.Add(n);options.Add(n+" troops");
            }
            if(!mixed&&lead.count>0&&!sizes.Contains(lead.count)){
                sizes.Add(lead.count);options.Add(lead.count+" troops");
            }
            if(!mixed&&lead.count==0&&!locked&&sizes.Count==1)options[0]="No room";
            Fill(size,options,mixed?0:sizes.IndexOf(lead.count));
            bool details=!mixed&&lead.count>0&&!lead.owl;
            kind.gameObject.SetActive(details);
            if(details){
                options.Clear();
                if(spread){kits.Add(-1);options.Add(lead.custom?"Custom inventory":"Different equipment");}
                for(int k=0;k<6;k++){
                    if(!plans.TrueForAll(p=>p.Allows(p.count,k)))continue;
                    kits.Add(k);options.Add(Manifest.NameOf((Detail)(k%3))+(k>=3?" + AT/AA":""));
                }
                if(options.Count>0)Fill(kind,options,spread?0:kits.IndexOf(lead.kit));
                else kind.gameObject.SetActive(false);
            }
            Layout(true);
        }
        void Change(int n,int kit,bool approved=false){
            if(writing||!row||!row.activeInHierarchy||n<0&&kit<0||plans.Count==0||selection.Targets.Count!=plans.Count)return;
            // Re-read cargo at click time. A native change or selection switch
            // while the list is open must never overwrite an unrelated load.
            for(int i=0;i<plans.Count;i++){
                var p=EditorLoad.Read(selection.Targets[i]);
                if(p==null||p.unit!=plans[i].unit||p.count!=plans[i].count||p.kit!=plans[i].kit||
                   !System.Linq.Enumerable.SequenceEqual(p.names,plans[i].names)||
                   !p.Allows(n<0?p.count:n,kit<0?p.kit:kit)){Sync();return;}
                plans[i]=p;
            }
            if(n>0&&!approved&&plans.Exists(p=>p.conflicts.Count!=0)){
                var items=new List<string>();
                foreach(var p in plans)foreach(var name in p.names)if(!items.Contains(name))items.Add(name);
                pending=n;
                conflict.text="Replace "+string.Join(", ",items)+"?";
                kind.gameObject.SetActive(false);
                conflict.gameObject.SetActive(true);buttons.SetActive(true);
                Layout(true);return;
            }
            writing=true;
            try{
                foreach(var p in plans){
                    if(n==0&&p.count==0)continue;
                    owner.CheckOverride(p.unit);
                    p.Set(n<0?p.count:n,kit<0?p.kit:kit);
                }
                if(aircraft)aircraft.OnTargetsChanged();
            }finally{writing=false;Sync();}
        }
    }
}
