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
        static bool PlaceFootWaypoint(WaypointEntry __instance){
            if(GameManager.gameState!=GameState.Editor)return true;
            var ui=__instance.GetComponentInParent<FootOrders>();
            return !ui||!ui.PickWaypoint(__instance,Directive.None);
        }
        static void ChangedFootTrigger(WaypointEntry __instance){
            if(GameManager.gameState==GameState.Editor)__instance.GetComponentInParent<FootOrders>()?.Sync();
        }
    }

    // One view of the first spawn waypoint. The native route remains the source of truth.
    internal sealed class FootOrders:MonoBehaviour,IPlacingMenu {
        static readonly AccessTools.FieldRef<UnitSelection,IPlacingMenu> placing=
            AccessTools.FieldRefAccess<UnitSelection,IPlacingMenu>("placingMenu");
        const int Hold=0,Move=1,Defend=2,Area=3,UnitTarget=4,Take=5;
        static readonly string[] labels={"Hold position","Move","Defend area","Attack point","Attack unit","Capture"};
        static readonly Directive[] tasks={Directive.Hold,Directive.Move,Directive.Defend,Directive.Attack,Directive.Attack,Directive.Capture};
        readonly List<SavedVehicle> bound=new List<SavedVehicle>();
        readonly List<SavedUnit> targets=new List<SavedUnit>();
        readonly List<string> names=new List<string>();
        UnitPanel owner;
        MultiSelect<SavedUnit> group;
        VehicleOptions options;
        Toggle hold;
        GameObject row;
        TMP_Dropdown order,target;
        Button pin;
        TMP_Text caption;
        UnitSelection cursor;
        SelectionDetails editing;
        WaypointEntry editingEntry;
        Text entryText;
        string original;
        int mode,index;
        bool writing,active;
        internal static bool ForFoot(MultiSelect<SavedUnit> selected){
            if(selected==null||selected.Targets.Count==0)return false;
            foreach(var t in selected.Targets)
                if(!(t is SavedVehicle)||FootRoster.Find(t.type)==null)return false;
            return true;
        }
        static int First(SavedVehicle u){
            if(u.waypoints!=null)for(int i=0;i<u.waypoints.Count;i++){
                var w=u.waypoints[i];
                if(w!=null&&(string.IsNullOrEmpty(w.objective)||w.objective=="Unit Spawn"))return i;
            }
            return -1;
        }
        static int Read(SavedVehicle u,out GlobalPosition at,out string name){
            int n=First(u);
            at=n<0?u.globalPosition:u.waypoints[n].position;
            name=null;
            if(n<0||u.holdPosition)return Hold;
            var plan=MissionOrder.Read(u,n);
            name=plan.enemy;
            switch(plan.action){
                case Directive.Attack:return string.IsNullOrEmpty(name)?Area:UnitTarget;
                case Directive.Defend:return Defend;
                case Directive.Capture:return Take;
                default:return Move;
            }
        }
        bool Valid(){
            if(!owner||!row||!row.activeInHierarchy||group==null||bound.Count==0||bound.Count!=group.Targets.Count)return false;
            for(int i=0;i<bound.Count;i++)if(group.Targets[i]!=bound[i])return false;
            return true;
        }
        void Build(GameObject source,Button template){
            row=Instantiate(source,source.transform.parent,false);
            row.name="Infantry Orders";
            row.transform.SetSiblingIndex(source.transform.GetSiblingIndex()+1);
            order=row.GetComponentInChildren<TMP_Dropdown>(true);
            foreach(var text in row.GetComponentsInChildren<TMP_Text>(true))
                if(!text.transform.IsChildOf(order.transform)){text.text="Orders";break;}
            order.name="Infantry Order";order.interactable=true;
            target=Instantiate(order,order.transform.parent,false);target.name="Infantry Target";
            order.onValueChanged=new TMP_Dropdown.DropdownEvent();
            target.onValueChanged=new TMP_Dropdown.DropdownEvent();
            order.onValueChanged.AddListener(Choose);
            target.onValueChanged.AddListener(ChooseUnit);
            pin=Instantiate(template,order.transform.parent,false);
            pin.name="Set Infantry Position";pin.interactable=true;
            pin.onClick=new Button.ButtonClickedEvent();
            pin.onClick.AddListener(()=>Begin(mode,null));
            caption=pin.GetComponentInChildren<TMP_Text>(true);
            caption.enableAutoSizing=true;caption.fontSizeMin=12;caption.fontSizeMax=17;
            var size=pin.GetComponent<LayoutElement>();
            if(!size)size=pin.gameObject.AddComponent<LayoutElement>();
            size.minHeight=32;size.preferredHeight=32;
        }
        internal void Bind(UnitPanel panel,MultiSelect<SavedUnit> selected,GameObject sample,Button template,VehicleOptions vehicle){
            if(writing)return;
            Stop();
            if(hold)hold.onValueChanged.RemoveListener(HoldChanged);
            owner=panel;group=selected;options=vehicle;hold=null;
            bound.Clear();
            if(!ForFoot(group)){
                if(row)row.SetActive(false);
                return;
            }
            foreach(SavedVehicle t in group.Targets)bound.Add(t);
            if(!row)Build(sample,template);
            if(options)hold=AccessTools.Field(typeof(VehicleOptions),"holdPosition").GetValue(options) as Toggle;
            if(hold)hold.onValueChanged.AddListener(HoldChanged);
            row.SetActive(true);Sync();
        }
        void HoldChanged(bool value){if(!writing)Sync();}
        internal void RouteChanged(MultiSelect<SavedUnit> selected){
            if(group==selected&&!writing)Sync();
        }
        void Layout(){
            FixLayout.RebuildRoot(owner.gameObject);
            FixLayout.RebuildRootEndOfFrame(owner.gameObject);
        }
        void Enemies(string name){
            int i=OrderChoices.Targets(bound[0],name,false,names,targets);
            names[0]="Choose enemy on map";
            InfantryPanel.Fill(target,names,i);
        }
        internal void Sync(){
            if(writing||!Valid())return;
            Stop();
            int n=Read(bound[0],out var at,out var key);
            bool different=false;
            for(int i=1;i<bound.Count;i++){
                int v=Read(bound[i],out var p,out string id);
                if(v!=n)n=-1;
                if(p!=at||key!=id)different=true;
            }
            mode=n;
            var list=new List<string>(labels);
            if(n<0)list.Add("Different orders");
            InfantryPanel.Fill(order,list,n<0?labels.Length:n);
            target.gameObject.SetActive(n==UnitTarget&&OrderChoices.SameSide(group));
            if(target.gameObject.activeSelf)Enemies(different?null:key);
            pin.gameObject.SetActive(n>0);
            if(n>0)caption.text=different?"Set Position  [Multiple]":
                n==Take?"Set Position  ·  "+(string.IsNullOrEmpty(key)?"Capture zone":key):
                n==UnitTarget?"Pick Target  ·  "+key:$"Set Position  [{at.x:F0}, {at.z:F0}]";
            Layout();
        }
        void Choose(int choice){
            if(writing||!Valid()||choice<0||choice>=labels.Length)return;
            Stop();
            mode=choice;
            if(mode==Hold){Commit(Hold,default,null,-1);return;}
            if(mode==UnitTarget&&!OrderChoices.SameSide(group)){Sync();return;}
            target.gameObject.SetActive(mode==UnitTarget);
            if(mode==UnitTarget)Enemies(null);
            pin.gameObject.SetActive(true);
            caption.text=mode==UnitTarget?"Pick Target":"Set Position";
            Layout();
            Begin(choice,null);
        }
        void ChooseUnit(int i){
            if(writing||!Valid()||mode!=UnitTarget||i<0||i>=targets.Count)return;
            if(i==0){Begin(UnitTarget,null);return;}
            var t=targets[i];
            if(t==null||t.faction==bound[0].faction){Sync();return;}
            Commit(UnitTarget,t.globalPosition,t.UniqueName,-1);
        }
        internal bool PickWaypoint(WaypointEntry entry,Directive next){
            if(!Valid()||!entry)return false;
            int n=entry.Index;
            foreach(var u in bound)if(n<0||u.waypoints==null||n>=u.waypoints.Count)return false;
            var plan=MissionOrder.Read(bound[0],n);
            var kind=next==Directive.None?plan.action:next;
            int requested=kind==Directive.Capture?Take:kind==Directive.Defend?Defend:
                kind==Directive.Attack?string.IsNullOrEmpty(plan.enemy)?Area:UnitTarget:Move;
            Begin(requested,entry);
            return true;
        }
        int requestedMode;
        void Begin(int choice,WaypointEntry entry){
            if(writing||!Valid()||choice<=0||choice>=labels.Length)return;
            Stop();
            var picker=UnitSelection.i;
            if(!picker||picker.SelectionDetails==null||placing(picker)!=null)return;
            cursor=picker;editing=picker.SelectionDetails;editingEntry=entry;
            requestedMode=choice;
            index=entry?entry.Index:-1;
            if(entry){
                entryText=AccessTools.Field(typeof(WaypointEntry),"positionLabel").GetValue(entry) as Text;
                original=entryText.text;
            }
            active=true;
            Prompt(choice==Take?"Click a capture zone":choice==UnitTarget?"Click an enemy":"Click to set position");
            placing(cursor)=this;
        }
        void Prompt(string text){
            text+="  ·  Esc cancels";
            if(entryText)entryText.text=text;
            else caption.text=text;
        }
        void Stop(){
            if(!active)return;
            active=false;
            if(cursor&&ReferenceEquals(placing(cursor),this))cursor.StopPlacingUnit(this);
            if(entryText)entryText.text=original;
            cursor=null;editing=null;editingEntry=null;entryText=null;original=null;
        }
        bool Current=>active&&Valid()&&cursor&&cursor.SelectionDetails==editing&&ReferenceEquals(placing(cursor),this)&&
            (index<0?pin&&pin.gameObject.activeInHierarchy:editingEntry&&editingEntry.gameObject.activeInHierarchy&&editingEntry.Index==index);
        void OnDisable()=>Stop();
        void IPlacingMenu.CancelPlace(){
            var e=editingEntry;
            Stop();Sync();
            if(e&&e.TryGetComponent<WaypointOrder>(out var r))r.Bind(group,e);
        }
        void IPlacingMenu.MoveCursor(Transform point){if(!Current)Stop();}
        (bool placeMore,IEditorSelectable placedObject) IPlacingMenu.Place(bool shift){
            if(!Current){Stop();return(false,null);}
            var spot=cursor.placementTransform.position;
            GlobalPosition at=spot.ToGlobalPosition();
            string name=null;
            if(requestedMode==Take){
                var site=MissionOrder.CaptureAt(at);
                if(!site){Prompt("Outside capture zone · Retry");return(true,null);}
                name=site.SavedAirbase.UniqueName;
                at=site.center.position.ToGlobalPosition();
            }else if(requestedMode==UnitTarget){
                if(!OrderChoices.SameSide(group)){Stop();Sync();return(false,null);}
                OrderChoices.Targets(bound[0],null,false,names,targets);
                float nearest=25*25;
                SavedUnit pick=null;
                foreach(var u in targets){
                    if(u==null)continue;
                    var d=u.globalPosition-at;d.y=0;
                    if(d.sqrMagnitude>=nearest)continue;
                    nearest=d.sqrMagnitude;pick=u;
                }
                if(pick==null){Prompt("Click nearer an enemy");return(true,null);}
                name=pick.UniqueName;at=pick.globalPosition;
            }else if(!DropMark.Ground(spot,Sortie.Automatic,out at,out var error)){
                Prompt(error);return(true,null);
            }
            Commit(requestedMode,at,name,index);
            return(false,null);
        }
        void Commit(int task,GlobalPosition point,string name,int slot){
            Stop();
            if(!Valid())return;
            if(slot>=0)foreach(var u in bound)if(u.waypoints==null||u.waypoints.Count<=slot){Sync();return;}
            writing=true;
            try{
                foreach(var u in bound){
                    owner.CheckOverride(u);
                    if(slot<0)u.holdPosition=task==Hold;
                    if(task==Hold)continue;
                    int n=slot<0?First(u):slot;
                    if(n<0){
                        if(u.waypoints==null)u.waypoints=new List<VehicleWaypoint>();
                        n=u.waypoints.Count;
                        u.waypoints.Add(new VehicleWaypoint{objective="Unit Spawn"});
                    }
                    u.waypoints[n].position=point;
                    MissionOrder.Set(u,n,new MissionOrder(tasks[task],default,name));
                }
                if(slot<0&&hold)hold.SetIsOnWithoutNotify(task==Hold);
                if(options)options.OnTargetsChanged();
            }finally{writing=false;}
            Sync();
        }
    }
}
