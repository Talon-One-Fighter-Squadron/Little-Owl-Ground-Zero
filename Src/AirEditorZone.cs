using System;
using System.Collections.Generic;
using System.Globalization;
using NuclearOption.SavedMission;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using V=UnityEngine.Vector3;

namespace AH16N.Airborne {
    internal enum Sortie:byte { Automatic, Land, Jump, Rope }
    // Aircraft have no vehicle waypoint list. Use a versioned, inert mission
    // inventory entry and leave the actual weapons and freight list alone.
    internal readonly struct DropMark {
        const string tag="GZ_Zone1_";
        internal readonly Sortie mode;
        internal readonly GlobalPosition at;
        // The first point is the accepted position. The remaining records
        // are prevalidated alternatives, kept in nearest-first order.
        internal readonly GlobalPosition[] pads;
        internal readonly bool elevated;
        internal DropMark(Sortie mode,GlobalPosition at,GlobalPosition[] pads=null,bool elevated=false){
            this.mode=mode;this.at=at;this.pads=pads;this.elevated=elevated;
        }
        static bool Ours(UnitCount e)=>e?.UnitType?.StartsWith(tag,StringComparison.Ordinal)==true;
        internal static bool Supports(string type,Sortie mode){
            bool owl=type=="AH16N_LittleOwl";
            var c=Cabin.Find(type);
            return (owl||c!=null)&&(mode==Sortie.Land||mode==Sortie.Jump&&!owl||mode==Sortie.Rope&&c!=Cabin.Mercator);
        }
        static bool Number(string input,int max,out int n)=>int.TryParse(input,NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out n)&&n>=-max&&n<=max;
        internal static DropMark Read(SavedAircraft a){
            var values=a?.inventory?.StoredList;
            if(values!=null)foreach(var item in values){
                if(!Ours(item)||item.Count!=1||item.UnitType.Length>160)continue;
                var cols=item.UnitType.Substring(tag.Length).Split('_');
                bool approved=cols.Length>1&&cols[cols.Length-1]=="P";
                int end=cols.Length-(approved?1:0);
                bool elevated=end>1&&cols[end-1]=="R";
                if(elevated)end--;
                int n=(end-1)/3;
                if(n<1||n>4||end!=1+3*n||!approved&&n!=1||!Number(cols[0],3,out var m)||!Supports(a.type,(Sortie)m))continue;
                var points=new GlobalPosition[n];
                for(int i=0,j=1;i<n;i++,j+=3){
                    if(!Number(cols[j],5000000,out var x)||!Number(cols[j+1],100000,out var y)||!Number(cols[j+2],5000000,out var z))return default;
                    points[i]=new GlobalPosition(x*.1f,y*.1f,z*.1f);
                }
                return new DropMark((Sortie)m,points[0],approved?points:null,elevated);
            }
            return default;
        }
        internal static void Write(SavedAircraft a,DropMark mark){
            var values=a.inventory?.StoredList;
            int removed=values?.RemoveAll(Ours)??0;
            if(mark.mode==Sortie.Automatic){
                if(removed>0&&values.Count==0)a.inventory=null;
                return;
            }
            if(a.inventory==null)a.inventory=new SavedInventory();
            if(values==null)values=a.inventory.StoredList=new List<UnitCount>();
            string v=string.Format(CultureInfo.InvariantCulture,"{0}{1}_{2}_{3}_{4}",tag,(int)mark.mode,
                Mathf.RoundToInt(mark.at.x*10),Mathf.RoundToInt(mark.at.y*10),Mathf.RoundToInt(mark.at.z*10));
            if(mark.pads!=null){
                for(int i=1;i<mark.pads.Length;i++){
                    var p=mark.pads[i];
                    v+=string.Format(CultureInfo.InvariantCulture,"_{0}_{1}_{2}",Mathf.RoundToInt(p.x*10),Mathf.RoundToInt(p.y*10),Mathf.RoundToInt(p.z*10));
                }
            }
            if(mark.elevated)v+="_R";
            if(mark.pads!=null)v+="_P";
            values.Add(new UnitCount(v,1));
        }
        internal static bool Ground(V point,Sortie mode,out GlobalPosition location,out string message){
            message="Choose dry land";location=default;
            if(!PathfindingAgent.RaycastTerrain(point,out var hit))return false;
            // A landing marker describes the pilot's requested position.
            // A neighbouring clearing may be used if the centre is unsafe.
            if(mode==Sortie.Land||mode==Sortie.Rope){location=hit.point.ToGlobalPosition();message=null;return true;}
            if(hit.point.y<WaterManager.GetPositionOnWater(hit.point).y+.18f)return false;
            message="Choose level ground";
            if(hit.normal.y<(mode==Sortie.Land?.975f:.84f))return false;
            location=hit.point.ToGlobalPosition();message=null;
            return true;
        }
    }

