using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal sealed partial class SortiePilot {
        internal const float AutoDelay=30f;
        internal float onwardAt;
        internal Airbase captureField;
        internal bool noSafeSite,incomplete;
        // Only expired or safety-paused tickets get here. A cancellation, a casualty or a team
        // that didn't fit the original reservation must never start a new pickup.
        List<Person> missed;
        bool retried;
        internal void ExpiredSeat(Person p){
            if(!automatic||!collectingFlight||releasing||hasNext||!waitingAtLZ)return;
            if(missed==null)missed=new List<Person>(4);
            if(!missed.Contains(p))missed.Add(p);
        }
        bool RecoverSeats(){
            if(incomplete)return false;
            if(missed==null)return true;
            bool retry=false;
            foreach(var p in missed){
                if(p.state==State.Gone||p.on==seats||p.health<=0)continue;
                if(p.ride==seats)continue;
                var group=p.team;
                if(!retried&&p.state==State.Field&&!p.ride&&!p.on&&p.van==null&&
                   group!=null&&group.order==Instruction.Hold&&!group.recall&&
                   group.faction==ownerSide&&(p.point-air.transform.position).sqrMagnitude<=125*125&&
                   AirCargo.CollectComplete(group,air)){
                    retry=true;continue;
                }
                incomplete=true;
            }
            missed=null;
            if(retry)retried=true;
            return !incomplete&&!retry;
        }
        int autoCount;
        readonly struct Candidate {
            internal readonly Airbase field;
            internal readonly float distance;
            internal Candidate(Airbase b,float d){field=b;distance=d;}
        }
        List<Candidate> approach;
        int checking;
        internal static bool Objective(Airbase b,FactionHQ side){
            return b&&b.center&&!b.disabled&&!b.AttachedAirbase&&b.SavedAirbase!=null&&
                b.SavedAirbase.Capturable&&!b.SavedAirbase.Disabled&&b.SavedAirbase.CaptureRange>0&&
                b.capture&&b.CurrentHQ&&b.CurrentHQ!=side&&b.CurrentHQ.faction&&
                !FactionHelper.EmptyOrNoFactionOrNeutral(b.CurrentHQ.faction.factionName);
        }
        void ResetTimer(){
            onwardAt=0;autoCount=0;approach=null;checking=0;noSafeSite=false;
        }
        // Only a successful AUTO pickup can start this clock. Waiting for the ramp and all
        // reservations prevents the first rider's timer taking off underneath the last one.
        bool AutoReady(float now){
            if(!automatic||hasNext||releasing)return false;
            if(RampBusy){ResetTimer();return false;}
            if(!RecoverSeats()||!boarded||Aboard<=pickupCount)return false;
            if(autoCount!=Aboard||onwardAt==0){
                ResetTimer();autoCount=Aboard;onwardAt=now+AutoDelay;
                return false;
            }
            if(now<onwardAt||PassengerSeats.Held(air)>0)return false;
            if(FieldMedical.Aboard(seats))return MedicalReturn(now);
            var here=air.transform.position;
            if(approach==null){
                noSafeSite=false;checking=0;
                approach=new List<Candidate>(6);
                var bases=FactionRegistry.airbaseLookup;
                if(bases!=null)foreach(var b in bases.Values){
                    if(!Objective(b,ownerSide))continue;
                    float d=Person.Flat(b.center.position-here).sqrMagnitude;
                    int k=0;
                    while(k<approach.Count&&d>=approach[k].distance)k++;
                    if(k>=6)continue;
                    if(approach.Count==6)approach.RemoveAt(5);
                    approach.Insert(k,new Candidate(b,d));
                }
            }
            // Bound expensive work to one site per existing 0.19 s pilot tick. The flight
            // can cross water, so check foot access from the proposed LZ, not from pickup.
            if(checking<approach.Count){
                var b=approach[checking++].field;
                if(Objective(b,ownerSide)&&ZoneSurvey.ApproachPlan(air,b,out var plan)){
                    captureField=b;nextMark=plan;hasNext=true;ResetTimer();return true;
                }
                if(checking<approach.Count)return false;
            }
            approach=null;noSafeSite=true;onwardAt=now+AutoDelay;
            return false;
        }
    }

    internal sealed partial class ZoneSurvey {
        internal static bool ApproachPlan(Aircraft a,Airbase objective,out DropMark plan){
            plan=default;
            if(!a||!Flight.action||!AirCargo.Ready||!objective||!objective.center)return false;
            var center=objective.center.position;
            var inbound=Person.Flat(a.transform.position-center);
            if(inbound.sqrMagnitude<1)inbound=V.forward;
            inbound.Normalize();
            var right=V.Cross(V.up,inbound);
            var survey=new ZoneSurvey(a,new DropMark(Sortie.Land,center.ToGlobalPosition()),Cabin.Find(a));
            var sites=new GlobalPosition[4];
            int n=0;float best=float.MaxValue;
            var routes=Flight.action.routes;
            // Sample the near side first. Keep fallback pads and prefer a terrain screen
            // at touchdown over an exposed approach. Never auto-land on a building.
            for(int i=0;i<24&&n<sites.Length;i++){
                int ring=i/8;
                int k=i%8;
                float angle=((k+1)/2)*(k%2==0?-1:1)*.42f+.15f*ring;
                var direction=inbound*Cos(angle)+right*Sin(angle);
                float distance=ring==0?600:ring==1?650:550;
                var sample=center+direction*distance;
                if(survey.Occupied(sample.ToGlobalPosition(),reserved)||!survey.Safe(sample,out var spot,true))continue;
                var p=spot.ToLocalPosition();
                var edge=center+direction*Min(125,objective.SavedAirbase.CaptureRange*.45f);
                if(!routes.Reachable(p,edge))continue;
                bool screened=Physics.Linecast(p+V.up*3.5f,center+V.up*3.5f,PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore);
                float cost=Abs(distance-600)+Abs(angle)*37+(screened?0:100);
                if(cost<best){
                    if(n>0)sites[n]=sites[0];
                    sites[0]=spot;best=cost;
                }else sites[n]=spot;
                n++;
            }
            if(n==0)return false;
            if(n<sites.Length)System.Array.Resize(ref sites,n);
            plan=new DropMark(Sortie.Land,sites[0],sites);
            return true;
        }
    }
}
