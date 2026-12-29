using System.Collections.Generic;
using NuclearOption.Networking;
using TMPro;
using UnityEngine;
using P=UnityEngine.Vector2;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal static partial class AirNetwork {
        internal sealed partial class Peer {
            internal uint lastMedical,medicalEpoch;
        }
    }
    internal static partial class FieldMedical {
        enum Notice:byte { Pickup,Stable,Delivered,Winch }
        sealed class Radio {
            internal float again,until;
            internal uint revision;
            internal Notice kind;
            internal int team,total;
        }
        static uint revision;
        static readonly Dictionary<FactionHQ,Radio> reports=new Dictionary<FactionHQ,Radio>(2);
        static void ClearCalls(){reports.Clear();revision=0;ClearTone();}
        internal static string Status(Team team,string otherwise){
            int down=0,stable=0,inTransit=0;
            bool busy=false;
            foreach(var p in team.members){
                if(p==null||p.state==State.Gone)continue;
                if(!Wounded(p)){busy|=Busy(p);continue;}
                down++;
                if(Stable(p))stable++;
                if(p.on||p.state==State.Road||(p.medical&Triage.Sling)!=0)inTransit++;
            }
            if(down==0)return busy?"Giving aid":otherwise;
            if(inTransit==down)return down+" WIA aboard";
            return stable==down?down+" WIA stable":(down-stable)+" urgent · "+stable+" stable";
        }
        static void Call(Person p,Notice kind,float now){
            var g=p.team;var side=g.faction;
            if(!side)return;
            if(!reports.TryGetValue(side,out var radio))reports.Add(side,radio=new Radio());
            if(now<radio.again&&kind!=Notice.Delivered&&kind!=Notice.Winch)return;
            if(radio.until>Time.unscaledTime+1.45f&&kind==radio.kind)return;
            int total=0;
            foreach(var q in g.members)if(q!=null&&q.state!=State.Gone&&Wounded(q))total++;
            radio.team=g.MapKey;radio.total=total;radio.kind=kind;
            radio.until=Time.unscaledTime+3.2f;radio.again=now+7.25f;radio.revision=++revision;
            if(GameManager.GetLocalHQ(out var local)&&side==local)Say(kind,radio.team,total);
        }
        static void Say(Notice kind,int team,int n){
            if(!AircraftActionsReport.i)return;
            string text=kind==Notice.Pickup?n+" wounded · pickup requested":
                        kind==Notice.Stable?"Casualty stabilized":kind==Notice.Winch?
                        "Basket secured · land at friendly base":"Received at aid station";
            AircraftActionsReport.i.ReportText("CASEVAC  "+Team.TeamName(team)+"   /   "+text,3.6f);
            if(kind==Notice.Pickup)RadioTone();
        }
        internal static void Frame(AirNetwork.Peer peer,Player player,float now){
            if(reports.Count==0||!peer.side||!reports.TryGetValue(peer.side,out var radio)||now>radio.until||
               peer.medicalEpoch==peer.epoch&&peer.lastMedical==radio.revision)return;
            peer.lastMedical=radio.revision;peer.medicalEpoch=peer.epoch;
            var m=peer.reply.Begin(peer.epoch);
            m.B((int)radio.kind);m.U((uint)radio.team);m.B(radio.total);
            m.Post(peer.connection,AirNetwork.Kind.Medical);
        }
        internal static void Receive(ref AirNetwork.Input p){
            var kind=(Notice)p.B();int key=(int)p.U(),n=p.B();
            if(!AirNetwork.CanSend||!p.Done||key<3||n>4||kind>Notice.Winch)return;
            Say(kind,key,n);
        }
    }
    internal sealed partial class ConsolePage {
        sealed class MedicalPin {
            internal RectTransform sign;
            internal TMP_Text caption;
            internal P anchor;
            internal int total,prior,previous;
            internal bool urgent;
            internal readonly List<Team> groups=new List<Team>(2);
        }
        readonly List<MedicalPin> medPins=new List<MedicalPin>(4);
        int usedPins;
        MedicalPin NewMedicalPin(){
            var r=Node("CASEVAC",surface,62,19);
            Tint(r,new Color(.047f,.11f,.094f,.92f));
            var pin=new MedicalPin{sign=r,caption=Write(r,"",0,0,62,19,13.5f,lit)};
            medPins.Add(pin);
            return pin;
        }
        // 64 × 21 cells with a one-cell border around the clamped map.
        // A cell normally holds one anchor. Keep its predecessor for
        // subpixel values whose float difference rounds up to 64 or 21.
        const int medStride=16;
        readonly int[] medCells=new int[medStride*44];
        static int MedicalCell(P a)=>1+medStride+(int)((a.x+416d)/64d)+medStride*(int)((a.y+440d)/21d);
        int FirstMedicalPin(P anchor,int cell,int count){
            int best=count;
            for(int row=cell-medStride;row<=cell+medStride;row+=medStride){
                for(int k=row-1;k<=row+1;k++){
                    for(int entry=medCells[k];entry>0;entry=medPins[entry-1].previous){
                        int index=entry-1;
                        if(index>=best)continue;
                        P delta=medPins[index].anchor-anchor;
                        // Preserve team order when multiple pins overlap.
                        if(Abs(delta.x)<64&&Abs(delta.y)<21)best=index;
                    }
                }
            }
            return best;
        }
        void PositionCasualties(){
            int count=0;
            if(usedPins>0)System.Array.Clear(medCells,0,medCells.Length);
            foreach(var g in visible){
                if(g.faction!=side)continue;
                foreach(var p in g.members){
                    if(!FieldMedical.Wounded(p)||p.state!=State.Field||p.on||p.van!=null||
                       (p.medical&Triage.Sling)!=0)continue;
                    P point=Project(p.boots);
                    if(!(Abs(point.x)<=447&&Abs(point.y)<=447))continue;
                    P anchor=new P(Clamp(point.x,-416,416),Clamp(point.y+25,-440,440));
                    int cell=MedicalCell(anchor);
                    int k=FirstMedicalPin(anchor,cell,count);
                    if(k==count){
                        var marker=k==medPins.Count?NewMedicalPin():medPins[k];
                        marker.previous=medCells[cell];medCells[cell]=k+1;
                        marker.anchor=anchor;marker.sign.anchoredPosition=anchor;
                        marker.total=0;marker.urgent=false;
                        marker.groups.Clear();
                        if(!marker.sign.gameObject.activeSelf)marker.sign.gameObject.SetActive(true);
                        count++;
                    }
                    var item=medPins[k];
                    if(item.groups.Count==0||item.groups[item.groups.Count-1]!=g)item.groups.Add(g);
                    item.total++;item.urgent|=!FieldMedical.Stable(p);
                }
            }
            for(int j=0;j<count;j++){
                var pin=medPins[j];
                int value=pin.urgent?-pin.total:pin.total;
                if(pin.prior==value)continue;
                pin.caption.text=(pin.urgent?"! ":"+ ")+pin.total+" MED";
                pin.caption.color=pin.urgent?caution:lit;
                pin.prior=value;
            }
            for(int j=count;j<usedPins;j++){medPins[j].sign.gameObject.SetActive(false);medPins[j].groups.Clear();}
            usedPins=count;
        }
        bool PickCasualties(P pt,bool add){
            for(int i=0;i<usedPins;i++){
                var pin=medPins[i];
                var d=pt-pin.sign.anchoredPosition;
                if(Abs(d.x)>31||Abs(d.y)>9.5f||pin.groups.Count==0)continue;
                if(Time.unscaledTime<cycleAt&&(cycleFrom-pt).sqrMagnitude<21*21)hitIndex=(hitIndex+1)%pin.groups.Count;
                else hitIndex=0;
                cycleAt=Time.unscaledTime+2.6f;cycleFrom=pt;
                var group=pin.groups[hitIndex];
                if(group?.faction!=side||!visible.Contains(group))return false;
                Pick(group,add);
                Show("CASEVAC "+group.Callsign+"   "+FieldMedical.Status(group,"Clear")+
                    (pin.groups.Count>1?"   CLICK TO CYCLE":""));
                return true;
            }
            return false;
        }
        // A label is deliberately offset from the infantry dot. Resolve a
        // direct pickup click back to the patient before choosing a clearing.
        // The usual slope, rotor and traffic survey still owns acceptance.
        bool MedicalPad(P pixel,out Vector3 at){
            at=default;
            if(!airPage||!flyer||(airPick!=1&&airPick!=2))return false;
            var pt=(P)surface.InverseTransformPoint(pixel);
            for(int i=0;i<usedPins;i++){
                var pin=medPins[i];
                var d=pt-pin.sign.anchoredPosition;
                if(Abs(d.x)>31||Abs(d.y)>9.5f)continue;
                Team team=null;
                foreach(var g in pin.groups){
                    if(g.faction!=side||!FieldMedical.ForPickup(g))continue;
                    if(team==null)team=g;
                    if(chosen.Contains(g)){team=g;break;}
                }
                if(team==null)continue;
                foreach(var p in team.members){
                    if(!FieldMedical.Wounded(p)||p.state!=State.Field||p.on||p.van!=null||
                       (p.medical&Triage.Sling)!=0)continue;
                    Vector3 near=Person.Flat(flyer.transform.position-p.point);
                    if(near.sqrMagnitude<.01f)near=Vector3.forward;
                    at=p.point+near.normalized*(Cabin.Find(flyer)==Cabin.Tarantula?32:26);
                    return true;
                }
            }
            return false;
        }
    }
}
