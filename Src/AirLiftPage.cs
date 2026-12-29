using UnityEngine;
using UnityEngine.UI;
using TMPro;
using V=UnityEngine.Vector3;
using P=UnityEngine.Vector2;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal sealed partial class ConsolePage {
        internal bool airPage;
        internal Aircraft flyer;
        internal int airPick;
        Button liftMenu;
        SortiePilot shownFlight;
        AirEscort shownEscort;
        static readonly string[] liftKeys={"","AUTO","LAND","DROP","BOARD","ESCORT","RELEASE","PILOT"};
        void AirSwitch(float x,float y,float w){
            myAuto=myBoard=null;myHeli=null;
            liftMenu=Command("HELI",x,y,w,()=>{
                airPage=!airPage;flyer=null;pilotOnly=false;
                shownFlight=null;shownEscort=null;Cancel();
            });
            if(airPage)liftMenu.GetComponentInChildren<TMP_Text>().text="BACK";
        }
        void PickPilot(Aircraft a){
            if(!AirCargo.FriendlyPilot(a,side)){Cancel();Show("Pilot unavailable",true);return;}
            flyer=a;Cancel();
        }
        bool ClickLift(P pixel){
            if(!flyer){
                PositionContacts(true);
                if(ChooseCarrier(Local(pixel),null,true))return true;
                if(myHeli)return false;
                Show("Select a friendly AI helicopter",true);return true;
            }
            if(airPick==0)return false;
            var pt=MedicalPad(pixel,out var approach)?approach:World(pixel).ToLocalPosition();
            pt.y=Datum.LocalSeaY+12000;
            if(!Physics.Raycast(pt,V.down,out var hit,12200,PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore)||
               hit.point.y<=WaterManager.GetPositionOnWater(hit.point).y+.24f){
                Show("Select dry, level ground",true);return true;
            }
            string note="Order sent";
            bool accepted=AirNetwork.Client?
                AirNetwork.DirectPilot(airPick,flyer,hit.point.ToGlobalPosition(),chosen,vehicles):
                SortiePilot.Route(flyer,side,hit.point.ToGlobalPosition(),airPick!=3,airPick==1,out note,chosen);
            if(AirNetwork.Client&&!accepted)note="Check flight availability";
            if(accepted)airPick=0;
            Show(note,!accepted);
            return true;
        }
        void LiftAction(int k){
            if(!Visible)return;
            if(k==7){pilotOnly=!flyer&&!pilotOnly;flyer=null;Cancel();return;}
            if(!AirCargo.FriendlyPilot(flyer,side)){flyer=null;Cancel();return;}
            if(k>=1&&k<=3){
                airPick=airPick==k?0:k;noticeUntil=0;Refresh();return;
            }
            airPick=0;
            if(AirNetwork.Client){
                bool sent=AirNetwork.DirectPilot(k,flyer,default,chosen,vehicles);
                Show(sent?"Order sent":"Check selection and connection",!sent);return;
            }
            switch(k){
                case 4:
                    var boarding=flyer.GetComponent<SortiePilot>();
                    int n=boarding?boarding.BoardSelected(chosen):0;
                    Show(n==1?"Boarding 1 team":n>1?"Boarding "+n+" teams":"Check range and spare seats",n==0);break;
                case 5:
                    if(chosen.Count+vehicles.Count!=1){Show("Select one team or vehicle",true);return;}
                    Team group=null;
                    foreach(var g in chosen)group=g;
                    bool ok=AirEscort.Pin(flyer,side,group,vehicles.Count==1?vehicles[0]:null,out var text);
                    Show(text,!ok);break;
                case 6:
                    if(flyer.TryGetComponent<SortiePilot>(out var job)&&job.mapOrder){
                        job.ReleaseFlight();Show("Release when ramp is clear");
                    }else if(flyer.TryGetComponent<AirEscort>(out var guard)){
                        guard.Release();Show("Escort released");
                    }else Show("No active map order",true);
                    break;
            }
        }
        void RefreshLift(){
            if(flyer&&!AirCargo.FriendlyPilot(flyer,side)){flyer=null;airPick=0;Decide(false);}
            shownFlight=flyer?flyer.GetComponent<SortiePilot>():null;
            shownEscort=flyer?flyer.GetComponent<AirEscort>():null;
            var own=AirCargo.MyLift(side);
            if(!flyer&&!pilotOnly&&own){ShowMyLift(own);return;}
            MyControls(false);
            var view=AirNetwork.ViewPilot(flyer,shownFlight,shownEscort);
            int cargo=view.freight,aboard=view.aboard,available=view.room;
            bool free=flyer&&!view.busy,capable=view.capable;
            bool mapping=view.mapping,collecting=view.collecting,load=view.canLoad;
            bool carryingWounded=collecting&&aboard>0&&FieldMedical.Aboard(AirCargo.LiftDeck(flyer));
            int ng=chosen.Count+vehicles.Count;
            summary.text=flyer?flyer.definition.code+"   "+(view.escort?"Escort":view.busy?view.phase:"Available"):"AIRLIFT / ESCORT";
            string next=collecting&&view.hasNext?" · DROP SET":"";
            readout.text=!flyer?"Click a friendly AI helicopter":
                view.escort?view.phase:capable?aboard+" IN   "+available+" FREE"+
                (compact?"\n":"    ")+(cargo>0?cargo+" CARGO":(ng+" SEL"+next)):"Combat helicopter";
            for(int i=1;i<orders.Length;i++){
                var b=orders[i];var label=b.GetComponentInChildren<TMP_Text>();
                label.text=i==7&&own?"MINE":liftKeys[i];
                bool selected=airPick==i;
                b.interactable=i<3?free&&capable&&available>0:i==3?collecting||free&&aboard>0:
                    i==4?load&&available>0&&chosen.Count>0&&vehicles.Count==0:
                    i==5?(free||view.escort)&&ng==1:i==6?mapping||view.escort:flyer||own;
                var img=(Image)b.targetGraphic;
                img.fillCenter=selected;img.color=selected?lit:normal;
                label.color=selected?Color.black:b.interactable?lit:weak;
            }
            bool report=matches.Count>0||Time.unscaledTime<noticeUntil;
            hint.color=report&&issue||airPick!=0&&cargo>0?caution:lit;
            hint.text=report?message:!flyer?"Select an AI helicopter on the map":
                airPick==3?"Select drop LZ · Orders or capture":
                airPick!=0&&cargo>0?"Set pickup LZ · Unloads cargo first":
                airPick==1&&usedPins>0?"Set LZ or choose MED for pickup":
                airPick==1?"Set LZ · Auto-board within 100 m":
                airPick==2?(chosen.Count>0?"Set LZ · Selected teams walk in":"Set LZ · Manual boarding"):
                view.escort?"Select a new escort target or release":
                collecting&&view.incomplete?"Pickup incomplete · BOARD or DROP":
                carryingWounded&&view.unsafeZone?"No safe base LZ · DROP to choose":
                collecting&&view.unsafeZone?"No safe objective LZ · DROP to choose":
                carryingWounded&&view.onward>0&&!view.hasNext?"CASEVAC in "+Max(0,CeilToInt(view.onward-Time.time))+"s · DROP to override":
                collecting&&view.onward>0&&!view.hasNext?"Auto capture in "+Max(0,CeilToInt(view.onward-Time.time))+"s · DROP to override":
                load?"Select teams + BOARD · DROP for next LZ":
                collecting?"DROP to set destination · RELEASE to end":
                view.busy?"Active flight":
                ng==1?"ESCORT selected unit or set an LZ":
                capable?"AUTO pickup · LAND for manual boarding":"Select one team or vehicle to escort";
        }
        bool FlightLine(){
            if(!flyer)return false;
            GlobalPosition point;
            if(AirNetwork.Client){
                if(!AirNetwork.pilots.TryGetValue(flyer.NetId,out var v)||!v.marker&&!v.escort)return false;
                point=v.mark;
            }else if(shownFlight&&shownFlight.mapOrder){
                if(!shownFlight.TryMarker(out point))return false;
            }else if(shownEscort)point=shownEscort.anchor;
            else return false;
            P end=Project(point),start=Project(flyer.GlobalPosition());
            var delta=end-start;
            destination.anchoredPosition=end;
            routeLine.anchoredPosition=(start+end)*.5f;
            routeLine.sizeDelta=new P(1.4f,delta.magnitude);
            routeLine.localRotation=Quaternion.Euler(0,0,Atan2(delta.y,delta.x)*Rad2Deg-90);
            return true;
        }
    }
}
