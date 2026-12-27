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
            hook(typeof(WaypointList),"SetupAllWithIndex",nameof(InspectWaypoints),true);
            hook(typeof(WaypointEntry),"PositionClicked",nameof(PlaceFootWaypoint),false);
            hook(typeof(WaypointEntry),"ObjectiveSelected",nameof(ChangedFootTrigger),true);
            hook(typeof(WaypointList),"RemoveWayPoint",nameof(RemoveWaypointOrder),false);
            hook(typeof(UnitStorage),"InventoryFoundInMission",nameof(FilterCommands),true);
            hook(typeof(UnitStorage),"GetStoredList",nameof(FilterEditorCommands),true);
            hook(typeof(GroundVehicle),"GetMissionWaypoints",nameof(SavedRoadOrders),false);
            hook(typeof(Spawner),"TrySpawnVehicle",nameof(EditorCar),true);
            hook(typeof(Spawner),"TrySpawnShip",nameof(EditorShip),true);
            hook(typeof(AIHeloTransportState),"ChooseMission",nameof(CabinMission),false);
            hook(typeof(AIHeloTransportState),"ChooseTransportMode",nameof(CabinArrival),false);
            hook(typeof(UnitPanel),"OnTargetsChanged",nameof(ShowRoster),true);
            hook(typeof(AircraftOptions),"SetupWeaponOptions",nameof(PrepareEditorBay),false);
            hook(typeof(AircraftOptions),"Cleanup",nameof(LeavingAircraft),false);
            hook(typeof(AircraftOptions),"WeaponSelected",nameof(ChangedLoadout),true);
            hook(typeof(AircraftOptions),"CargoChanged",nameof(ChangedLoadout),true);
            hook(typeof(InventoryInspector),"RefreshUI",nameof(ChangedInventory),true);
        }
        static void ShowRoster(UnitPanel __instance,MultiSelect<SavedUnit> ___targets,GameObject ___factionPanel,
            TMP_Dropdown ___factionDropdown,UnitPanelOptions ___options,Button ___inventoryButton,InventoryInspector ___inventoryPanel){
            if(GameManager.gameState!=GameState.Editor||!__instance||!___factionPanel||!___factionDropdown)return;
            var panel=__instance.GetComponent<InfantryPanel>();
            if(!panel)panel=__instance.gameObject.AddComponent<InfantryPanel>();
            panel.Bind(__instance,___targets,___factionPanel,___inventoryButton,___inventoryPanel,___options as AircraftOptions);
            var roles=__instance.GetComponent<FootPanel>();
            if(!roles&&___targets!=null&&___targets.Targets.Count!=0&&FootRoster.Find(___targets.Targets[0].type)!=null)
                roles=__instance.gameObject.AddComponent<FootPanel>();
            if(roles)roles.Bind(__instance,___targets,___factionPanel);
            var orders=__instance.GetComponent<FootOrders>();
            if(!orders&&roles)orders=__instance.gameObject.AddComponent<FootOrders>();
            if(orders)orders.Bind(__instance,___targets,___factionPanel,___inventoryButton,___options as VehicleOptions);
        }
        static void PrepareEditorBay(SavedAircraft __0){
            if(GameManager.gameState!=GameState.Editor||__0==null)return;
            var c=Cabin.Find(__0.type);
            if(c!=null)Register(c);
        }
        static void LeavingAircraft(AircraftOptions __instance)=>__instance.GetComponentInParent<InfantryPanel>()?.DetachRow();
        static void ChangedLoadout(AircraftOptions __instance){
            if(!changingRack)__instance.GetComponentInParent<InfantryPanel>()?.CargoEdited();
        }
        static void ChangedInventory(InventoryInspector __instance){
            if(__instance.TryGetComponent<BayInspectorLink>(out var view)&&view.host)view.host.CargoEdited();
        }
    }

    // One clone per unit inspector. Reuse its native typeface, dropdown mask,
    // item highlight, scroll and tab navigation. No Update or scene scans.
    internal sealed partial class InfantryPanel:MonoBehaviour {
        UnitPanel owner;
        MultiSelect<SavedUnit> selection;
        AircraftOptions aircraft;
        GameObject row;
        internal TMP_Dropdown size,kind;
        readonly List<EditorLoad> plans=new List<EditorLoad>();
        readonly List<int> sizes=new List<int>(),kits=new List<int>();
        static readonly int[] counts={2,4,8};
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
            Key("Cancel",Sync);Key("Replace",()=>{if(pending>0)UseBay(true);});
        }
        internal void Bind(UnitPanel panel,MultiSelect<SavedUnit> chosen,GameObject sample,Button source,InventoryInspector inventory,AircraftOptions a){
            owner=panel;selection=chosen;aircraft=a;
            BindCargo(source,inventory);
            if(!row){
                row=Instantiate(sample,sample.transform.parent,false);
                row.name="Cargo Orders";
                size=row.GetComponentInChildren<TMP_Dropdown>(true);
                foreach(var t in row.GetComponentsInChildren<TMP_Text>(true))
                    if(!t.transform.IsChildOf(size.transform)){heading=t;break;}
                BuildManage(source);
                size.name="Infantry Count";
                size.onValueChanged=new TMP_Dropdown.DropdownEvent();
                size.ClearOptions();
                kind=Instantiate(size,size.transform.parent,false);
                kind.name="Infantry Equipment";
                kind.onValueChanged=new TMP_Dropdown.DropdownEvent();
                size.onValueChanged.AddListener(i=>{if(i>=0&&i<sizes.Count)Change(sizes[i],-1);});
                kind.onValueChanged.AddListener(i=>{if(i>=0&&i<kits.Count)Change(-1,kits[i]);});
                ConfirmUI(source);
                DeliveryUI(source);
                LandingOrderUI(source);
            }
            Sync();
        }
        internal static void Fill(TMP_Dropdown field,List<string> labels,int pick){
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
            StopPin();
            manage.gameObject.SetActive(false);
            size.gameObject.SetActive(false);kind.gameObject.SetActive(false);
            pending=0;
            HideDelivery();
            HideLandingOrder();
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
            PlaceBay(lead);
            bool mixed=plans.Exists(p=>p.count!=lead.count);
            if(lead.layout==null){
                ShowBay(lead,mixed);
                return;
            }
            heading.text=mixed?"Cargo · Different loads":lead.count==0?"Cargo Bay":"Cargo · "+lead.count+" INF";
            manage.gameObject.SetActive(true);
            manageLabel.text=expanded?"Close Cargo":"Manage Cargo";
            size.gameObject.SetActive(expanded);
            if(!expanded){Layout(true);return;}
            bool spread=plans.Exists(p=>p.kit!=lead.kit);
            sizes.Clear();kits.Clear();
            var options=new List<string>();
            if(mixed){sizes.Add(-1);options.Add("Different counts");}
            sizes.Add(0);options.Add("None");
            foreach(int n in counts){
                if(!plans.TrueForAll(p=>p.AllowsRoad(n,p.kit)))continue;
                sizes.Add(n);options.Add(n+" troops");
            }
            if(!mixed&&lead.count>0&&!sizes.Contains(lead.count)){
                sizes.Add(lead.count);options.Add(lead.count+" troops");
            }
            if(!mixed&&lead.count==0&&sizes.Count==1)options[0]="No room";
            Fill(size,options,mixed?0:sizes.IndexOf(lead.count));
            bool details=!mixed&&lead.count>0;
            kind.gameObject.SetActive(details);
            if(details){
                options.Clear();
                if(spread){kits.Add(-1);options.Add("Different equipment");}
                for(int k=0;k<6;k++){
                    if(!plans.TrueForAll(p=>p.AllowsRoad(p.count,k)))continue;
                    kits.Add(k);options.Add(Manifest.NameOf((Detail)(k%3))+(k>=3?" + AT/AA":""));
                }
                if(options.Count>0)Fill(kind,options,spread?0:kits.IndexOf(lead.kit));
                else kind.gameObject.SetActive(false);
            }
            Layout(true);
        }
        void Change(int n,int kit){
            if(writing||!row||!row.activeInHierarchy||n<0&&kit<0||plans.Count==0||selection.Targets.Count!=plans.Count)return;
            // Re-read cargo at click time. A native change or selection switch
            // while the list is open must never overwrite an unrelated load.
            for(int i=0;i<plans.Count;i++){
                var p=EditorLoad.Read(selection.Targets[i]);
                if(p==null||p.unit!=plans[i].unit||p.count!=plans[i].count||p.kit!=plans[i].kit||
                   !p.AllowsRoad(n<0?p.count:n,kit<0?p.kit:kit)){Sync();return;}
                plans[i]=p;
            }
            writing=true;
            try{
                foreach(var p in plans){
                    if(n==0&&p.count==0)continue;
                    owner.CheckOverride(p.unit);
                    p.SetRoad(n<0?p.count:n,kit<0?p.kit:kit);
                }
            }finally{writing=false;Sync();}
            if(n>0)RevealControls();
        }
    }
}
