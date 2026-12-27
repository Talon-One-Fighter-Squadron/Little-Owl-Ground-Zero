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
        static void InspectWaypoints(WaypointList __instance,MultiSelect<SavedUnit> ___targets,List<WaypointEntry> ___entries){
            if(GameManager.gameState!=GameState.Editor||___targets==null||___targets.Targets.Count==0)return;
            foreach(var item in ___targets.Targets)if(!(item is SavedVehicle))return;
            foreach(var entry in ___entries){
                var controls=entry.GetComponent<WaypointOrder>();
                if(!controls)controls=entry.gameObject.AddComponent<WaypointOrder>();
                controls.Bind(___targets,entry);
            }
            if(___entries.Count!=0)FixLayout.RebuildRootEndOfFrame(__instance.gameObject);
            __instance.GetComponentInParent<FootOrders>()?.RouteChanged(___targets);
        }
        static void RemoveWaypointOrder(WaypointEntry __0,MultiSelect<SavedUnit> ___targets){
            if(!__0||___targets==null||GameManager.gameState!=GameState.Editor)return;
            foreach(var item in ___targets.Targets)if(item is SavedVehicle row)MissionOrder.RemoveStep(row,__0.Index);
        }
        // The order travels with the save. Never offer the tag as physical
        // cargo or let it enter the ship's deploy/transfer/weight loop.
        static void FilterCommands(ref SavedInventory __0,bool __result){
            if(!__result||GameManager.gameState!=GameState.SinglePlayer||__0?.StoredList==null||
                !__0.StoredList.Exists(MissionOrder.Tagged))return;
            var copy=new SavedInventory();
            foreach(var c in __0.StoredList)if(!MissionOrder.Tagged(c))copy.StoredList.Add(new UnitCount(c.UnitType,c.Count));
            __0=copy;
        }
        static void FilterEditorCommands(ref List<UnitCount> __result){
            if(GameManager.gameState==GameState.Editor&&__result!=null&&__result.Exists(MissionOrder.Tagged))
                __result=__result.FindAll(c=>!MissionOrder.Tagged(c));
        }
    }
    internal static class OrderChoices {
        internal static readonly Directive[] actions={Directive.None,Directive.Move,Directive.Defend,Directive.Attack};
        internal static int Selected(MultiSelect<SavedUnit> group,int index,out string enemy,out bool mixedTarget){
            var first=MissionOrder.Read(group.Targets[0],index);
            enemy=first.enemy;mixedTarget=false;
            int current=first.action==Directive.Capture?actions.Length:Array.IndexOf(actions,first.action);
            foreach(var u in group.Targets){
                var record=MissionOrder.Read(u,index);
                if(record.action!=first.action)current=-1;
                if(record.enemy!=enemy)mixedTarget=true;
            }
            return current;
        }
        internal static List<string> Tasks(int current,bool drop,bool foot=false){
            var names=new List<string>{drop?"After landing · Auto":"Order · Default","Move","Defend","Attack"};
            if(foot)names.Add("Capture");
            if(current<0)names.Add("Different orders");
            return names;
        }
        internal static int Targets(SavedUnit row,string enemy,bool mixed,List<string> names,List<SavedUnit> units){
            names.Clear();units.Clear();
            names.Add("Attack area");units.Add(null);
            var all=new List<SavedUnit>();
            MissionManager.GetAllSavedUnitsNonAlloc(all,false);
            int current=0;
            foreach(var u in all){
                if(u==null||u==row||string.IsNullOrEmpty(u.UniqueName)||u.faction==row.faction||
                    FactionHelper.EmptyOrNoFactionOrNeutral(u.faction)||!(u is SavedVehicle||u is SavedBuilding||u is SavedAircraft||u is SavedShip))continue;
                if(u.UniqueName==enemy)current=names.Count;
                names.Add(u.UniqueName);units.Add(u);
            }
            if(mixed||current==0&&!string.IsNullOrEmpty(enemy)){
                current=names.Count;
                names.Add(mixed?"Different targets":"Missing · Attack area");
            }
            return current;
        }
        internal static bool SameSide(MultiSelect<SavedUnit> group){
            foreach(var t in group.Targets)if(t.faction!=group.Targets[0].faction)return false;
            return true;
        }
    }
    // Each native waypoint keeps its own position, activation dropdown and
    // deletion button. Rebinding after removal must not accumulate callbacks.
    internal sealed class WaypointOrder:MonoBehaviour {
        MultiSelect<SavedUnit> group;
        WaypointEntry entry;
        Dropdown task,target;
        GameObject commands;
        readonly List<SavedUnit> choices=new List<SavedUnit>();
        readonly List<string> labels=new List<string>();
        internal void Bind(MultiSelect<SavedUnit> selection,WaypointEntry owner){
            group=selection;entry=owner;
            if(!commands){
                var sample=AccessTools.Field(typeof(WaypointEntry),"objectiveSelect").GetValue(owner) as Dropdown;
                commands=new GameObject("Waypoint orders",typeof(RectTransform),typeof(VerticalLayoutGroup),typeof(LayoutElement));
                commands.layer=gameObject.layer;
                commands.transform.SetParent(transform.parent,false);
                var layout=commands.GetComponent<VerticalLayoutGroup>();
                layout.spacing=3;layout.padding=new RectOffset(0,0,0,5);
                layout.childControlHeight=layout.childControlWidth=layout.childForceExpandWidth=true;
                layout.childForceExpandHeight=false;
                Dropdown Copy(string name){
                    var d=Instantiate(sample,commands.transform,false);
                    d.name=name;d.onValueChanged=new Dropdown.DropdownEvent();d.interactable=true;
                    var size=d.GetComponent<LayoutElement>();
                    if(!size)size=d.gameObject.AddComponent<LayoutElement>();
                    size.minHeight=31;size.preferredHeight=31;size.ignoreLayout=false;
                    d.captionText.resizeTextForBestFit=true;d.captionText.resizeTextMinSize=12;
                    d.gameObject.SetActive(true);
                    return d;
                }
                task=Copy("Waypoint Order");target=Copy("Attack Target");
                task.onValueChanged.AddListener(i=>{
                    if(i==OrderChoices.actions.Length&&FootOrders.ForFoot(group)){
                        GetComponentInParent<FootOrders>()?.PickWaypoint(entry,Directive.Capture);return;
                    }
                    if(i<0||i>=OrderChoices.actions.Length)return;
                    Change(OrderChoices.actions[i],null);
                });
                target.onValueChanged.AddListener(i=>{
                    if(i>=0&&i<choices.Count)Change(Directive.Attack,choices[i]);
                });
            }
            commands.transform.SetSiblingIndex(transform.GetSiblingIndex()+1);
            Refresh();
        }
        void Refresh(){
            int pick=OrderChoices.Selected(group,entry.Index,out var enemy,out bool mixed);
            void Fill(Dropdown d,List<string> values,int value){
                d.ClearOptions();d.AddOptions(values);d.SetValueWithoutNotify(value<0?values.Count-1:value);d.RefreshShownValue();
            }
            Fill(task,OrderChoices.Tasks(pick,false,FootOrders.ForFoot(group)),pick);
            bool attack=pick>=0&&pick<OrderChoices.actions.Length&&OrderChoices.actions[pick]==Directive.Attack&&OrderChoices.SameSide(group);
            target.gameObject.SetActive(attack);
            if(attack){
                int t=OrderChoices.Targets(group.Targets[0],enemy,mixed,labels,choices);
                Fill(target,labels,t);
            }
            commands.GetComponent<LayoutElement>().preferredHeight=attack?70:36;
            FixLayout.RebuildRootEndOfFrame(gameObject);
        }
        void Change(Directive action,SavedUnit enemy){
            if(!entry||!entry.gameObject.activeInHierarchy||group==null)return;
            int i=entry.Index;
            foreach(var u in group.Targets)
                if(!(u is SavedVehicle row)||row.waypoints==null||i<0||i>=row.waypoints.Count||enemy!=null&&enemy.faction==u.faction)return;
            var panel=GetComponentInParent<UnitPanel>();
            foreach(SavedVehicle row in group.Targets){
                if(panel)panel.CheckOverride(row);
                if(enemy!=null)row.waypoints[i].position=enemy.globalPosition;
                MissionOrder.Set(row,i,new MissionOrder(action,default,enemy?.UniqueName));
            }
            if(enemy!=null&&AccessTools.Field(typeof(WaypointEntry),"positionLabel").GetValue(entry) is Text label)
                label.text="Set Position ["+enemy.globalPosition+"]";
            Refresh();
            panel?.GetComponent<FootOrders>()?.RouteChanged(group);
        }
        void OnDestroy(){if(commands)Destroy(commands);}
    }

    internal sealed partial class InfantryPanel {
        TMP_Dropdown groundOrder,groundTarget;
        Button groundPlace;
        readonly List<SavedUnit> groundChoices=new List<SavedUnit>();
        readonly List<string> groundNames=new List<string>();
        void LandingOrderUI(Button source){
            TMP_Dropdown Copy(string name){
                var d=Instantiate(size,size.transform.parent,false);
                d.name=name;d.onValueChanged=new TMP_Dropdown.DropdownEvent();return d;
            }
            groundOrder=Copy("After Landing");
            groundTarget=Copy("Landing Target");
            groundPlace=Instantiate(source,size.transform.parent,false);
            groundPlace.name="Set Troop Position";groundPlace.interactable=true;
            groundPlace.onClick=new Button.ButtonClickedEvent();
            var text=groundPlace.GetComponentInChildren<TMP_Text>(true);
            text.enableAutoSizing=true;text.fontSizeMin=12;text.fontSizeMax=17;
            var height=groundPlace.GetComponent<LayoutElement>();
            if(!height)height=groundPlace.gameObject.AddComponent<LayoutElement>();
            height.minHeight=30;
            groundOrder.onValueChanged.AddListener(i=>{
                if(i>=0&&i<OrderChoices.actions.Length)ApplyLanding(OrderChoices.actions[i],false,null);
            });
            groundTarget.onValueChanged.AddListener(i=>{
                if(i>=0&&i<groundChoices.Count)ApplyLanding(Directive.Attack,false,groundChoices[i]);
            });
            groundPlace.onClick.AddListener(()=>StartPin(groundPlace));
        }
        void HideLandingOrder(){
            if(!groundOrder)return;
            groundOrder.gameObject.SetActive(false);groundPlace.gameObject.SetActive(false);groundTarget.gameObject.SetActive(false);
        }
        void ShowLandingOrder(){
            if(!groundOrder||plans.Count==0||!plans.TrueForAll(p=>p.count>0&&!p.blocked&&(p.unit is SavedAircraft||p.unit is SavedShip)))return;
            int i=OrderChoices.Selected(selection,MissionOrder.Dismount,out string enemy,out bool mixed);
            var names=OrderChoices.Tasks(i,true);
            groundOrder.gameObject.SetActive(true);
            Fill(groundOrder,names,i<0?names.Count-1:i);
            if(i<=0||i>=OrderChoices.actions.Length)return;
            if(OrderChoices.actions[i]==Directive.Attack&&OrderChoices.SameSide(selection)){
                int t=OrderChoices.Targets(plans[0].unit,enemy,mixed,groundNames,groundChoices);
                groundTarget.gameObject.SetActive(true);
                Fill(groundTarget,groundNames,t);
            }
            var at=MissionOrder.Read(plans[0].unit,MissionOrder.Dismount).point;
            bool different=plans.Exists(p=>MissionOrder.Read(p.unit,MissionOrder.Dismount).point!=at);
            groundPlace.gameObject.SetActive(true);
            groundPlace.GetComponentInChildren<TMP_Text>(true).text=different?"Troops [Multiple]":$"Troops [{at.x:F0}, {at.z:F0}]";
        }
        void ApplyLanding(Directive action,bool pin,SavedUnit enemy,UnityEngine.Vector3 clicked=default){
            if(writing||pending!=0||!row.activeInHierarchy||selection==null||plans.Count==0||plans.Count!=selection.Targets.Count)return;
            var orders=new MissionOrder[plans.Count];
            for(int i=0;i<plans.Count;i++){
                var p=EditorLoad.Read(selection.Targets[i]);
                if(p==null||p.unit!=plans[i].unit||p.count<=0||p.blocked||enemy!=null&&enemy.faction==p.unit.faction){Sync();return;}
                if(action==Directive.None)continue;
                var old=MissionOrder.Read(p.unit,MissionOrder.Dismount);
                var where=old.point;
                if(enemy!=null)where=enemy.globalPosition;
                else if(pin||old.action==Directive.None){
                    if(!CameraStateManager.i||!DropMark.Ground(pin?clicked:CameraStateManager.i.transform.position,Sortie.Automatic,out where,out _)){
                        Sync();conflict.text="Choose dry land for troops";conflict.gameObject.SetActive(true);Layout(true);return;
                    }
                }
                orders[i]=new MissionOrder(action,where,enemy?.UniqueName);
            }
            for(int i=0;i<plans.Count;i++){
                var u=plans[i].unit;owner.CheckOverride(u);MissionOrder.Set(u,MissionOrder.Dismount,orders[i]);
            }
            Sync();
        }
    }
}
