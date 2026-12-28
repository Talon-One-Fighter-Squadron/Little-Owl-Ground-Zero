using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using P=UnityEngine.Vector2;

namespace AH16N.Airborne {
    internal sealed partial class Flight {
        internal readonly List<SortiePilot> liftOrders=new List<SortiePilot>(2);
    }
    internal sealed partial class SortiePilot {
        internal bool TryMarker(out GlobalPosition point){
            point=default;
            if(!mapOrder||releasing||!PilotOK)return false;
            if(hasNext){point=nextMark.at;return true;}
            if(unloading||waitingAtLZ)return false;
            point=survey!=null&&survey.valid?survey.site:mark.at;
            return true;
        }
    }
    internal sealed partial class ConsolePage {
        RectTransform zones;
        readonly List<RectTransform> pins=new List<RectTransform>(2);
        int pinCount;
        RectTransform AddZone(){
            if(!zones){
                zones=Node("Landing zones",map.maximizedMapCanvas.transform,900,900);
                zones.gameObject.AddComponent<RectMask2D>();
                zones.SetSiblingIndex(surface.GetSiblingIndex()+1);
            }
            var pin=Node("Helicopter LZ",zones,16,16);
            var rim=Node("LZ point",pin,14,14);
            Box(rim,lit).raycastTarget=false;
            rim.localRotation=Quaternion.Euler(0,0,45);
            Tint(Node("Center",pin,3,3),lit);
            var text=At("LZ label",pin,18,-11,27,16);
            Tint(text,new Color(.018f,.064f,.061f,.83f));
            Write(text,"LZ",0,0,27,16,13,lit);
            pins.Add(pin);
            return pin;
        }
        // Track only flights created by map orders, including after leaving the HELI page.
        internal void PlotLandingZones(Flight flight){
            var list=flight.liftOrders;
            if(list.Count==0&&pinCount==0&&AirNetwork.pilots.Count==0)return;
            int used=0;
            if(AirNetwork.Client)foreach(var v in AirNetwork.pilots.Values)if(v.marker)Place(v.mark);
            for(int i=list.Count-1;i>=0;i--){
                var job=list[i];
                if(!job){list.RemoveAt(i);continue;}
                if(job.ownerSide!=side||!job.TryMarker(out var at))continue;
                Place(at);
            }
            void Place(GlobalPosition at){
                var pin=used<pins.Count?pins[used]:AddZone();
                if(used==0)zones.position=map.mapBackground.rectTransform.position;
                var tr=map.mapImage.transform;
                float scale=900f*tr.lossyScale.x/map.mapDimension;
                P pt=zones.InverseTransformPoint(tr.position+new Vector3((float)at.x*scale,(float)at.z*scale));
                pin.anchoredPosition=pt;
                if(used>=pinCount)pin.gameObject.SetActive(true);
                used++;
            }
            for(int i=used;i<pinCount;i++)pins[i].gameObject.SetActive(false);
            pinCount=used;
        }
    }
}
