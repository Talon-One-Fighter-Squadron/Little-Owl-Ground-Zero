using System;
using NuclearOption.Networking;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal static partial class FieldGunner {
        internal static bool Enabled=>installed&&GameManager.gameState==GameState.Multiplayer&&
            (AirNetwork.Host||AirNetwork.CanSend);
        internal static bool Pending=>Time.unscaledTime<waiting;
        internal static bool Parked(Player player)=>Ready(player)&&!Active&&!FieldControl.Active&&!FieldPassenger.Active;
        internal static void PilotToggle(){
            var p=Local();
            if(p&&OwlSeat.For(p.Aircraft)!=null)OwlSeat.Toggle();
            else if(p&&p.Aircraft)Request(Piloting(p)?Order.Close:Order.Open,p.Aircraft.NetId);
        }
        internal static void Board(uint token){
            var s=ByTicket(token);
            if(s!=null&&s.friendly&&!s.privateSeat&&s.air&&s.air.Player&&s.occupant==0&&!FieldPassenger.Active)Request(Order.Join,token);
        }
        internal static void Disembark()=>Leave();
        internal static int List(FactionHQ faction,Seat[] choices,int first){
            Array.Clear(choices,0,choices.Length);
            int count=0;
            foreach(var s in seats){
                if(!s.friendly||s.privateSeat||!s.air||!s.air.Player||s.air.NetworkHQ!=faction||!s.Valid)continue;
                int row=count++-first;
                if(row>=0&&row<choices.Length)choices[row]=s;
            }
            return count;
        }
        internal static string Report(){
            if(Pending)return "Waiting for host";
            if(Time.unscaledTime>noticeUntil)return null;
            switch(notice){
                case Result.Opened:return "Seats open";
                case Result.Closed:return "Seats closed";
                case Result.Left:return "Seat released";
                case Result.Changed:return "Seat unavailable";
                case Result.Park:return "Park before joining";
                case Result.Busy:return "Position occupied";
                case Result.Offline:return "Crew link offline";
                case Result.Missing:return "Fit window guns";
                case Result.Revoked:return "Crew duty ended";
                default:return null;
            }
        }
    }

    internal sealed partial class ConsolePage {
        internal TMP_FontAsset CrewFont=>font;
        const int seatRows=5;
        Button crewKey,crewAccess,crewPrev,crewNext,crewLeave;
        TMP_Text crewPageText,crewStatus,crewPolicy,crewHint,crewAction,crewEmpty;
        RectTransform crewPanel;
        readonly FieldGunner.Seat[] crewRoster=new FieldGunner.Seat[seatRows];
        readonly OwlSeat[] owlRoster=new OwlSeat[seatRows];
        readonly uint[] crewButtons=new uint[seatRows];
        readonly Button[] crewRow=new Button[seatRows];
        readonly TMP_Text[] crewName=new TMP_Text[seatRows],crewLabel=new TMP_Text[seatRows],crewJoin=new TMP_Text[seatRows];
        int crewPage;
        void GunnerUI(RectTransform parent){
            crewPanel=null;
            if(GameManager.gameState!=GameState.Multiplayer)return;
            crewKey=Command("CREW",compact?7:10,compact?2:4,compact?58:88,ShowCrew);
        }
        void ShowCrew(){
            if(!Visible||!FieldGunner.Enabled)return;
            Cancel();crewPage=0;
            if(!crewPanel)BuildCrew();
            crewPanel.SetAsLastSibling();crewPanel.gameObject.SetActive(true);
            GunnerRefresh();
        }
        void GunnerClose(){
            if(crewPanel)crewPanel.gameObject.SetActive(false);
            Array.Clear(crewRoster,0,crewRoster.Length);Array.Clear(owlRoster,0,owlRoster.Length);
        }
        void BuildCrew(){
            float w=root.sizeDelta.x,h=root.sizeDelta.y;
            float margin=compact?8:14,width=w-margin*2;
            crewPanel=At("Flight crew",root,0,0,w,h);
            Tint(crewPanel,new Color32(9,20,17,255),true);
            Button ActionButton(string text,float x,float y,float length,Action action){
                var rect=At(text,crewPanel,x,y,length,37);
                var img=Box(rect,lit);Write(rect,text,0,0,length,37,compact?14:16,lit);
                return Press(rect,img,action);
            }
            Write(crewPanel,"FLIGHT CREW",margin,7,width-68,37,compact?16:20,lit,TextAlignmentOptions.MidlineLeft);
            ActionButton("BACK",w-margin-64,7,64,GunnerClose);
            Tint(At("Stroke",crewPanel,margin,53,width,1),line);
            crewPolicy=Write(crewPanel,"",margin,60,width,28,compact?14:16,normal);
            crewAccess=ActionButton("OPEN SEATS",margin,94,width,FieldGunner.PilotToggle);
            crewAction=crewAccess.GetComponentInChildren<TMP_Text>();
            float top=compact?208:173,rowH=compact?84:51;
            crewHint=Write(crewPanel,"",margin,90,width,top-107,compact?14:15,normal);
            crewHint.textWrappingMode=TextWrappingModes.Normal;
            Write(crewPanel,"FRIENDLY SEATS",margin,top-31,width,24,14,weak,TextAlignmentOptions.MidlineLeft);
            for(int i=0;i<seatRows;i++){
                int row=i;
                var area=At("Crew seat "+i,crewPanel,margin,top+i*rowH,width,rowH-3);
                crewRow[i]=Press(area,Tint(area,new Color32(32,71,48,223),true),()=>{if(owlRoster[row]!=null)OwlSeat.Join(crewButtons[row]);else FieldGunner.Board(crewButtons[row]);});
                float labelWidth=compact?width-12:width-112;
                crewName[i]=Write(area,"",7,2,labelWidth,22,16,normal,TextAlignmentOptions.MidlineLeft);
                crewLabel[i]=Write(area,"",7,24,labelWidth,21,14,weak,TextAlignmentOptions.MidlineLeft);
                crewJoin[i]=Write(area,"",compact?4:width-101,compact?48:0,compact?width-8:98,compact?28:rowH-3,16,lit);
            }
            crewEmpty=Write(crewPanel,"",margin,top+20,width,104,16,weak);
            crewEmpty.textWrappingMode=TextWrappingModes.Normal;
            float nav=top+seatRows*rowH+3;
            crewPrev=ActionButton("<",margin,nav,42,()=>{crewPage=Max(0,crewPage-1);GunnerRefresh();});
            crewNext=ActionButton(">",w-margin-42,nav,42,()=>{crewPage++;GunnerRefresh();});
            crewPageText=Write(crewPanel,"",margin+44,nav,width-88,37,15,normal);
            crewStatus=Write(crewPanel,"",margin,nav+39,width,35,compact?14:16,caution);
            crewLeave=ActionButton("LEAVE GUN",margin,nav+76,width,FieldGunner.Disembark);
            var text=Write(crewPanel,"Little Owl control starts clear of the ramp. Use Aim and Fire at door guns. Backspace leaves an idle seat.",margin,nav+115,width,h-nav-122,compact?14:15,normal);
            text.textWrappingMode=TextWrappingModes.Normal;
        }
        void GunnerRefresh(){
            if(crewKey)crewKey.interactable=FieldGunner.Enabled;
            if(!crewPanel||!crewPanel.gameObject.activeSelf)return;
            if(!FieldGunner.Enabled||!GameManager.GetLocalPlayer<Player>(out var owner)||!owner){GunnerClose();return;}
            int ListCrew(){
                int guns=FieldGunner.List(side,crewRoster,crewPage*seatRows);
                return guns+OwlSeat.List(side,owlRoster,crewPage*seatRows-guns);
            }
            int count=ListCrew();
            int pages=Max(1,(count+seatRows-1)/seatRows);
            if(crewPage>=pages){crewPage=pages-1;ListCrew();}
            crewPrev.interactable=crewPage>0;crewNext.interactable=crewPage+1<pages;
            crewPageText.text=(crewPage+1)+" / "+pages;
            var bay=OwlSeat.For(owner.Aircraft);
            bool duty=FieldGunner.Active,open=bay!=null?bay.open:FieldGunner.Piloting(owner);
            bool pilot=!duty&&!FieldPassenger.Active&&owner.Aircraft&&!owner.Aircraft.disabled&&(bay!=null||Cabin.Find(owner.Aircraft)==Cabin.Ibis);
            bool parked=FieldGunner.Parked(owner),pending=FieldGunner.Pending;
            crewPolicy.text=bay!=null?(bay.occupant!=0?"LITTLE OWL   /   CREWED":bay.open?"LITTLE OWL   /   OPEN":"C-75   /   LITTLE OWL"):duty?"ON GUN DUTY":pilot?(open?"SEATS OPEN":"PILOT ONLY"):"GUNNER";
            crewAccess.gameObject.SetActive(pilot);crewAccess.interactable=!pending&&!(bay?.Busy??false);
            crewAction.text=open?"CLOSE SEATS":"OPEN SEATS";
            crewLeave.gameObject.SetActive(duty);
            crewHint.text=pilot?"":duty?"Close the map to resume.":parked?"Choose a seat to join.":"Park or return your aircraft before joining.";
            crewEmpty.text=count!=0?"":bay!=null?"Open seats to invite an Owl pilot.":pilot?"Equip window guns and open your seats.":"No friendly seats open";
            for(int i=0;i<seatRows;i++){
                var s=crewRoster[i];var flight=owlRoster[i];crewRow[i].gameObject.SetActive(s!=null||flight!=null);
                if(flight!=null){
                    var jet=flight.Plane;
                    crewButtons[i]=jet.NetId;
                    crewName[i].text=jet.Player.GetDisplayName(PlayerNameContext.Other);
                    crewLabel[i].text="C-75   /   LITTLE OWL";
                    crewJoin[i].text=flight.occupant!=0?"CREWED":jet==owner.Aircraft?"OPEN":"JOIN";
                    crewRow[i].interactable=flight.occupant==0&&jet!=owner.Aircraft&&!flight.Busy&&
                        !pending&&parked&&OwlArrival.CanLaunch(owner,jet,out _);
                    crewJoin[i].color=crewRow[i].interactable?lit:weak;
                    continue;
                }
                if(s==null)continue;
                crewButtons[i]=s.ticket;
                bool own=s.air==owner.Aircraft,busy=s.occupant!=0;
                crewName[i].text=s.air.Player?s.air.Player.GetDisplayName(PlayerNameContext.Other):"UH-90";
                crewLabel[i].text=(s.side<0?"LEFT   ":"RIGHT   ")+s.Caption;
                crewJoin[i].text=busy?(s.occupant==owner.NetId?"YOU":"CREWED"):own?"OPEN":"JOIN";
                crewRow[i].interactable=!busy&&!own&&parked&&!pending;
                crewJoin[i].color=busy?caution:crewRow[i].interactable?lit:weak;
            }
            crewStatus.text=OwlSeat.Report??(bay!=null&&bay.occupant!=0?"Select cargo and fire to launch":null)??FieldGunner.Report()??(open?"Closing releases crew":!parked&&!duty?"Park before joining":"");
        }
    }
}
