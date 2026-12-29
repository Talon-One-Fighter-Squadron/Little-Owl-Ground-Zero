using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;
namespace AH16N.Airborne {
    internal sealed partial class ConsolePage {
        Button fieldKey;
        RectTransform fieldMenu,fieldFooter;
        TMP_Text fieldTitle,fieldHelp,nextKey,returnKey;
        Person resumeMember;
        internal void ResumeAfterView(Person p){
            if(!Valid||!screen.isActive||!map||!DynamicMap.mapMaximized)return;
            resumeMember=p;refresh=0;
        }
        sealed class SoldierRow {
            internal TMP_Text number,role,launcher,health,rounds,arrow,state;
        }
        readonly Button[] fieldRows=new Button[4];
        readonly SoldierRow[] soldiers=new SoldierRow[4];
        readonly Person[] options=new Person[4];
        float RowTop=>compact?82:85;
        float RowStep=>compact?59:43;
        void FieldMenu(){
            fieldMenu=null;
            fieldKey=Command("FPS",compact?69:101,compact?2:4,compact?46:82,ShowFieldMenu);
        }
        void HideFieldMenu(){
            if(!fieldMenu)return;
            fieldMenu.gameObject.SetActive(false);
            if(root)root.GetComponent<Image>().enabled=true;
            if(roster)roster.gameObject.SetActive(true);
            System.Array.Clear(options,0,options.Length);
        }
        void ShowFieldMenu(){
            if(!Visible)return;
            if(chosen.Count!=1){Show("Select one friendly team",true);return;}
            if(airPage){airPage=false;flyer=null;pilotOnly=false;shownFlight=null;shownEscort=null;}
            Cancel();
            if(!fieldMenu)BuildFieldMenu();
            nextKey.text=FieldKeys.Label(FieldKey.Next);
            returnKey.text=FieldKeys.Label(FieldKey.Exit);
            // Swap pages. The map should show through the native MFD, never the
            // commands or input targets of the INF page beneath it.
            roster.gameObject.SetActive(false);
            root.GetComponent<Image>().enabled=false;
            fieldMenu.gameObject.SetActive(true);
            RefreshFieldMenu();
        }
        void BuildFieldMenu(){
            float w=root.sizeDelta.x,edge=compact?7:10,width=w-2*edge;
            fieldMenu=At("First person",root,0,0,w,0);
            fieldMenu.pivot=Vector2.up;
            fieldMenu.anchoredPosition=Vector2.zero;
            var sample=root.GetComponent<Image>();
            var bg=Tint(fieldMenu,sample.color,true);
            bg.sprite=sample.sprite;bg.type=sample.type;
            fieldTitle=Write(fieldMenu,"",edge+5,4,compact?108:112,39,compact?16:18,lit,TextAlignmentOptions.MidlineLeft);
            Write(fieldMenu,"TAKE CONTROL",compact?edge:115,compact?43:4,compact?width:220,compact?29:39,compact?16:19,lit);
            Command("BACK",compact?119:338,compact?2:4,compact?82:102,HideFieldMenu,fieldMenu);
            Tint(At("Stroke",fieldMenu,edge,compact?75:50,width,1),line);
            // Use the same column bounds for labels and content. A remote
            // player only receives team ammunition, never a per-soldier count.
            bool ammo=!AirNetwork.Client;
            float hp=ammo?287:348;
            const TextAlignmentOptions leftAlign=TextAlignmentOptions.MidlineLeft;
            const TextAlignmentOptions rightAlign=TextAlignmentOptions.MidlineRight;
            if(!compact){
                var head=At("Columns",fieldMenu,edge,54,width,28);
                Write(head,"NO",0,0,40,28,15,weak);
                Write(head,"ROLE",44,0,146,28,15,weak,leftAlign);
                Write(head,"LAUNCHER",193,0,91,28,15,weak,leftAlign);
                Write(head,"HP",hp,0,52,28,15,weak,rightAlign);
                if(ammo)Write(head,"RDS",345,0,55,28,15,weak,rightAlign);
            }
            for(int i=0;i<fieldRows.Length;i++){
                int slot=i;
                float h=RowStep-2;
                var row=At("Position "+(i+1),fieldMenu,edge,RowTop+i*RowStep,width,h);
                var b=fieldRows[i]=Press(row,Tint(row,on,true),()=>{
                    if(options[slot]!=null&&FieldControl.Choose(options[slot]))HideFieldMenu();
                });
                var colors=b.colors;
                colors.normalColor=new Color(1,1,1,.44f);
                colors.highlightedColor=Color.white;
                colors.pressedColor=new Color(.7f,.85f,.7f);
                colors.disabledColor=new Color(.6f,.6f,.6f,.18f);
                b.colors=colors;
                var r=soldiers[i]=new SoldierRow();
                float titleH=compact?29:h;
                r.number=Write(row,(i+1).ToString("00"),0,0,compact?30:40,titleH,16,normal);
                r.role=Write(row,"",compact?31:44,0,146,titleH,compact?16:17,lit,leftAlign);
                r.arrow=Write(row,">",width-23,0,22,titleH,17,lit);
                float y=compact?27:0,dataH=compact?26:h,size=compact?14:16;
                r.launcher=Write(row,"",compact?7:193,y,compact?72:91,dataH,size,normal,leftAlign);
                r.health=Write(row,"",compact?(ammo?73:135):hp,y,52,dataH,size,normal,rightAlign);
                if(ammo)r.rounds=Write(row,"",compact?127:345,y,compact?60:55,dataH,size,normal,rightAlign);
                r.state=Write(row,"",compact?7:193,y,compact?180:207,dataH,size,weak,leftAlign);
            }
            fieldHelp=Write(fieldMenu,"",edge,0,width,compact?55:44,compact?14:15,caution);
            fieldHelp.textWrappingMode=TextWrappingModes.Normal;
            fieldFooter=At("Bindings",fieldMenu,edge,0,width,compact?67:45);
            Tint(At("Stroke",fieldFooter,0,0,width,1),line);
            TMP_Text Binding(float x,float y,float length,string action){
                float keyWidth=compact?87:99;
                var keyLabel=Write(fieldFooter,"",x,y,keyWidth,27,15,lit,rightAlign);
                keyLabel.enableAutoSizing=true;keyLabel.fontSizeMin=11;keyLabel.fontSizeMax=15;
                Write(fieldFooter,action,x+keyWidth+10,y,length-keyWidth-10,27,15,normal,leftAlign);
                return keyLabel;
            }
            nextKey=Binding(0,compact?6:9,compact?width:225,compact?"Next":"Next soldier");
            returnKey=Binding(compact?0:225,compact?34:9,compact?width:205,"Return");
        }
        void RefreshFieldMenu(){
            if(!fieldMenu||!fieldMenu.gameObject.activeSelf)return;
            if(chosen.Count!=1||airPage){HideFieldMenu();return;}
            Team t=null;foreach(var g in chosen)t=g;
            fieldTitle.text="TEAM "+t.Callsign;
            var player=FieldControl.Local;
            bool park=false,waiting=FieldControl.Waiting;
            int shown=0;
            for(int i=0;i<options.Length;i++){
                var p=options[i]=t.members[i];
                var row=fieldRows[i];
                bool present=p!=null&&p.state!=State.Gone&&p.rig.Exists;
                row.gameObject.SetActive(present);
                if(!present)continue;
                var rect=(RectTransform)row.transform;
                rect.anchoredPosition=new Vector2(rect.anchoredPosition.x,-RowTop-shown++*RowStep-rect.sizeDelta.y*.5f);
                var why=FieldControl.Check(p,player);
                park|=why==FieldControl.Msg.Park;
                bool ready=row.interactable=why==FieldControl.Msg.None&&!waiting;
                var r=soldiers[i];
                r.role.text=p.role+(FieldMedical.Medic(p)?" + MED":"");
                r.role.color=ready?lit:weak;
                r.number.color=ready?normal:weak;
                r.arrow.enabled=ready;
                bool details=why==FieldControl.Msg.None||why==FieldControl.Msg.Park;
                r.state.text=details?"":why==FieldControl.Msg.Occupied?"In use":
                    FieldMedical.Wounded(p)?"Wounded":p.state==State.Seated||p.state==State.Road?"Aboard":"Unavailable";
                r.launcher.text=!details?"":p.launcher==TubeRole.None?"-":p.launcher.ToString();
                r.health.text=details?RoundToInt(p.health*100)+"%":"";
                if(r.rounds)r.rounds.text=details?p.stores.Total+(compact?" RDS":""):"";
            }
            string note=Time.unscaledTime<noticeUntil?message:park?FieldControl.Notice(FieldControl.Msg.Park):
                waiting?"Requesting control":shown==0?"No soldiers available":"";
            fieldHelp.text=note;
            float y=RowTop+shown*RowStep+7;
            void Place(RectTransform tr){
                tr.anchoredPosition=new Vector2(tr.anchoredPosition.x,-y-tr.sizeDelta.y*.5f);
                y+=tr.sizeDelta.y;
            }
            if(!string.IsNullOrEmpty(note))Place(fieldHelp.rectTransform);
            Place(fieldFooter);
            fieldMenu.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,y);
        }
    }
}
