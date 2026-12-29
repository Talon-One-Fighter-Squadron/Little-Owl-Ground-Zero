using TMPro;
using UnityEngine;
using static UnityEngine.Mathf;
namespace AH16N.Airborne {
    internal sealed partial class ConsolePage {
        void Column(RectTransform root){
            // The two crew actions share this row with HELI.
            AirSwitch(119,2,82);
            counts=Write(root,"",6,39,196,44,16,normal);
            Tint(At("Stroke",root,7,89,194,1),line);
            for(int i=0;i<lines;i++){
                var tr=At("Team "+i,root,7,96+52*i,194,51);
                var r=rows[i]=new Row{fill=Tint(tr,Color.clear,true)};
                r.button=Press(tr,r.fill,()=>{if(r.team!=null)Pick(r.team,Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift));});
                r.name=Write(tr,"",1,2,48,22,16,lit);
                r.size=Write(tr,"",1,25,48,22,15,normal);
                r.load=Write(tr,"",56,2,136,22,16,normal,TextAlignmentOptions.MidlineLeft);
                r.status=Write(tr,"",56,25,136,22,15,normal,TextAlignmentOptions.MidlineLeft);
            }
            back=Command("<",7,417,45,()=>{rowPage=Max(0,rowPage-1);Refresh();});
            pager=Write(root,"",54,417,100,39,16,lit);
            more=Command(">",156,417,45,()=>{rowPage++;Refresh();});
            all=Command("ALL",7,464,52,()=>SelectAll(true));
            clear=Command("CLEAR",64,464,73,()=>SelectAll(false));
            orders[7]=Command("FIRE",142,464,59,()=>Arm(Directive.Fire));
            Tint(At("Stroke",root,7,518,194,1),line);
            summary=Write(root,"",6,529,196,28,16,lit);
            readout=Write(root,"",6,560,196,48,16,normal);
            string[] labels={"MOVE","ATTACK","DEFEND","HOLD","PICKUP","RIDE"};
            for(int k=1;k<=6;k++){
                int at=k;
                orders[k]=Command(labels[k-1],7+100*((k-1)%2),626+48*((k-1)/2),94,()=>Arm((Directive)at));
            }
            hint=Write(root,"",8,776,192,78,16,lit);
            hint.textWrappingMode=TextWrappingModes.Normal;
            Choices();
            Tint(At("Stroke",root,7,868,194,1),line);
            Write(root,"SHIFT ADD · RMB DRAG PAN\nRIGHT CLICK  CANCEL",6,879,196,60,13,weak);
        }
    }
}
