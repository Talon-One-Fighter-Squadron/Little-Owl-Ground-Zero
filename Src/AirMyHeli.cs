using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace AH16N.Airborne {
    internal sealed partial class ConsolePage {
        // Reuse the six-command area. Allocate the pilot controls only if a
        // local transport actually opens HELI and keep them until reflow.
        Button myAuto,myBoard;
        Aircraft myHeli;
        bool pilotOnly;
        void MyControls(bool show){
            if(show&&!myAuto){
                float x=compact?7:10;
                myAuto=Command(compact?"AUTO":"AUTO PICKUP",x,compact?626:477,compact?94:210,()=>MyCall(true));
                myBoard=Command(compact?"BOARD":"BOARD SELECTED",compact?107:230,compact?626:477,compact?94:210,()=>MyCall(false));
            }
            if(!myAuto)return;
            if(myAuto.gameObject.activeSelf!=show){
                myAuto.gameObject.SetActive(show);
                myBoard.gameObject.SetActive(show);
            }
            if(orders[1].gameObject.activeSelf==show)
                for(int i=1;i<=6;i++)orders[i].gameObject.SetActive(!show);
            if(!show)myHeli=null;
        }
        void MyCall(bool nearby){
            if(!Visible||!airPage||flyer||!myHeli||myHeli!=AirCargo.MyLift(side))return;
            if(!nearby&&(chosen.Count==0||vehicles.Count!=0)){Show("Select infantry only",true);return;}
            Decide(false);
            bool ok=AirCargo.CallRiders(myHeli,nearby?null:chosen,out string note);
            Show(note,!ok);
        }
        void ShowMyLift(Aircraft a){
            myHeli=a;MyControls(true);
            int vacant=AirCargo.OpenAirSeats(a,out bool parked);
            var d=AirCargo.LiftDeck(a);
            int aboard=d?d.aboard:0,waiting=d?d.reserved:0;
            bool selected=chosen.Count>0&&vehicles.Count==0;
            summary.text="MY HELI  ·  "+a.definition.code;
            readout.text=aboard+" IN   "+vacant+" FREE"+(compact?"\n":"   ")+
                (waiting>0?waiting+" BOARDING":chosen.Count+" SELECTED");
            myAuto.interactable=vacant>0;
            myBoard.interactable=vacant>0&&selected;
            var toggle=orders[7];
            toggle.interactable=true;
            var key=toggle.GetComponentInChildren<TMP_Text>();
            key.text="AI";key.color=lit;
            var img=(Image)toggle.targetGraphic;
            img.fillCenter=false;img.color=normal;
            bool report=matches.Count>0||Time.unscaledTime<noticeUntil;
            hint.color=report&&issue?caution:lit;
            hint.text=report?message:!parked?"Land level and come to a stop":
                waiting>0?"Boarding · Keep the helicopter still":
                vacant<=0?(d&&AirCargo.AirRoom(a,d)==0?"Cabin full":"Check cabin and cargo"):
                vehicles.Count>0?"Select infantry only":
                selected?"BOARD selected · AUTO calls nearby teams":"AUTO within 100 m · Or select teams";
        }
    }
}
