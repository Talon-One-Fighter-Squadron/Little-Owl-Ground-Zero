using System;
using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using V=UnityEngine.Vector3;
using P=UnityEngine.Vector2;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal sealed partial class Flight {
        internal ConsolePage page;
        float retryPage;
        internal void PageTick(){
            if(!DynamicMap.mapMaximized){
                if(page!=null&&page.open)page.Close();
                return;
            }
            if(page!=null&&!page.Valid){page.Remove();page=null;}
            if(page==null&&Time.unscaledTime>retryPage){
                retryPage=Time.unscaledTime+1;
                if(!GameManager.GetLocalHQ(out var side)||!side)return;
                for(int i=0;i<groups.Count;i++)if(groups[i].faction==side&&ConsolePage.Alive(groups[i])){
                    page=ConsolePage.Install(DynamicMap.i,side);break;
                }
            }
            page?.Tick();
        }
    }
    // An actual MFDScreen, placed only in a null slot with the native input
    // listener. It shares the same show, hide, exclusivity and zoom controls.
    internal sealed partial class ConsolePage {
        static readonly AccessTools.FieldRef<VirtualMFD,List<Button>> left=AccessTools.FieldRefAccess<VirtualMFD,List<Button>>("leftButtons");
        static readonly AccessTools.FieldRef<VirtualMFD,List<MFDScreen>> pages=AccessTools.FieldRefAccess<VirtualMFD,List<MFDScreen>>("leftScreens");
        static readonly AccessTools.FieldRef<VirtualMFD,MFDScreen> current=AccessTools.FieldRefAccess<VirtualMFD,MFDScreen>("activeLeft");
        internal DynamicMap map;
        internal VirtualMFD display;
        internal MFDScreen screen;
        internal Button key;
        internal int slot;
        internal FactionHQ side;
        internal bool open;
        string oldText;
        TMP_FontAsset font;
        Sprite outline;
        RectTransform root;
        internal bool Valid=>map&&map==DynamicMap.i&&display&&screen&&root&&surface&&key&&side&&map.HQ==side&&
            pages(display)!=null&&slot<pages(display).Count&&pages(display)[slot]==screen;
        internal bool Visible=>open&&Valid&&screen.isActive&&root.gameObject.activeInHierarchy&&DynamicMap.mapMaximized;
        internal static bool Alive(Team group){
            foreach(var s in group.members)if(s!=null&&s.state!=State.Gone&&s.rig.Exists)return true;
            return false;
        }
        internal static ConsolePage Install(DynamicMap map,FactionHQ faction){
            if(!map||!AirCargo.Ready||!map.maximizedMapCanvas||map.HQ!=faction)return null;
            var ui=UnityEngine.Object.FindFirstObjectByType<VirtualMFD>();
            if(!ui)return null;
            var keys=left(ui);var list=pages(ui);
            if(list==null||keys==null||list.Count<2||!list[1])return null;
            for(int j=0;j<Min(keys.Count,list.Count);j++){
                var button=keys[j];
                if(list[j]||!button||button.enabled||!button.gameObject.activeInHierarchy)continue;
                if(button.onClick.GetPersistentEventCount()!=1||
                    button.onClick.GetPersistentMethodName(0)!=nameof(VirtualMFD.PressLeftButton))continue;
                var legend=button.GetComponentInChildren<TextMeshProUGUI>(true);
                var frame=button.transform.Find("Highlight")?.GetComponent<Image>();
                if(!legend||!frame||legend.text!="-")continue;
                var page=new ConsolePage{map=map,display=ui,side=faction,key=button,slot=j,
                    oldText=legend.text,font=legend.font,outline=frame.sprite};
                var sibling=list[1];
                var anchor=Node("MFD_Infantry",sibling.transform.parent,450,650);
                anchor.localPosition=new V(-10000,0,0);
                var host=anchor.gameObject.AddComponent<MFDScreen>();
                host.label=legend;host.highlight=frame;
                var panel=Node("DisplayPanel",anchor,450,650);
                panel.pivot=new P(1,.5f);
                host.displayPanel=panel.gameObject;host.displayPanel.SetActive(false);
                var image=panel.gameObject.AddComponent<Image>();
                var sample=sibling.displayPanel.GetComponent<Image>();
                if(sample){image.sprite=sample.sprite;image.type=sample.type;image.color=sample.color;}
                else image.color=new Color(0,0,0,.83f);
                page.screen=host;page.root=panel;
                page.Draw();
                page.AddSurface();
                list[j]=host;host.Setup(ui,"INF");button.enabled=true;
                return page;
            }
            return null;
        }
        internal void Remove(){
            Close();
            if(display){
                var list=pages(display);
                if(list!=null&&list.Count>slot&&list[slot]==screen){
                    list[slot]=null;
                    if(current(display)==screen)current(display)=null;
                    if(screen&&screen.label)screen.label.text=oldText;
                    if(screen&&screen.highlight)screen.highlight.enabled=false;
                    if(key)key.enabled=false;
                }
            }
            if(screen)UnityEngine.Object.Destroy(screen.gameObject);
            if(surface)UnityEngine.Object.Destroy(surface.gameObject);
        }
        internal void Close(){
            if(surface)surface.gameObject.SetActive(false);
            if(display&&screen&&current(display)==screen){
                if(screen.displayPanel&&screen.highlight)screen.CloseScreen(new V(-10000,0,0));
                current(display)=null;
            }
            open=false;
            if(root&&approve)Cancel();
            else{matches.Clear();pending=Directive.None;}
            ClearSelection();visible.Clear();plots.Clear();
        }
        internal void Tick(){
            if(!screen.isActive||!root.gameObject.activeInHierarchy||!map||map.HQ!=side||!AirCargo.Ready){
                if(open)Close();
                return;
            }
            if(!open){
                open=true;refresh=0;noticeUntil=0;rowPage=0;
                surface.gameObject.SetActive(true);
            }
            // The native left screen stack is right-pivoted. Align with the
            // button strip after the game's own scale adaptation runs.
            var button=(RectTransform)key.transform;
            float right=button.position.x-.5f*button.rect.width*button.lossyScale.x;
            var align=new V(right,map.mapBackground.rectTransform.position.y,button.position.z);
            float room=Max(.1f,right-3)/screen.transform.lossyScale.x;
            if(compact!=(room<360))ResizeRoster(!compact);
            var scale=V.one*Min(1f,room/root.sizeDelta.x);
            if(root.localScale!=scale)root.localScale=scale;
            if(root.position!=align)root.position=align;
            if(Time.unscaledTime>=refresh||LostVehicle()){
                refresh=Time.unscaledTime+.19f;
                Refresh();
            }
            PlaceSymbols();
        }
    }
    internal sealed class MapInput:MonoBehaviour,IPointerDownHandler,IPointerClickHandler,IDragHandler,IEndDragHandler {
        internal ConsolePage page;
        bool armed,add,dragged;
        static bool PanKey=>Input.GetKey(KeyCode.LeftAlt)||Input.GetKey(KeyCode.RightAlt);
        public void OnPointerDown(PointerEventData e){
            if(e.button!=PointerEventData.InputButton.Left)return;
            armed=page!=null&&page.Visible&&!PanKey;
            add=Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift);
            dragged=false;
        }
        public void OnDrag(PointerEventData e){
            if(!armed||e.button!=PointerEventData.InputButton.Left||!page.Visible)return;
            if(!dragged&&(e.pressPosition-e.position).sqrMagnitude<100)return;
            dragged=true;e.eligibleForClick=false;
            page.BoxDrag(e.pressPosition,e.position);
        }
        public void OnEndDrag(PointerEventData e){
            if(e.button!=PointerEventData.InputButton.Left)return;
            if(armed&&dragged&&page.Visible)page.BoxFinish(e.pressPosition,e.position,add);
            Stop();
        }
        public void Stop(){armed=dragged=false;page?.HideBox();}
        void OnDisable()=>Stop();
        public void OnPointerClick(PointerEventData e){
            if(!armed||dragged||!page.Visible||e.button!=PointerEventData.InputButton.Left||
                (e.pressPosition-e.position).sqrMagnitude>=100)return;
            armed=false;
            page.Click(e.position,add);
        }
        internal static bool NativePick()=>!Flight.action||Flight.action.page==null||!Flight.action.page.Visible;
        internal static bool Controls(DynamicMap __instance,ref bool ___isPointerDown,ref bool ___isDragging){
            var page=Flight.action?Flight.action.page:null;
            if(page==null||page.map!=__instance||!page.Visible)return true;
            // MapControls also reads the pointer directly. Clear its pan latch
            // before it consumes the second frame of a selection gesture.
            if(!PanKey||page.DragActive){___isPointerDown=false;___isDragging=false;}
            if(!Input.GetMouseButtonDown(1))return true;
            page.surface.GetComponent<MapInput>().Stop();
            page.Cancel();
            return false;
        }
    }
}
