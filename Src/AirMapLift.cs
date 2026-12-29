using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal sealed partial class Deck {
        internal bool mapBoarding;
        internal void ExpiredBoarding(Person p){
            if(mapBoarding&&p.state==State.Field&&p.ride==this&&p.team.recall==this&&
               p.team.order==Instruction.Recall&&plane&&plane.TryGetComponent<SortiePilot>(out var job))
                job.ExpiredSeat(p);
        }
    }
    internal static partial class AirCargo {
        internal static bool FriendlyPilot(Aircraft a,FactionHQ owner){
            if(AirNetwork.Client)return Ready&&a&&a.rb&&owner&&a.NetworkHQ==owner&&!a.disabled&&a.Player==null&&AirNetwork.pilots.ContainsKey(a.NetId);
            if(!Ready||!owner||!a||!a.IsServer||!a.rb||a.disabled||a.Player!=null||
               a.NetworkHQ!=owner||a.pilots==null||a.pilots.Length==0)return false;
            Pilot p=a.pilots[0];
            return p&&!p.dead&&p.AIHeloCombatState!=null&&p.AIHeloTakeoffState!=null&&
                p.currentState!=null&&p.currentState!=p.parkedState;
        }
        internal static bool LiftCapable(Aircraft a){
            if(!a)return false;
            var cabin=Cabin.Find(a);
            if(cabin==Cabin.Ibis||cabin==Cabin.Tarantula)return BayOf(a)||FreeBay(a,cabin);
            return a.TryGetComponent<Transport>(out var owl)&&owl.squad&&owl.squad.live;
        }
        internal static Deck LiftDeck(Aircraft a){
            if(!a)return null;
            if(a.TryGetComponent<Transport>(out var owl)&&owl.squad)return owl.squad;
            var bay=BayOf(a);
            return bay&&Deck.Find(bay,out var d)?d:null;
        }
        internal static int FreightCount(UnitCargo bay){
            if(!bay)return 0;
            int n=0;
            var items=physical(bay);
            for(int j=0;j<items.Count;j++)if(items[j]&&Get(items[j].GetDefinition())==null)n++;
            return n;
        }
        internal static int AirRoom(Aircraft a,Deck d){
            if(d)return d.owl?d.OpenBench():d.PickupRoom;
            var c=Cabin.Find(a);
            return c?.Limit??0;
        }
    }
    // Only map-tasked helicopters own this coroutine. Unassigned AI retain
    // their native pilot and loadout, including empty helicopter spawns.
    internal sealed partial class SortiePilot {
        internal bool mapOrder,collectingFlight,waitingAtLZ,automatic,hasNext;
        internal bool MapFlying=>mapOrder&&driving;
        internal FactionHQ ownerSide;
        internal DropMark nextMark;
        UnitCargo freightBay;
        bool releasing,readyForBoard,boarded;
        float rampCheck;
        int pickupCount;
        Deck seats=>owl?owl.squad:deck;
        internal bool CanLoad=>mapOrder&&collectingFlight&&waitingAtLZ&&readyForBoard&&!releasing&&AtRest&&(!owl||owl.ReadyToLoad);
        bool PilotOK=>Live&&pilot&&!pilot.dead&&air.pilots!=null&&air.pilots.Length!=0&&air.pilots[0]==pilot;
        internal static bool Route(Aircraft a,FactionHQ side,GlobalPosition point,bool pickup,bool automatic,out string note,HashSet<Team> selected=null){
            note="Choose a friendly AI transport";
            if(!AirCargo.FriendlyPilot(a,side)||!AirCargo.LiftCapable(a))return false;
            if(a.GetComponent<AirEscort>()){note="Release escort first";return false;}
            var existing=a.GetComponent<SortiePilot>();
            if(existing&&(!existing.mapOrder||existing.releasing||!existing.collectingFlight||pickup)){
                note="Flight busy · release first";return false;
            }
            var d=AirCargo.LiftDeck(a);
            if(!existing&&(d&&(d.Receiving||d.queued!=0||d.inTransit!=0||d.returning||d.PassengerBlocked||d.owl&&d.owl.active)||
               AirCargo.BayOf(a) is UnitCargo b&&b&&AirCargo.Occupied(b))){
                note="Wait for the ramp to clear";return false;
            }
            if(pickup&&AirCargo.AirRoom(a,d)<=0){note="Cabin full · use DROP first";return false;}
            if(!pickup&&!existing&&(!d||d.aboard<=0)){note="No passengers aboard";return false;}
            if(!ZoneSurvey.MapPlan(a,point,out var zone)){
                note="No clear LZ near that point";return false;
            }
            var offset=Person.Flat(point-zone.at).magnitude;
            note=offset>1.5f?"Safe LZ · "+RoundToInt(offset)+" m offset":pickup?"Pickup LZ set":"Drop LZ set";
            if(existing){
                existing.ResetTimer();existing.captureField=null;existing.hasNext=true;existing.nextMark=zone;
                note="Next · "+note;return true;
            }
            var job=a.gameObject.AddComponent<SortiePilot>();
            job.air=a;job.ownerSide=side;job.pilot=a.pilots[0];
            job.mapOrder=true;job.automatic=automatic;job.collectingFlight=pickup;
            job.phase="Routing";job.mark=zone;
            if(Flight.action)Flight.action.liftOrders.Add(job);
            job.StartCoroutine(job.MapFlight(selected));
            return true;
        }
        internal void ReleaseFlight(){
            if(!mapOrder)return;
            PassengerSeats.Clear(air);
            EndCalls();ResetTimer();releasing=true;hasNext=false;
        }
        void CabinUpdate(){
            if(!deck&&!owl){
                var d=AirCargo.LiftDeck(air);
                if(d&&d.owl)owl=d.owl;else deck=d;
            }
            if(!freightBay&&!owl)freightBay=AirCargo.BayOf(air);
            if(seats)seats.mapBoarding=collectingFlight;
        }
        void FreeArrival(){
            PassengerSeats.Clear(air);
            waitingAid=null;
            EndCalls();
            ApproachHold(false);pitch.Restore();roll.Restore();
            survey?.Clear();
            if(seats)seats.mapBoarding=false;
            close=descending=unloading=waitingAtLZ=readyForBoard=false;
            entry=clearSince=-1;finalPower=0;driving=false;
        }
        // Restrict automatic collection to nearby uncommitted friendly teams.
        // No reserve slots or temporary passengers are created en route.
        float PickupDistance(Team g){
            if(g.faction!=ownerSide||g.inbound!=null||g.recall||g.truck!=null||
               g.order==Instruction.Ride||g.order==Instruction.Recall)return float.PositiveInfinity;
            float nearest=float.PositiveInfinity;
            foreach(var p in g.members){
                if(p==null||p.state==State.Gone)continue;
                if(p.on||p.ride||p.van!=null||!p.body||p.body.disabled||p.state!=State.Field)return float.PositiveInfinity;
                V diff=p.boots-survey.site;
                if(Abs(diff.y)>(survey.elevated?1.6f:15f)||diff.sqrMagnitude>125*125)return float.PositiveInfinity;
                nearest=Min(nearest,diff.sqrMagnitude);
            }
            return nearest;
        }
        void Gather(){
            var f=Flight.action;if(!f)return;
            // Insertion order by distance once per arrival. Collect can add
            // a remnant to groups, so finish taking the snapshot first.
            var near=new List<(Team group,float sq)>(8);
            foreach(var g in f.groups){
                if(CalledElsewhere(g))continue;
                float sq=PickupDistance(g);
                if(sq>100*100)continue;
                near.Add((g,sq-(g.rendezvous==this?11000:0)-(FieldMedical.ForPickup(g)?22000:0)));
            }
            near.Sort((x,y)=>x.sq.CompareTo(y.sq));
            foreach(var x in near){
                if(AirCargo.AirRoom(air,seats)<=PassengerSeats.Held(air))break;
                if(WaitForAid(x.group))continue;
                if(AirCargo.Collect(x.group,air))CabinUpdate();
            }
        }
        internal int BoardSelected(HashSet<Team> chosen){
            if(!CanLoad||!PilotOK||!air.IsLanded())return 0;
            InviteWalkers();
            int booked=0;
            foreach(var g in chosen){
                if(g.faction!=ownerSide||g.inbound!=null||g.truck!=null||g.recall)continue;
                if(AirCargo.Collect(g,air)){CabinUpdate();booked++;}
            }
            if(booked>0){incomplete=false;retried=false;ResetTimer();}
            return booked;
        }
        bool RampBusy=>Busy||seats&&seats.Receiving||PassengerSeats.Exchanging(air)||freightBay&&AirCargo.Occupied(freightBay);
        bool AtRest=>air.IsLanded()&&air.radarAlt<1.25f&&air.transform.up.y>.981f&&air.rb.linearVelocity.sqrMagnitude<1.0f;
        // A normal cargo release waits for the doors and accounts for the
        // payload's weight. Never clear the bay or deploy a passenger rack.
        bool EmptyFreight(float now){
            if(!freightBay)return true;
            if(AirCargo.Occupied(freightBay)||now<rampCheck)return false;
   if(AirCargo.FreightCount(freightBay)==0){
    // DeployNext retires the physical item but leaves its original packing
    // rectangles and definition in the native bay. Only reset an empty hold
    // here, after the last item clears the ramp and before fitting seats.
    if(!seats&&AtRest&&AirCargo.physical(freightBay).Count==0&&
       Mathf.Abs(freightBay.currentMass)<=.01f&&freightBay.GetCargoDefinitions().Count>0&&
       !Deck.Find(freightBay,out _))freightBay.Clear(false);
    return true;
   }
            if(!AtRest||deck&&!AirCargo.NextFreight(freightBay))return false;
            freightBay.ServerCargoDrop();rampCheck=now+2.35f;
            return false;
        }
        IEnumerator MapFlight(HashSet<Team> selected){
            var wait=new WaitForSeconds(.19f);
            try{
                while(PilotOK&&!releasing){
                    CabinUpdate();
                    survey=new ZoneSurvey(air,mark,Cabin.Find(air));
                    if(!survey.Search()){phase="LZ occupied";yield break;}
                    if(collectingFlight)CallTeams(selected);
                    selected=null;
                    phase="Departure";
                    if(air.IsLanded()&&Person.Flat(survey.site-air.GlobalPosition()).sqrMagnitude>25&&
                       pilot.currentState!=pilot.AIHeloTakeoffState)pilot.SwitchState(pilot.AIHeloTakeoffState);
                    float until=Time.time+80;
                    while(PilotOK&&!releasing&&pilot.currentState==pilot.AIHeloTakeoffState){
                        if(Time.time>until)yield break;
                        yield return wait;
                    }
                    if(!PilotOK||releasing)yield break;
                    if(pilot.AIHeloTransportState==null)pilot.AIHeloTransportState=new AIHeloTransportState(air);
                    state=pilot.AIHeloTransportState;
                    if(air.radarAlt>20)pilot.flightInfo.HasTakenOff=true;
                    driving=true;
                    pilot.SwitchStateNew(state);
                    phase="Approach";
                    until=Time.time+(survey.site-air.GlobalPosition()).magnitude/22f+190;
                    bool onward=false,called=false,invited=false;
                    float last=Time.time;
                    while(PilotOK&&pilot.currentState==state){
                        float now=Time.time;
                        // Suspend only the pickup clock. Releasing the flight,
                        // losing the pilot or an unsafe LZ still ends the wait.
                        if(invited&&!releasing)until+=now-last;
                        last=now;
                        if(!unloading&&(now>until||survey.exhausted||survey.replans>10||!survey.Search())){
                            Depart(false);yield break;
                        }
                        if(releasing&&!RampBusy){Depart(true);yield break;}
                        if(!releasing)Hover();
                        if(!survey.valid){yield return null;continue;}
                        if(calls!=null&&pickupPad!=survey.tested)ShiftCalls();
                        if(waitingAtLZ){
                            if(!called){called=true;until=now+210;pickupCount=Aboard;}
                            if(now>until)releasing=true;
                            if(!AtRest){PassengerSeats.Clear(air);invited=false;ResetTimer();phase="Settling";clearSince=-1;}
                            else if(!readyForBoard&&!releasing){
                                phase="Unload cargo";
                                if(EmptyFreight(now)&&AirCargo.OpenAirSeats(air,out bool parked)>0&&parked){
                                    CabinUpdate();readyForBoard=true;invited=InviteWalkers();
                                    if(automatic)Gather();
                                }
                            }else{
                                CabinUpdate();
                                if(Aboard>pickupCount)boarded=true;
                                invited=InviteWalkers();
                                phase=RampBusy?"Boarding":invited?"Waiting for rider":boarded?"Ready":"Waiting";
                                if(!hasNext&&!RetryAid(now)&&AutoReady(now)){onward=true;break;}
                                if(noSafeSite)phase="No safe LZ";
                                else if(incomplete)phase="Incomplete";
                                if(!RampBusy&&(releasing||!invited&&hasNext&&Aboard>0)){
                                    if(clearSince<0)clearSince=now;
                                    if(now-clearSince>2.5f){
                                        if(releasing){Depart(true);yield break;}
                                        onward=true;break;
                                    }
                                }else clearSince=-1;
                            }
                        }else if(unloading){
                            if(!RampBusy&&Aboard==0&&(!deck||deck.lowering==null)){
                                if(clearSince<0)clearSince=now;
                                if(now-clearSince>2.6f){Depart(true);yield break;}
                            }else clearSince=-1;
                        }
                        yield return wait;
                    }
                    if(!onward)yield break;
                    FreeArrival();mark=nextMark;hasNext=false;collectingFlight=false;
                }
            }finally{
                if(driving&&PilotOK&&pilot.currentState==state)Depart(true);
                FreeArrival();
                if(this)Destroy(this);
            }
        }
    }
}
