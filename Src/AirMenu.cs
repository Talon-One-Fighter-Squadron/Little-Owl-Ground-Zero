using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using HarmonyLib;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector2;

namespace AH16N.Airborne {
    // This card belongs to the stock cargo UI, so cancelling or switching
    // aircraft follows the existing lifecycle. It never captures flight input.
    internal sealed class ManifestView : MonoBehaviour {
        static readonly AccessTools.FieldRef<CargoManagerUI,TMP_Dropdown> selector=AccessTools.FieldRefAccess<CargoManagerUI,TMP_Dropdown>("unitSelector");
        static readonly AccessTools.FieldRef<CargoManagerUI,List<UnitDefinition>> choices=AccessTools.FieldRefAccess<CargoManagerUI,List<UnitDefinition>>("availableUnitList");
        static readonly AccessTools.FieldRef<CargoManagerUI,Button> add=AccessTools.FieldRefAccess<CargoManagerUI,Button>("addButton");
        static readonly AccessTools.FieldRef<CargoManagerUI,TMP_Text> addText=AccessTools.FieldRefAccess<CargoManagerUI,TMP_Text>("addText");
        static readonly Color ink=new Color(.86f,.94f,.88f),dim=new Color(.61f,.72f,.68f),warn=new Color(1,.75f,.47f);
        static readonly Color active=new Color(.213f,.425f,.241f),idle=new Color(.113f,.177f,.166f);
        CargoManagerUI manager;
        RectTransform frame;
        TMP_Text title,team,details,weight,cost,space,reason,action;
        readonly Button[] sizes=new Button[6],kinds=new Button[3];
        Button apply,remove;
        Cabin cabin;
        Detail selected;
        bool armed;
        Button basic,special;
        int count;
        bool bound,inside;
        Manifest loaded;
        TMP_FontAsset font;
        public void Bind(CargoManagerUI manager,Cabin c){
            if(GameManager.gameState==GameState.Editor){
                if(!TryGetComponent<EditorCargoDock>(out var dock))dock=gameObject.AddComponent<EditorCargoDock>();
                dock.Open();
            }
            if(this.manager!=manager||cabin!=c||!bound){
                this.manager=manager;cabin=c;
                font=selector(manager).captionText.font;
                if(!frame)Create();
                bound=true;loaded=null;armed=true;selected=Detail.Mixed;count=c==Cabin.Ibis?8:c.counts[0];
                selector(manager).onValueChanged.RemoveListener(Picked);
                selector(manager).onValueChanged.AddListener(Picked);
            }
            RefreshList();
        }
        public void Close(){
            bound=false;
            if(frame)frame.gameObject.SetActive(false);
            if(manager)selector(manager).onValueChanged.RemoveListener(Picked);
            manager=null;
        }
    internal void RefreshList(){LabelPicker();Refresh();}
    internal void LabelPicker(){
            if(!bound||!manager)return;
            var items=choices(manager);
            var dd=selector(manager);
            if(dd&&items.Count==dd.options.Count){
                for(int i=0;i<items.Count;i++){
                    var manifest=AirCargo.Get(items[i]);
                    if(manifest==null)continue;
                    var label=manifest.definition.IsAirdroppable?"^"+Manifest.Label:" "+Manifest.Label;
                    if(dd.options[i].text!=label){
                        dd.options[i].text=label;
                        if(dd.value==i)dd.RefreshShownValue();
                    }
                    break;
                }
            }
        }
        void Picked(int value)=>Refresh();
        void OnEnable(){if(bound)Refresh();}
        RectTransform Node(string label,Transform parent,float x,float y,float w,float h){
            var tr=(RectTransform)new GameObject(label,typeof(RectTransform)).transform;
            tr.SetParent(parent,false);tr.gameObject.layer=gameObject.layer;
            tr.anchorMin=tr.anchorMax=tr.pivot=new V(0,1);
            tr.sizeDelta=new V(w,h);tr.anchoredPosition=new V(x,-y);
            return tr;
        }
        TMP_Text Type(string name,Transform parent,float x,float y,float w,float h,string value,float size,Color color,TextAlignmentOptions align=TextAlignmentOptions.MidlineLeft){
            var tr=Node(name,parent,x,y,w,h);
            var text=tr.gameObject.AddComponent<TextMeshProUGUI>();
            text.font=font;text.text=value;text.fontSize=size;text.color=color;text.alignment=align;
            text.raycastTarget=false;text.richText=false;text.margin=Vector4.zero;
            text.textWrappingMode=TextWrappingModes.NoWrap;text.overflowMode=TextOverflowModes.Ellipsis;
            return text;
        }
        Button Option(string name,string label,float x,float y,float w,Action run){
            var tr=Node(name,frame,x,y,w,33);
            var image=tr.gameObject.AddComponent<Image>();image.color=idle;
            var button=tr.gameObject.AddComponent<Button>();button.targetGraphic=image;
            var cs=button.colors;cs.highlightedColor=new Color(1.18f,1.22f,1.18f);cs.pressedColor=new Color(.72f,.82f,.76f);
            cs.selectedColor=Color.white;cs.fadeDuration=.08f;button.colors=cs;
            Type("Text",tr,1,0,w-2,33,label,17.2f,ink,TextAlignmentOptions.Center);
            button.onClick.AddListener(()=>run());
            return button;
        }
        void Create(){
            frame=Node(Manifest.Label,transform,0,0,366,378);
            frame.gameObject.AddComponent<Image>().color=new Color(.039f,.061f,.065f,.974f);
            title=Type("Type",frame,14,8,336,25,Manifest.Label,19.4f,ink);
            team=Type("Seating",frame,14,34,336,24,"",16.2f,dim);
            for(int i=0;i<sizes.Length;i++){
                int number=i;
                sizes[i]=Option("Seats "+i,"",0,66,50,()=>{count=cabin.counts[number];Refresh();});
            }
            for(int i=0;i<3;i++){
                int k=i;
                string caption=i==0?"Mixed":i==1?"Ground":"Air cover";
                kinds[i]=Option(caption,caption,14+i*114,106,110,()=>{selected=(Detail)k;Refresh();});
            }
            details=Type("Roles",frame,14,146,338,48,"",16.4f,ink);
            details.textWrappingMode=TextWrappingModes.Normal;details.lineSpacing=0;
            basic=Option("Standard","Standard",14,199,104,()=>{armed=false;Refresh();});
            special=Option("Launchers","",122,199,230,()=>{armed=true;Refresh();});
            weight=Type("Payload",frame,14,239,210,23,"",16.5f,ink);
            cost=Type("Price",frame,213,239,139,23,"",16.5f,ink,TextAlignmentOptions.MidlineRight);
            space=Type("Capacity",frame,14,264,338,22,"",16,dim);
            reason=Type("Fit",frame,14,289,338,30,"",15.8f,dim);
            apply=Option("Confirm","Add",14,331,338,Confirm);
            action=apply.GetComponentInChildren<TMP_Text>();
            remove=Option("Remove troops","Remove",253,331,99,()=>{if(loaded!=null&&!inside)Commit(null);});
            remove.gameObject.SetActive(false);
        }
        internal Manifest Choice=>AirCargo.At(cabin,count,selected,armed);
        internal bool TryConfirm(){
            if(!bound||!manager)return false;
            int index=selector(manager).value;
            var entries=choices(manager);
            if(index<0||index>=entries.Count||AirCargo.Get(entries[index])==null)return false;
            Confirm();return true;
        }
        void Confirm(){
            if(!bound||!manager||!apply.interactable||Choice==null||inside)return;
            Commit(Choice);
        }
        void Commit(Manifest plan){
            inside=true;
            try{
                if(!AirCargo.Repack(manager,plan))LittleOwl.Log.LogWarning("Airborne load rejected by the cargo bay.");
                else loaded=plan;
            }finally{inside=false;}
            Refresh();
        }
        static void Style(Button b,bool on)=>b.targetGraphic.color=on?active:idle;
        public void Refresh(){
            if(!bound||!manager||inside||!frame)return;
            var bay=manager.GetUnitCargo();
            if(!bay||Cabin.Find(bay.CargoLimits)!=cabin){frame.gameObject.SetActive(false);return;}
            var select=selector(manager);int pick=select.value;
            var list=choices(manager);
            if(pick<0||pick>=list.Count){frame.gameObject.SetActive(false);return;}
            var native=add(manager);
            var current=AirCargo.Loaded(bay);
            bool requested=AirCargo.Get(list[pick])!=null;
            if(!requested&&current==null){
                if(loaded!=null||frame.gameObject.activeSelf)native.interactable=true;
                loaded=null;frame.gameObject.SetActive(false);
                return;
            }
            if(current!=null&&loaded!=current){count=current.count;selected=current.detail;armed=current.armed;}
            loaded=current;
            var p=Choice;
            if(p==null){frame.gameObject.SetActive(false);return;}
            if(requested)list[pick]=p.definition;
            bool blocked=!AirCargo.Room(bay,p,null,out float free,out string why);
            string itemWhy=null;
            if(requested){
                native.interactable=current!=p&&!blocked;
                addText(manager).text=blocked?"No room":current==p?"Loaded":current==null?"Add":"Change";
            }else{
                native.interactable=AirCargo.Room(bay,current,list[pick],out _,out itemWhy);
                if(!native.interactable)addText(manager).text="No room";
            }
            var parent=(RectTransform)transform;
            float fraction=parent.position.x/Max(1,Screen.width);
            bool right=fraction<.61f;
            frame.anchorMin=frame.anchorMax=new V(right?1:0,0);
            frame.pivot=new V(right?0:1,0);
            frame.anchoredPosition=new V(right?8:-8,0);
            frame.gameObject.SetActive(true);
            title.text=Manifest.Label+"   "+cabin.label;
            team.text=p.count+" aboard  /  "+p.count/4+(p.count==4?" team":" teams")+"  /  "+Manifest.NameOf(selected);
            float w=342f/cabin.counts.Length;
            for(int i=0;i<sizes.Length;i++){
                var btn=sizes[i];btn.gameObject.SetActive(i<cabin.counts.Length);
                if(i>=cabin.counts.Length)continue;
                var r=(RectTransform)btn.transform;
                r.anchoredPosition=new V(14+i*w,-66);r.sizeDelta=new V(w-4,33);
                var t=btn.GetComponentInChildren<TMP_Text>(true);t.text=cabin.counts[i].ToString();
                t.rectTransform.sizeDelta=new V(w-6,33);Style(btn,count==cabin.counts[i]);
            }
            for(int i=0;i<kinds.Length;i++)Style(kinds[i],i==(int)selected);
            details.text=p.description;
            Style(basic,!armed);Style(special,armed);
            special.GetComponentInChildren<TMP_Text>().text="+"+p.GroundLaunchers+" Javelin  /  "+p.Groups+" Stinger";
            weight.text="Load  "+UnitConverter.WeightReading(p.mass);
            cost.text=UnitConverter.ValueReading(p.price);
            bool mixed=bay.GetCargoDefinitions().Count>(current!=null?1:0);
            space.text="Seats "+p.definition.length.ToString("0.0")+" m   /   "+(blocked?"Bay "+cabin.size.z.ToString("0.0")+" m":Max(free,0).ToString("0.0")+" m clear");
            reason.text=blocked?why:itemWhy??(mixed?"Unload cargo before troops":current==p?"Secured  /  aisle clear":"Forward seats  /  rear exit");
            reason.color=blocked||itemWhy!=null?warn:dim;
            apply.interactable=!blocked&&current!=p;
            action.text=blocked?"Cargo conflict":current==p?"Loaded":current!=null?"Change manifest":"Add "+count+" troops";
            remove.gameObject.SetActive(current!=null);
            float width=current!=null?233:338;
            ((RectTransform)apply.transform).sizeDelta=new V(width,33);
            action.rectTransform.sizeDelta=new V(width-2,33);
            Style(apply,apply.interactable);
        }
    }
}
