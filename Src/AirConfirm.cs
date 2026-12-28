using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using P=UnityEngine.Vector2;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal sealed partial class ConsolePage {
        // DynamicMap populates the native spawn list from the local HQ.
        // Keep static capture destinations on the non-intercepting INF layer.
        // Never add enemy entries to the native selection or respawn lists.
        readonly Dictionary<Airbase,AirbaseMapIcon> attackFields=new Dictionary<Airbase,AirbaseMapIcon>(16);
        bool fieldsOpen;
        bool CanOrder(Airbase f)=>f&&f.center&&!f.disabled&&!f.AttachedAirbase&&
            f.SavedAirbase!=null&&f.SavedAirbase.Capturable&&f.CurrentHQ!=side;
        void PlaceFields(){
            bool armed=pending==Directive.Attack&&Any;
            if(!armed&&!fieldsOpen)return;
            if(armed&&!fieldsOpen){
                foreach(var f in FactionRegistry.airbaseLookup.Values){
                    if(!CanOrder(f)||attackFields.ContainsKey(f))continue;
                    var tile=Node("Capture",surface,26,26);
                    var image=Tint(tile,caution);
                    var icon=tile.gameObject.AddComponent<AirbaseMapIcon>();
                    icon.iconImage=image;
                    icon.SetIcon(f);
                    image.color=caution;image.raycastTarget=false;image.preserveAspect=true;
                    tile.localScale=V.one;
                    tile.SetSiblingIndex(focusMark.GetSiblingIndex());
                    attackFields.Add(f,icon);
                }
            }
            fieldsOpen=armed;
            foreach(var entry in attackFields){
                var icon=entry.Value;
                if(!icon)continue;
                var f=entry.Key;
                bool show=armed&&CanOrder(f);
                if(show){
                    var pos=Project(f.center.position.ToGlobalPosition());
                    show=Abs(pos.x)<=445&&Abs(pos.y)<=445;
                    if(show)icon.iconImage.rectTransform.anchoredPosition=pos;
                }
                if(icon.gameObject.activeSelf!=show)icon.gameObject.SetActive(show);
            }
        }
        readonly List<MapIcon> matches=new List<MapIcon>(12);
        Button prior,next,approve;
        int candidate,lastSpace=-1;
        bool lastParked,lastSplit,lastCall;
        float nextCheck;
        void Choices(){
            float y=compact?674:477;
            prior=Command("<",compact?7:10,y,compact?42:62,()=>Cycle(-1));
            next=Command(">",compact?159:378,y,compact?42:62,()=>Cycle(1));
            approve=Command("CONFIRM",compact?54:82,y,compact?100:286,Accept);
            Decide(false);
        }
        void Decide(bool choose){
            bool cycle=choose&&matches.Count>1;
            prior.gameObject.SetActive(cycle);next.gameObject.SetActive(cycle);approve.gameObject.SetActive(choose);
            for(int i=1;i<orders.Length;i++)orders[i].gameObject.SetActive(!choose);
            if(!choose){candidate=0;matches.Clear();}
        }
        static string DisplayName(MapIcon m){
            if(m is UnitMapIcon u&&u.unit&&u.unit.definition)return u.unit.definition.code;
            if(m is AirbaseMapIcon f&&f.airbase&&f.airbase.SavedAirbase!=null)return f.airbase.SavedAirbase.DisplayName;
            return "Lost contact";
        }
        void Available(GroundVehicle van,bool force){
            nextCheck=Time.unscaledTime+.26f;
            int seats=Truck.OpenSeats(van);
            bool call=false;
            foreach(var team in chosen)if(team.BoardingPoint(van,out _,out var distant)&&distant){call=true;break;}
            bool split=false;int left=seats;
            if(left>0)foreach(var s in visible)if(chosen.Contains(s)){
                int n=s.Booking(left);
                if(n>0&&n<s.LiveSeats())split=true;
                left-=n;
            }
            bool stopped=Truck.Still(van);
            if(!force&&lastCall==call&&lastParked==stopped&&lastSpace==seats&&lastSplit==split)return;
            lastCall=call;lastParked=stopped;lastSpace=seats;lastSplit=split;
            string meter=matches.Count==1?"":(candidate+1)+"/"+matches.Count+"  ";
            string family=MotorLayout.Family(van.definition.jsonKey);
            string code=van.definition.code;
            if(!string.IsNullOrEmpty(code)&&family!=code&&code.Length+family.Length<=13&&
               (!split||family.Length+code.Length<=9)&&!compact)family+=" "+code;
            string available=!stopped?"Stop first":seats==0?"Full":seats+" free"+(split?" · Split":"");
            Show(meter+(call&&stopped&&seats>0?"CALL ":"")+family+(compact?"\n":"  ")+available,!stopped||seats==0||split);
        }
        void Available(Aircraft plane,bool force){
            nextCheck=Time.unscaledTime+.26f;
            int free=AirCargo.OpenAirSeats(plane,out bool stopped);
            int left=free;bool split=false;
            foreach(var s in visible)if(left>0&&chosen.Contains(s)){
                int n=s.Booking(left);
                if(n>0&&n<s.LiveSeats())split=true;
                left-=n;
            }
            if(!force&&lastSpace==free&&lastParked==stopped&&lastSplit==split)return;
            lastSpace=free;lastParked=stopped;lastSplit=split;
            string meter=matches.Count==1?"":(candidate+1)+"/"+matches.Count+"  ";
            string available=!stopped?"Land first":free==0?"No seats":free+" free"+(split?" · Split":"");
            Show(meter+plane.definition.code+(compact?"\n":"  ")+available,!stopped||free==0||split);
        }
        void Cycle(int direction){
            if(matches.Count==0)return;
            candidate=(candidate+matches.Count+direction)%matches.Count;
            var which=matches[candidate];
            string meter=matches.Count==1?"":(candidate+1)+"/"+matches.Count+"  ";
            if(!which||!which.isActiveAndEnabled){Cancel();Show("Contact lost",true);return;}
            string vehicle=DisplayName(which);
            if(pending==Directive.Pickup&&which is UnitMapIcon flight&&flight.unit is Aircraft air){
                Available(air,true);return;
            }
            if(pending==Directive.Embark&&which is UnitMapIcon icon&&icon.unit is GroundVehicle van){
                if(!Truck.CanOffer(van)){Cancel();Show("Carrier unavailable",true);return;}
                Available(van,true);
                return;
            }
            if((pending==Directive.Attack||pending==Directive.Fire)&&which is UnitMapIcon&&Any){
                var fix=World(which.iconImage.transform.position);
                float range=float.PositiveInfinity;
                foreach(var g in chosen)range=Min(range,Person.Flat(Where(g)-fix).magnitude);
                foreach(var v in vehicles)if(v)range=Min(range,Person.Flat(v.GlobalPosition()-fix).magnitude);
                if(!float.IsInfinity(range))vehicle+=(compact?"\n":"   ")+RoundToInt(range)+" m";
            }
            Show(meter+vehicle);
        }
        internal void ShowCandidate(){
            bool has=matches.Count>0;var icon=has?matches[candidate]:null;
            if(has&&(!icon||!icon.isActiveAndEnabled||!icon.iconImage||!icon.iconImage.enabled||
                icon is UnitMapIcon unit&&!Selectable(unit)||icon is AirbaseMapIcon site&&!CanOrder(site.airbase))){
                Cancel();Show("Contact lost",true);has=false;
            }
            if(has&&pending==Directive.Pickup&&Time.unscaledTime>=nextCheck&&
                icon is UnitMapIcon m&&m.unit is Aircraft a)Available(a,false);
            if(has&&pending==Directive.Embark&&Time.unscaledTime>=nextCheck&&icon is UnitMapIcon marker){
                if(marker.unit is GroundVehicle v&&Truck.CanOffer(v)&&v.NetworkHQ==side)Available(v,false);
                else{Cancel();Show("Carrier unavailable",true);has=false;}
            }
            if(has)focusMark.position=icon.iconImage.transform.position;
            if(has!=focusMark.gameObject.activeSelf)focusMark.gameObject.SetActive(has);
        }
        internal void Arm(Directive what){
            if(airPage){LiftAction((int)what);return;}
            if(!Visible||!Any)return;
            if(vehicles.Count!=0&&(what==Directive.Embark||what==Directive.Pickup))return;
            if(pending==what){Cancel();return;}
            if(what==Directive.Embark&&Riding()){
                if(AirNetwork.Client){Issue(new Goal{task=what});return;}
                int unloaded=0;
                foreach(var g in chosen)if(g.truck!=null&&g.truck.Command(g,new Goal{task=Directive.Embark}))unloaded++;
                Cancel();Show(unloaded>0?"Unloading when stopped":"No team aboard",unloaded==0);
                return;
            }
            pending=what;noticeUntil=0;
            if(what==Directive.Hold)Issue(new Goal{task=Directive.Hold});
            else Refresh();
        }
        internal void Click(P pixel,bool additive){
            if(!Visible||!RectTransformUtility.RectangleContainsScreenPoint(surface,pixel))return;
            if(airPage&&ClickLift(pixel))return;
            if(pending==Directive.None){PickAt(pixel,additive);return;}
            Decide(false);
            if(pending==Directive.Move||pending==Directive.Defend){
                var at=World(pixel).ToLocalPosition();
                at.y=Datum.LocalSeaY+12000;
                if(!Transport.Support(at,12200,out var hit,out _)||hit.y<=WaterManager.GetPositionOnWater(hit).y+.035f){
                    Show("Select dry ground",true);return;
                }
                Issue(new Goal{task=pending,marker=hit.ToGlobalPosition(),fixedPoint=true});return;
            }
            float radius=19*surface.lossyScale.x;
            foreach(var icon in map.mapIcons){
                if(!(icon is UnitMapIcon mark)||!mark||!mark.iconImage||((P)mark.iconImage.transform.position-pixel).sqrMagnitude>radius*radius||!Selectable(mark))continue;
                matches.Add(mark);
            }
            if(pending==Directive.Attack)foreach(var pair in attackFields){
                var icon=pair.Value;
                if(!icon||!icon.isActiveAndEnabled||!icon.iconImage||!icon.iconImage.enabled||!CanOrder(pair.Key))continue;
                if(((P)icon.iconImage.transform.position-pixel).sqrMagnitude<=radius*radius)matches.Add(icon);
            }
            if(matches.Count==0){Show(pending==Directive.Attack||pending==Directive.Fire?"No hostile contact here":"No friendly transport here",true);return;}
            if(matches.Count==1&&pending!=Directive.Embark&&!(matches[0] is AirbaseMapIcon)){Accept();return;}
            matches.Sort((a,b)=>(((P)a.iconImage.transform.position-pixel).sqrMagnitude).CompareTo(((P)b.iconImage.transform.position-pixel).sqrMagnitude));
            Decide(true);Cycle(0);
        }
        bool Selectable(UnitMapIcon icon){
            if(!Shown(icon))return false;
            if(airPage)return icon.unit is Aircraft helo&&AirCargo.FriendlyPilot(helo,side);
            var u=icon.unit;
            if(pending==Directive.Attack||pending==Directive.Fire)return Hostile(u);
            if(u.NetworkHQ!=side)return false;
            if(pending==Directive.Pickup)return u is Aircraft a&&AirCargo.PassengerAircraft(a);
            return pending==Directive.Embark&&u is GroundVehicle g&&Truck.CanOffer(g);
        }
        internal void Accept(){
            if(matches.Count==0||!Visible)return;
            var m=matches[candidate];Decide(false);
            if(!m||!m.isActiveAndEnabled){Show("Contact lost",true);return;}
            if(m is UnitMapIcon icon&&Selectable(icon)){
                if(airPage){PickPilot(icon.unit as Aircraft);return;}
                // Use exactly the last displayed fix. No current enemy position
                // is consulted when the player clicks a stale track.
                bool here=pending==Directive.Fire||pending==Directive.Attack&&Goal.FireFromHere(side,icon.unit);
                Issue(new Goal{task=here?Directive.Attack:pending,fixedPoint=!here,priority=here,directFire=pending==Directive.Fire,target=icon.unit,marker=World(icon.iconImage.transform.position)});
            }else if(m is AirbaseMapIcon airport&&CanOrder(airport.airbase)&&pending==Directive.Attack){
                Issue(new Goal{task=pending,field=airport.airbase,marker=airport.airbase.center.position.ToGlobalPosition()});
            }else Show("Contact unavailable",true);
        }
        internal void Issue(Goal point){
            int accepted=0,total=0;
            bool unavailable=false,footFinish=false;
            if(!Visible||!Flight.action||!GameManager.GetLocalHQ(out var hq)||hq!=side)return;
            if(AirNetwork.Client){
                bool sent=AirNetwork.Issue(point,chosen,vehicles);
                Cancel();Show(sent?"Order sent":"Check selection and connection",!sent);return;
            }
            if(point.task==Directive.Move||point.task==Directive.Attack||point.task==Directive.Defend){
                foreach(var s in chosen){
                    if(s.truck==null)continue;
                    if(point.priority)continue;
                    foreach(var peer in s.truck.row){
                        if(peer==null||peer==s||!Alive(peer)||chosen.Contains(peer))continue;
                        Cancel();Show("Select all riders to drive",true);return;
                    }
                }
            }
            foreach(var s in visible){
                if(s.faction!=side||!chosen.Contains(s)||!Alive(s))continue;
                total++;
                if(point.priority){
                    Aggregate(s,out var field,out _,out _,out _,out _,out _);
                    if(s.truck!=null||field==0)continue;
                }
                if(point.task==Directive.Pickup){
                    if(point.target is Aircraft plane&&AirCargo.Collect(s,plane))accepted++;
                }else if(point.task==Directive.Embark){
                    if(point.target is GroundVehicle v&&s.ArrangeRide(v))accepted++;
                
                }else if(s.Task(point)){
                    accepted++;
                    if(s.truck!=null&&s.truck.Trip&&s.truck.roadEnd)footFinish=true;
                }else if(s.truck!=null&&s.truck.routeRejected)unavailable=true;
            }
            int drivers=0;
            if(point.task!=Directive.Pickup&&point.task!=Directive.Embark){
                foreach(var car in vehicles){
                    total++;
                    if(Flight.action.DirectVehicle(car,side,point,drivers)){accepted++;drivers++;}
                    else if(!point.priority)unavailable=true;
                }
            }
            pending=Directive.None;scanAt=0;
            if(point.priority)Show(accepted>0?"FOCUS FIRE   "+accepted+" / "+total:"No firing unit available",accepted<total);
            else if(accepted==0&&unavailable)Show("No safe road approach",true);
            else if(accepted>0&&footFinish)Show("Drop-off · Continue on foot",accepted<total);
            else if(accepted>0)Show(point.task.ToString().ToUpperInvariant()+"    "+accepted+" / "+total+(vehicles.Count==0?" TEAMS":" UNITS"),accepted<total);
            else Show(point.task==Directive.Embark?"Check ramp, seats and range":point.task==Directive.Pickup?"Check landing, bay and space":"No team available",true);
        }
    }
}