    internal sealed partial class InfantryPanel {
        readonly List<Sortie> modes=new List<Sortie>(4);
        TMP_Dropdown delivery;
        Toggle rappel;
        Button setZone;
        TMP_Text zoneText;
        void DeliveryUI(Button sample){
            delivery=Instantiate(size,size.transform.parent,false);
            delivery.name="Infantry Deployment";
            delivery.onValueChanged=new TMP_Dropdown.DropdownEvent();
            delivery.onValueChanged.AddListener(i=>{
                if(i<0||i>=modes.Count||writing)return;
                ApplyZone(modes[i],false);
            });
            // Use the editor's own two-state checkbox. The dropdown
            // template only has an arrow for its selected state.
            var opts=HarmonyLib.AccessTools.Field(typeof(NuclearOption.MissionEditorScripts.UnitPanel),"aircraftOptions")?.GetValue(owner) as NuclearOption.MissionEditorScripts.AircraftOptions;
            var check=opts?HarmonyLib.AccessTools.Field(opts.GetType(),"playerControlledToggle")?.GetValue(opts) as Toggle:null;
            if(!check)check=size.itemText.GetComponentInParent<Toggle>(true);
            rappel=Instantiate(check,size.transform.parent,false);
            rappel.name="Rappel instead of landing";
            rappel.group=null;
            // Both the label and the checkbox are a single click target.
            // A toggle background alone only catches the small square.
            var hit=rappel.GetComponent<Graphic>();
            if(!hit){hit=rappel.gameObject.AddComponent<Image>();hit.color=Color.clear;}
            hit.raycastTarget=true;
            rappel.onValueChanged=new Toggle.ToggleEvent();
            // The native toggle's optional caption inherits the player-only
            // display condition. Give this row an independent editor label.
            foreach(var old in rappel.GetComponentsInChildren<TMP_Text>(true))
                if(old.transform!=rappel.transform)old.gameObject.SetActive(false);
            var caption=Instantiate(sample.GetComponentInChildren<TMP_Text>(true),rappel.transform,false);
            caption.gameObject.SetActive(true);caption.enabled=true;
            caption.alignment=TextAlignmentOptions.MidlineLeft;
            caption.raycastTarget=false;
            var row=caption.rectTransform;
            row.localScale=Vector3.one;
            row.anchorMin=Vector2.zero;row.anchorMax=Vector2.one;
            row.offsetMin=new Vector2(37,0);row.offsetMax=new Vector2(-4,0);
            var ignore=caption.GetComponent<LayoutElement>();
            if(!ignore)ignore=caption.gameObject.AddComponent<LayoutElement>();
            ignore.ignoreLayout=true;
            rappel.interactable=true;
            rappel.transform.localScale=Vector3.one;
            caption.text=rappel.name;
            caption.enableAutoSizing=true;caption.fontSizeMin=12;caption.fontSizeMax=17;
            var sizing=rappel.GetComponent<LayoutElement>();
            if(!sizing)sizing=rappel.gameObject.AddComponent<LayoutElement>();
            sizing.minHeight=30;
            rappel.onValueChanged.AddListener(on=>{
                if(!writing&&rappel.gameObject.activeInHierarchy)ApplyZone(on?Sortie.Rope:Sortie.Land,false);
            });
            setZone=Instantiate(sample,size.transform.parent,false);
            setZone.name="Set Deployment Position";
            setZone.interactable=true;
            zoneText=setZone.GetComponentInChildren<TMP_Text>(true);
            zoneText.enableAutoSizing=true;zoneText.fontSizeMax=17;zoneText.fontSizeMin=12;
            var height=setZone.GetComponent<LayoutElement>();
            if(!height)height=setZone.gameObject.AddComponent<LayoutElement>();
            height.minHeight=30;
            setZone.onClick=new Button.ButtonClickedEvent();
            setZone.onClick.AddListener(()=>StartPin(setZone));
            HideDelivery();
        }
        static InfantryPanel openZone;
        void OnDestroy(){StopPin();if(openZone==this)openZone=null;}
        internal static void SitesChanged(){
            if(openZone&&openZone.isActiveAndEnabled&&openZone.pending==0&&openZone.setZone&&openZone.setZone.gameObject.activeInHierarchy)
                openZone.Sync();
        }
        void HideDelivery(){
            if(openZone==this)openZone=null;
            if(delivery)delivery.gameObject.SetActive(false);
            if(rappel)rappel.gameObject.SetActive(false);
            if(setZone)setZone.gameObject.SetActive(false);
        }
        void ShowDelivery(){
            if(!aircraft||!delivery||plans.Count==0||!plans.TrueForAll(p=>p.count>0&&!p.blocked&&p.unit is SavedAircraft))return;
            var lead=plans[0];var mark=DropMark.Read((SavedAircraft)lead.unit);
            bool mixed=false,places=false;
            foreach(var p in plans){
                var here=DropMark.Read((SavedAircraft)p.unit);
                mixed|=here.mode!=mark.mode;places|=here.at!=mark.at;
            }
            var labels=new List<string>();modes.Clear();
            if(mixed){modes.Add((Sortie)255);labels.Add("Different orders");}
            modes.Add(Sortie.Automatic);labels.Add("AI · Automatic");
            void Add(Sortie mode,string label){
                if(!plans.TrueForAll(p=>DropMark.Supports(p.unit.type,mode)))return;
                modes.Add(mode);labels.Add(label);
            }
            Add(Sortie.Land,lead.cabin==Cabin.Mercator?"Land at airfield":"Land at zone");
            Add(Sortie.Jump,"Airdrop");
            delivery.gameObject.SetActive(true);
            var mode=mark.mode==Sortie.Rope?Sortie.Land:mark.mode;
            Fill(delivery,labels,mixed?0:modes.IndexOf(mode));
            if(mixed||mark.mode==Sortie.Automatic)return;
            if(mode==Sortie.Land&&plans.TrueForAll(p=>DropMark.Supports(p.unit.type,Sortie.Rope))){
                rappel.SetIsOnWithoutNotify(mark.mode==Sortie.Rope);
                rappel.gameObject.SetActive(true);
            }
            setZone.gameObject.SetActive(true);
            openZone=this;
            bool unsafeSite=mark.pads==null&&!(lead.cabin==Cabin.Mercator&&mark.mode==Sortie.Land);
            zoneText.text=unsafeSite?"Set Position [Check site]":places?"Set Position [Multiple]":mark.elevated?$"Roof [{mark.at.x:F0}, {mark.at.z:F0}] · {mark.at.y:F1} m":$"Set Position [{mark.at.x:F0}, {mark.at.z:F0}]";
        }
        void ApplyZone(Sortie mode,bool set,V clicked=default){
            if(!aircraft||writing||pending!=0||plans.Count==0||!row.activeInHierarchy||
                selection==null||plans.Count!=selection.Targets.Count||(int)mode>3)return;
            for(int i=0;i<plans.Count;i++){
                var item=EditorLoad.Read(selection.Targets[i]);
                if(item==null||item.unit!=plans[i].unit||item.blocked||item.count<=0||
                    !(item.unit is SavedAircraft)||mode!=Sortie.Automatic&&!DropMark.Supports(item.unit.type,mode)){Sync();return;}
            }
            // Changing the mode retains the pin. A new pin uses the editor cursor.
            var values=new DropMark[plans.Count];
            if(mode!=Sortie.Automatic){
                var cam=CameraStateManager.i;
                if(!cam)return;
                Physics.SyncTransforms();
                var busy=new List<ZoneSurvey>();
                for(int i=0;i<plans.Count;i++){
                    var old=DropMark.Read((SavedAircraft)plans[i].unit);
                    var target=set?clicked:old.mode==Sortie.Automatic?cam.transform.position:old.at.ToLocalPosition();
                    if(!DropMark.Ground(target,mode,out var point,out var reason)){
                        Sync();conflict.text=reason;conflict.gameObject.SetActive(true);Layout(true);return;
                    }
                    bool roof=mode!=Sortie.Jump&&plans[i].cabin!=Cabin.Mercator&&ZoneSurvey.RoofAt(point.ToLocalPosition(),out _);
                    var mark=new DropMark(mode,point,null,roof);
                    if(!ZoneSurvey.Plan((SavedAircraft)plans[i].unit,mark,busy,out values[i])){
                        if(!set&&old.mode==Sortie.Automatic){values[i]=mark;continue;}
                        Sync();conflict.text=roof?"Roof too small or obstructed. Choose a clear, flat roof.":"No clear site within 360 m. Choose another position.";
                        conflict.gameObject.SetActive(true);Layout(true);return;
                    }
                }
            }
            for(int i=0;i<plans.Count;i++){
                var a=(SavedAircraft)plans[i].unit;
                owner.CheckOverride(a);DropMark.Write(a,values[i]);
            }
            Sync();
        }
    }
}
