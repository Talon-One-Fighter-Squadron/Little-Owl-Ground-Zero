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
    internal static partial class AirCargo {
        // Opening the map is the only time a flight with no infantry needs to
        // discover whether any friendly aircraft can cover ground vehicles.
        static void OnFlightMap(){
            if(!Ready||Flight.action||!DynamicMap.mapMaximized||!GameManager.GetLocalHQ(out var owner)||!owner)return;
            if(MyLift(owner)||Flight.AnyPilot(owner)||FieldGunner.Available(owner))Flight.NewMap();
        }
    }
    internal sealed partial class Flight {
        internal ConsolePage page;
        float retryPage;
        internal static bool AnyPilot(FactionHQ owner){
            foreach(var a in UnitRegistry.allAircraft)if(AirCargo.FriendlyPilot(a,owner))return true;
            return false;
        }
        internal static void NewMap(){
            if(!action)action=new GameObject("Little Owl / Airborne").AddComponent<Flight>();
        }
        internal void PageTick(){
            if(!DynamicMap.mapMaximized){
                if(page!=null&&page.open)page.Close();
                return;
            }
            if(page!=null&&!page.Valid){page.Remove();page=null;}
            if(page==null&&Time.unscaledTime>retryPage){
                retryPage=Time.unscaledTime+1;
                if(!GameManager.GetLocalHQ(out var side)||!side)return;
                bool show=false;
                for(int i=0;i<groups.Count;i++)if(groups[i].faction==side&&ConsolePage.Alive(groups[i])){show=true;break;}
                if(show||AirCargo.MyLift(side)||AnyPilot(side)||FieldGunner.Available(side))page=ConsolePage.Install(DynamicMap.i,side);
            }
            page?.Tick();
            page?.PlotLandingZones(this);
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
            if(zones)UnityEngine.Object.Destroy(zones.gameObject);
        }
        internal void Close(){
            if(open&&chosen.Count!=0)QuickPilot.Remember(chosen);
            resumeMember=null;GunnerClose();HideFieldMenu();
            airPage=false;flyer=null;airPick=0;pilotOnly=false;myHeli=null;closeWithMap=false;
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
            if(resumeMember!=null){
                var p=resumeMember;resumeMember=null;
                if(p.state!=State.Gone&&p.health>0&&p.team!=null&&p.team.faction==side&&
                    visible.Contains(p.team)&&System.Array.IndexOf(p.team.members,p)>=0)Pick(p.team,false);
            }
            PlaceSymbols();
        }
    }
    internal sealed partial class MapInput:MonoBehaviour,IPointerDownHandler,IPointerClickHandler,IDragHandler,IEndDragHandler {
        internal ConsolePage page;
        bool armed,add,dragged;
        static bool PanKey=>Input.GetKey(KeyCode.LeftAlt)||Input.GetKey(KeyCode.RightAlt);
        public void OnPointerDown(PointerEventData e){
            if(e.button!=PointerEventData.InputButton.Left)return;
            armed=page!=null&&page.Visible&&!PanKey&&!QuickWheel.Busy;
            add=Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift);
            dragged=false;
        }
        public void OnDrag(PointerEventData e){
            if(!armed||e.button!=PointerEventData.InputButton.Left||!page.Visible||QuickWheel.Busy)return;
            if(!dragged&&(e.pressPosition-e.position).sqrMagnitude<100)return;
            dragged=true;e.eligibleForClick=false;
            page.BoxDrag(e.pressPosition,e.position);
        }
        public void OnEndDrag(PointerEventData e){
            if(e.button!=PointerEventData.InputButton.Left)return;
            if(armed&&dragged&&page.Visible&&!QuickWheel.Busy)page.BoxFinish(e.pressPosition,e.position,add);
            Stop();
        }
        public void Stop(){armed=dragged=rightHeld=panning=false;page?.HideBox();}
        void OnDisable()=>Stop();
        public void OnPointerClick(PointerEventData e){
            if(!armed||dragged||!page.Visible||QuickWheel.Busy||e.button!=PointerEventData.InputButton.Left||
                (e.pressPosition-e.position).sqrMagnitude>=100)return;
            armed=false;
            page.Click(e.position,add);
        }
        internal static bool NativePick()=>!Flight.action||Flight.action.page==null||!Flight.action.page.Visible;
        internal static bool Controls(DynamicMap __instance,ref bool ___isPointerDown,ref bool ___isDragging){
            var page=Flight.action?Flight.action.page:null;
            if(page==null||page.map!=__instance||!page.Visible)return true;
            if(QuickWheel.Busy){
                ___isPointerDown=___isDragging=false;
                page.gestures.Stop();
                return false;
            }
            // MapControls also reads the pointer directly. Clear its pan latch
            // before it consumes the second frame of a selection gesture.
            if(!PanKey||page.DragActive){___isPointerDown=false;___isDragging=false;}
            bool down=Input.GetMouseButtonDown(1);
            if(!down&&!page.gestures.rightHeld)return true;
            var pos=(P)Input.mousePosition;
            if(down)page.gestures.BeginPan(pos);
            if(page.gestures.rightHeld)page.gestures.UpdatePan(pos,Input.GetMouseButtonUp(1),Input.GetMouseButton(1));
            // Native right-down places vehicle waypoints and clears the existing route.
            return !down;
        }
    }
}
