using System;
using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using V=UnityEngine.Vector3;
using P=UnityEngine.Vector2;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal sealed partial class ConsolePage {
        sealed class Mark {
            internal RectTransform rect;
            internal TMP_Text tag;
            internal Image rim;
            internal P at;
            internal int labels,key;
            internal bool chosen;
        }
        internal RectTransform surface;
        readonly List<Mark> marks=new List<Mark>(96);
        readonly List<P> positions=new List<P>(96);
        readonly List<int> cluster=new List<int>(96);
        readonly List<Team> deck=new List<Team>(96);
        RectTransform destination,routeLine,focusMark;
        int markCount;
        float cycleAt;
        P cycleFrom;
        int hitIndex;
        static readonly Color cyan=new Color32(112,221,255,255);
        internal void AddSurface(){
            surface=Node("Infantry orders",map.maximizedMapCanvas.transform,900,900);
            surface.gameObject.SetActive(false);
            Tint(surface,new Color(0,0,0,0),true);
            gestures=surface.gameObject.AddComponent<MapInput>();gestures.page=this;
            surface.gameObject.AddComponent<RectMask2D>();
            routeLine=Node("Course",surface,1.3f,0);
            Tint(routeLine,new Color(.55f,1,.63f,.65f));
            destination=Node("Destination",surface,15,15);
            var edge=Box(destination,lit);edge.raycastTarget=false;
            destination.localRotation=Quaternion.Euler(0,0,45);
            focusMark=Node("Choice",surface,32,32);
            Box(focusMark,caution).raycastTarget=false;
            AddSelection();
        }
        P Project(GlobalPosition at){
            var tr=map.mapImage.transform;
            float s=900f*tr.lossyScale.x/map.mapDimension;
            return surface.InverseTransformPoint(tr.position+new V((float)at.x*s,(float)at.z*s));
        }
        GlobalPosition World(P xy){
            var tr=map.mapImage.transform;
            P delta=(xy-(P)tr.position)*map.mapDimension/(900*tr.lossyScale.x);
            return new GlobalPosition(delta.x,0,delta.y);
        }
        static GlobalPosition Where(Team team){
            int n=0;V total=V.zero;GlobalPosition at=default;
            foreach(var s in team.members){
                if(s==null||s.state==State.Gone||s.on||!s.rig.Root)continue;
                var p=s.rig.Root.position.ToGlobalPosition();
                if(n++==0)at=p;
                total+=p-at;
            }
            if(n>0)return at+total/n;
            var ship=team.Carrier;
            if(!ship)return team.center;
            if(ship.plane)return ship.plane.transform.position.ToGlobalPosition();
            return ship.shore&&ship.shore.ship?ship.shore.ship.GlobalPosition():team.center;
        }
        Mark AddMark(){
            // Keep the contrast fill inside the stock rounded frame. A full
            // size quad shows through the sprite's transparent outer padding.
            var m=new Mark{rect=Node("Section",surface,28,17)};
            Tint(m.rect,new Color(.014f,.046f,.055f,.9f));
            m.rim=Box(Node("Frame",m.rect,34,23),cyan);m.rim.raycastTarget=false;
            m.tag=Write(m.rim.rectTransform,"",0,0,34,23,15,cyan);
            marks.Add(m);lastKeys.Add(0);return m;
        }
        void PlaceSymbols(){
            surface.position=map.mapBackground.rectTransform.position;
            int count=0,lead=-1;
            cluster.Clear();positions.Clear();
            for(int i=0;i<visible.Count;i++){
                var team=visible[i];P pt=Project(Where(team));positions.Add(pt);
                bool select=chosen.Contains(team);
                if(select&&lead<0)lead=i;
                if(Abs(pt.x)>447||Abs(pt.y)>447){cluster.Add(-1);continue;}
                int j;
                for(j=0;j<count;j++){
                    P d=pt-marks[j].at;
                    if(Abs(d.x)<36&&Abs(d.y)<25)break;
                }
                cluster.Add(j);
                if(j==count){
                    var pin=count==marks.Count?AddMark():marks[count];
                    pin.at=pt;pin.labels=0;pin.key=team.MapKey;pin.chosen=false;
                    count++;
                }
                marks[j].labels++;marks[j].chosen|=select;
            }
            for(int j=count;j<markCount;j++)marks[j].rect.gameObject.SetActive(false);
            for(int j=0;j<count;j++){
                var m=marks[j];
                if(j>=markCount)m.rect.gameObject.SetActive(true);
                m.rect.anchoredPosition=new P(Clamp(m.at.x,-432,432),Clamp(m.at.y,-437,437));
                int code=m.labels>1?-m.labels:m.key;
                if(lastKeys[j]!=code){
                    m.tag.text=m.labels>1?"+"+m.labels:Team.TeamName(m.key);lastKeys[j]=code;
                }
                m.rim.color=m.tag.color=m.chosen?lit:cyan;
            }
            markCount=count;
            bool draw=false;
            if(airPage)draw=FlightLine();
            else if(lead>=0){
                var g=visible[lead];
                Goal plan=g.assigned?g.landing:g.goal;
                if(g.assigned||g.order==Instruction.Advance||g.recall){
                    if(g.recall||plan.fixedPoint||plan.field){
                        P end=Project(g.recall?g.recall.plane.transform.position.ToGlobalPosition():plan.At.ToGlobalPosition());
                        destination.anchoredPosition=end;
                        var d=end-positions[lead];
                        routeLine.anchoredPosition=positions[lead]+d*.5f;
                        routeLine.sizeDelta=new P(1.4f,d.magnitude);
                        routeLine.localRotation=Quaternion.Euler(0,0,Atan2(d.y,d.x)*Rad2Deg-90);
                        draw=true;
                    }
                }
            }
            if(!airPage&&!draw&&vehicles.Count!=0){
                // The same single lead route used for squads. Never attach a
                // line to a hidden enemy transform or an unconfirmed click.
                foreach(var car in vehicles){
                    if(!AirNetwork.RoadEnd(Flight.action,car,out var road))continue;
                    P start=Project(car.GlobalPosition()),end=Project(road);
                    var d=end-start;
                    destination.anchoredPosition=end;
                    routeLine.anchoredPosition=start+d*.5f;
                    routeLine.sizeDelta=new P(1.4f,d.magnitude);
                    routeLine.localRotation=Quaternion.Euler(0,0,Atan2(d.y,d.x)*Rad2Deg-90);
                    draw=true;break;
                }
            }
            if(draw!=destination.gameObject.activeSelf){
                routeLine.gameObject.SetActive(draw);destination.gameObject.SetActive(draw);
            }
            PlaceFields();
            PositionCasualties();
            PositionContacts();
            ShowCandidate();
        }
        readonly List<int> lastKeys=new List<int>(96);
        void PickAt(P pixel,bool add){
            var pt=(P)surface.InverseTransformPoint(pixel);
            if(!airPage&&PickCasualties(pt,add))return;
            int id=-1;float best=1.42f;
            for(int i=0;i<markCount;i++){
                var d=pt-marks[i].rect.anchoredPosition;
                float cost=d.x*d.x/441+d.y*d.y/289;
                if(cost>=best)continue;
                best=cost;id=i;
            }
            if(PickContact(pixel,pt,add,id<0?float.MaxValue:(pt-marks[id].rect.anchoredPosition).sqrMagnitude))return;
            if(id<0){Show("Select a friendly unit",true);return;}
            deck.Clear();
            for(int k=0;k<cluster.Count&&k<visible.Count;k++)if(cluster[k]==id)deck.Add(visible[k]);
            if(deck.Count==0)return;
            if(Time.unscaledTime<cycleAt&&(cycleFrom-pt).sqrMagnitude<21*21)hitIndex=(hitIndex+1)%deck.Count;
            else hitIndex=0;
            cycleAt=Time.unscaledTime+2.6f;cycleFrom=pt;
            Pick(deck[hitIndex],add);
            if(deck.Count>1)Show("TEAM "+deck[hitIndex].Callsign+"   "+(hitIndex+1)+" OF "+deck.Count+"   CLICK TO CYCLE");
        }
    }
}
