using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using V=UnityEngine.Vector3;
using P=UnityEngine.Vector2;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal sealed partial class ConsolePage {
        static readonly Color lit=new Color32(128,255,131,255),normal=new Color32(177,220,183,255),
            weak=new Color32(118,163,132,255),caution=new Color32(255,188,103,255),
            line=new Color32(95,196,108,143),on=new Color32(73,166,79,71);
        const int lines=6;
        internal readonly HashSet<Team> chosen=new HashSet<Team>();
        internal readonly List<Team> visible=new List<Team>(96);
        internal Directive pending;
        int rowPage;
        float refresh,noticeUntil;
        TMP_Text counts,pager,readout,hint,summary;
        string message;
        bool issue;
        sealed class Row {
            internal Team team;
            internal TMP_Text name,size,load,status;
            internal Image fill;
            internal Button button;
        }
        readonly Row[] rows=new Row[lines];
        readonly Button[] orders=new Button[8];
        Button back,more,all,clear;
        static RectTransform Node(string name,Transform holder,float w,float h){
            var obj=new GameObject(name,typeof(RectTransform)){layer=holder.gameObject.layer};
            var rect=(RectTransform)obj.transform;
            rect.SetParent(holder,false);rect.sizeDelta=new P(w,h);return rect;
        }
        RectTransform At(string name,RectTransform owner,float x,float y,float w,float h){
            var tr=Node(name,owner,w,h);tr.anchorMax=tr.anchorMin=V.up;
            tr.anchoredPosition=new P(x+w*.5f,-y-h*.5f);return tr;
        }
        TMP_Text Write(RectTransform holder,string text,float x,float y,float w,float h,float size,Color color,TextAlignmentOptions align=TextAlignmentOptions.Center){
            var txt=At("Label",holder,x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
            txt.font=font;txt.fontSize=size;txt.textWrappingMode=TextWrappingModes.NoWrap;
            txt.color=color;txt.raycastTarget=false;txt.overflowMode=TextOverflowModes.Ellipsis;
            txt.alignment=align;txt.richText=false;txt.text=text;return txt;
        }
        static Image Tint(RectTransform area,Color c,bool target=false){
            var img=area.gameObject.AddComponent<Image>();img.color=c;img.raycastTarget=target;return img;
        }
        Image Box(RectTransform area,Color c){
            var b=Tint(area,c,true);b.sprite=outline;b.type=Image.Type.Sliced;b.fillCenter=false;
            return b;
        }
        Button Press(RectTransform tr,Image img,Action act){
            var b=tr.gameObject.AddComponent<Button>();b.targetGraphic=img;
            b.navigation=new Navigation{mode=Navigation.Mode.None};
            var colors=b.colors;colors.fadeDuration=.08f;colors.normalColor=Color.white;
            colors.highlightedColor=new Color(1.35f,1.28f,1.35f);
            colors.disabledColor=new Color(.4f,.54f,.45f,.62f);
            b.colors=colors;b.onClick.AddListener(()=>{if(!QuickWheel.Busy)act();});return b;
        }
        RectTransform roster;
        Button Command(string label,float x,float y,float w,Action run,RectTransform page=null){
            var tr=At(label,page?page:roster,x,y,w,39);
            var box=Box(tr,lit);
            Write(tr,label,2,0,w-4,39,16,lit);
            return Press(tr,box,run);
        }
        bool compact;
        // Only reflow across an aspect-ratio breakpoint, not on zoom or map pan.
        void ResizeRoster(bool useColumn){
            bool picking=fieldMenu&&fieldMenu.gameObject.activeSelf;
            HideFieldMenu();
            compact=useColumn;
            for(int i=root.childCount-1;i>=0;i--){
                var obj=root.GetChild(i).gameObject;
                obj.SetActive(false);UnityEngine.Object.Destroy(obj);
            }
            root.sizeDelta=compact?new P(208,954):new P(450,650);
            Draw();refresh=0;
            if(picking)ShowFieldMenu();
        }
        void Draw(){
            roster=At("Orders",root,0,0,root.sizeDelta.x,root.sizeDelta.y);
            GunnerUI(roster);
            FieldMenu();
            if(compact)Column(roster);
            else WideRoster(roster);
        }
        void WideRoster(RectTransform root){
            Write(root,"INFANTRY",189,5,145,36,19,lit);
            AirSwitch(338,4,102);
            counts=Write(root,"",10,42,430,27,16,normal);
            Tint(At("Stroke",root,10,77,430,1),line);
            Write(root,"TEAM",19,84,58,25,15,weak);
            Write(root,"MEN",80,84,42,25,15,weak);
            Write(root,"EQUIPMENT",139,84,133,25,15,weak,TextAlignmentOptions.MidlineLeft);
            Write(root,"STATUS",270,84,162,25,15,weak,TextAlignmentOptions.MidlineLeft);
            for(int i=0;i<lines;i++){
                var tr=At("Team "+i,root,10,113+36*i,430,35);
                var r=rows[i]=new Row{fill=Tint(tr,Color.clear,true)};
                r.button=Press(tr,r.fill,()=>{if(r.team!=null)Pick(r.team,Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift));});
                r.name=Write(tr,"",5,0,67,35,17,lit);
                r.size=Write(tr,"",69,0,48,35,16,normal);
                r.load=Write(tr,"",129,0,126,35,16,normal,TextAlignmentOptions.MidlineLeft);
                r.status=Write(tr,"",260,0,164,35,16,normal,TextAlignmentOptions.MidlineLeft);
            }
            back=Command("<",10,340,48,()=>{rowPage=Max(0,rowPage-1);Refresh();});
            pager=Write(root,"",62,340,82,39,16,lit);
            more=Command(">",147,340,48,()=>{rowPage++;Refresh();});
            all=Command("ALL",211,340,65,()=>SelectAll(true));
            clear=Command("CLEAR",282,340,75,()=>SelectAll(false));
            orders[7]=Command("FIRE",363,340,77,()=>Arm(Directive.Fire));
            Tint(At("Stroke",root,10,393,430,1),line);
            summary=Write(root,"",10,403,430,28,17,lit);
            readout=Write(root,"",10,434,430,28,15.8f,normal);
            string[] labels={"MOVE","ATTACK","DEFEND","HOLD","PICKUP","RIDE"};
            for(int k=1;k<=6;k++){
                int at=k;
                orders[k]=Command(labels[k-1],10+145*((k-1)%3),477+48*((k-1)/3),140,()=>Arm((Directive)at));
            }
            hint=Write(root,"",8,581,434,26,16,lit);
            Choices();
            Write(root,"SHIFT  ADD    RIGHT DRAG  PAN    RIGHT CLICK  CANCEL",8,611,434,25,13.5f,weak);
        }
        static string Load(Team g){
            bool at=false,aa=false;
            foreach(var p in g.members)if(p!=null&&p.state!=State.Gone&&p.remainingTubes>0){
                at|=p.launcher==TubeRole.Javelin;aa|=p.launcher==TubeRole.Stinger;
            }
            var text=g.pair==null?(g.remoteGun==1?"HMG":g.remoteGun==2?"Cannon":"Rifles"):g.pair.cart?"Cannon":"HMG";
            return at&&aa?text+" + AT/AA":at?text+" + AT":aa?text+" + AA":text;
        }
        internal static int Aggregate(Team group,out int field,out int seated,out int boarding,out int rounds,out int antiAir,out int antiGround){
            field=seated=boarding=rounds=antiAir=antiGround=0;
            int live=0;
            foreach(var p in group.members){
                if(p==null||p.state==State.Gone||!p.rig.Exists)continue;
                live++;
                if(p.state==State.Field&&!p.on)field++;
                else if(p.state==State.Seated||p.state==State.Road)seated++;
                else if(p.state==State.Board||p.state==State.Sit||p.state==State.Climb||p.state==State.Mount)boarding++;
                rounds+=p.stores.Total;
                if(p.launcher==TubeRole.Javelin)antiGround+=p.remainingTubes;
                if(p.launcher==TubeRole.Stinger)antiAir+=p.remainingTubes;
            }
            if(group.remoteRounds>=0)rounds=group.remoteRounds;
            return live;
        }
        bool Riding(){
            if(chosen.Count==0)return false;
            foreach(var g in chosen)if(g.truck==null&&!g.remoteRide)return false;
            return true;
        }
        internal void Rejoin(Team lead){
            if(chosen.Remove(lead.remnant))chosen.Add(lead);
        }
        internal void Refresh(){
            if(!Flight.action)return;
            PruneVehicles();
            visible.Clear();
            int count=0,down=0,seated=0,selected=0,held=0,aa=0,at=0,mags=0;
            foreach(var g in Flight.action.groups){
                if(g.faction!=side)continue;
                int members=Aggregate(g,out int field,out int seats,out int board,out int rounds,out int sky,out int armor);
                if(members==0){chosen.Remove(g);continue;}
                visible.Add(g);
                count+=members;down+=field;seated+=seats;
                if(chosen.Contains(g)){
                    selected+=members;held+=seats;mags+=rounds;at+=armor;aa+=sky;
                }
            }
            int pages=Max(1,(visible.Count+lines-1)/lines);
            rowPage=Clamp(rowPage,0,pages-1);back.interactable=rowPage>0;more.interactable=rowPage+1<pages;
            int cars=vehicles.Count;
            all.interactable=visible.Count>0;clear.interactable=Any;
            counts.text=compact?count+" TOTAL\n"+down+" OUT    "+seated+" IN":count+" TOTAL    "+down+" ON GROUND    "+seated+" SEATED";
            pager.text=(rowPage+1)+" / "+pages;
            for(int k=0;k<lines;k++){
                int j=rowPage*lines+k;
                var r=rows[k];r.team=j<visible.Count?visible[j]:null;
                r.button.gameObject.SetActive(r.team!=null);
                if(r.team==null)continue;
                var g=r.team;
                int live=Aggregate(g,out var field,out var seats,out var inbound,out _,out _,out _);
                bool mark=chosen.Contains(g);
                r.name.text=(mark?"> ":"  ")+g.Callsign;
                r.size.text=compact?live+"/4":live.ToString();r.size.color=live<4?caution:normal;
                r.load.text=Load(g);
                r.fill.color=mark?on:new Color(.13f,.31f,.19f,(j&1)==0?.21f:.11f);
                string state=g.truck!=null||g.remoteRide?g.Activity:seats==live?(g.assigned?g.landing.task+" set":"Aboard"):inbound>0?"Boarding":
                    field==0?"Deploying":field!=live?"Regrouping":g.Activity;
                r.status.text=FieldMedical.Status(g,state);r.status.color=g.heldUp&&field>0?caution:mark?lit:normal;
            }
            if(!Any&&!airPage){pending=Directive.None;if(matches.Count>0)Decide(false);}
            summary.text=!Any?"SELECT UNITS":cars>0?chosen.Count+(chosen.Count==1?" TEAM   ":" TEAMS   ")+cars+" VEH":
                compact?chosen.Count+" SEL   "+selected+" MEN":chosen.Count+" SELECTED    "+selected+" TROOPS";
            readout.text=!Any?(compact?"Click a team or\ndrag a box":"Click a team or drag around friendly units"):
                selected==0?(cars==1?vehicles[0].definition.code:"Ground vehicles"):
                compact?mags+" ROUNDS\n"+at+" AT   "+aa+" AA":mags+" ROUNDS    "+at+" AT    "+aa+" AA";
            if(liftMenu)liftMenu.GetComponentInChildren<TMP_Text>().text=airPage?"BACK":"HELI";
            GunnerRefresh();RefreshFieldMenu();
            if(airPage){RefreshLift();return;}
            if(myHeli||myAuto&&myAuto.gameObject.activeSelf)MyControls(false);
            bool riding=Riding();
            for(int k=1;k<orders.Length;k++){
                var b=orders[k];var caption=b.GetComponentInChildren<TMP_Text>();
                caption.text=k==6&&riding?"UNLOAD":b.name;
                bool active=pending==(Directive)k;
                b.interactable=Any&&(k<5||k==7&&(cars>0||held<selected)||cars==0&&(k==6&&riding||held<selected));
                var img=(Image)b.targetGraphic;img.color=active?lit:normal;
                img.fillCenter=active;
                caption.color=active?Color.black:b.interactable?lit:weak;
            }
            bool report=matches.Count>0||Time.unscaledTime<noticeUntil;
            hint.color=report&&issue?caution:lit;
            hint.text=report?message:pending==Directive.None?(!Any?"Square  friendly     Diamond  enemy":"Click a hostile to focus fire"):
                pending==Directive.Fire?(compact?"Click or drag\nover hostiles\nHold position":"Hold position · Click or drag on targets"):
                pending==Directive.Pickup?"Click or drag over a landed aircraft":pending==Directive.Embark?"Click or drag over an APC or truck":
                pending==Directive.Attack?(compact?"Click a target\nor base, or drag\nover hostiles":"Click target or base · Drag over hostiles"):"Select a position on the map";
        }
        internal void Pick(Team team,bool add){
            if(!add)ClearSelection();
            if(!add||!chosen.Remove(team))chosen.Add(team);
            rowPage=Max(0,visible.IndexOf(team)/lines);
            Cancel();
        }
        internal void Cancel(){airPick=0;Decide(false);pending=Directive.None;noticeUntil=scanAt=0;if(open)Refresh();}
        internal void Show(string text,bool warning=false){
            message=text;issue=warning;noticeUntil=Time.unscaledTime+(warning?3.5f:2.45f);Refresh();
        }
    }
}
