using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal static partial class FieldMedical {
        internal static bool ForPickup(Team group){
            if(group!=null)foreach(var p in group.members)
                if(Wounded(p)&&p.state==State.Field&&!p.on&&p.van==null)return true;
            return false;
        }
        internal static bool Aboard(Deck d){
            if(d&&d.seats!=null)foreach(var p in d.seats)
                if(Wounded(p)&&p.on==d&&p.state!=State.Gone)return true;
            return false;
        }
        internal static bool Hospital(Airbase site,FactionHQ side)=>
            site&&side&&site.center&&site.CurrentHQ==side&&!site.disabled&&!site.AttachedAirbase&&
            site.SavedAirbase!=null&&!site.SavedAirbase.Disabled&&
            (((ICapturable)site).CaptureRange>0||site.GetRadius()>0);
        // Include the parking pads of friendly fixed bases even in missions
        // that lock their ownership. Never admit an offshore attached deck.
        internal static float Radius(Airbase b){
            float r=((ICapturable)b).CaptureRange;
            return r>0?r:b.GetRadius();
        }
        internal static bool AtHospital(FactionHQ side,V at){
            var bases=FactionRegistry.airbaseLookup;
            if(bases==null)return false;
            foreach(var b in bases.Values){
                if(!Hospital(b,side))continue;
                var d=b.center.position-at;float r=Radius(b);
                if(Abs(d.y)<35&&Person.Flat(d).sqrMagnitude<=r*r)return true;
            }
            return false;
        }
        // Dismount through the normal queue and clear the sill before
        // admission. A flyover or opening the cargo menu is not a delivery.
        static bool ReceiveAtBase(Case c,float now){
            var p=c.patient;
            if(p.returnedFromCare||!OnGround(p)||p.time<3.1f||p.pace>.31f||
               !AtHospital(p.team.faction,p.point))return false;
            if(!p.body.TryGetComponent<UnitPart>(out var part)||!part||part.hitPoints<=0)return false;
            var a=c.aircraft;var side=p.team.faction;
            // A long manual drag followed by a stationary seat swap does
            // not count as a flight. Nor does a circuit back to the injury.
            float moved=Min(Person.Flat(p.boots-c.origin).sqrMagnitude,c.completedDistanceSq);
            bool pay=Triage.Rewardable(c.evacuated,c.dealer.IsValid,moved,side&&side.IsServer,!c.inTransit);
            // Commit before any game callback. Retrying after a thrown
            // event handler could charge twice or grant another reward.
            c.evacuated=true;p.returnedFromCare=true;
            p.medical&=Triage.Medic;p.injury=null;
            p.health=Max(p.health,.55f);part.hitPoints=p.health*100;
            p.FinishCare();
            p.Capture(true);p.team.nextPlan=0;
            Call(p,Notice.Delivered,now);
            if(pay){
                try{
                    // The smallest pilot recovery is worth 2.0. Give 1/40
                    // of that in score only, never funds or a respawn credit.
                    var pilot=a&&a.NetworkHQ==side&&!a.disabled?a.Player:null;
                    if(pilot&&pilot==c.pilot&&pilot.HQ==side&&pilot.Aircraft==a)
                        side.RewardPlayer(pilot,null,0,Triage.PerRescue,FactionHQ.RewardType.None);
                    else side.AddScore(Triage.PerRescue);
                }catch(System.Exception e){LittleOwl.Log.LogWarning("CASEVAC credit unavailable: "+e.Message);}
            }
            return true;
        }
    }
    internal sealed partial class SortiePilot {
        List<(Team group,int order,float deadline)> waitingAid;
        float assessAidAt;
        bool WaitForAid(Team group){
            foreach(var p in group.members){
                if(p==null||p.state==State.Gone||!FieldMedical.Wounded(p)||FieldMedical.Ready(p))continue;
                if((p.medical&Triage.Sling)!=0)return true;
                if(waitingAid==null)waitingAid=new List<(Team,int,float)>(3);
                waitingAid.Add((group,group.redirections,Time.time+29));
                return true;
            }
            return false;
        }
        bool RetryAid(float now){
            if(waitingAid==null||releasing||!automatic)return false;
            if(now<assessAidAt)return true;
            assessAidAt=now+.79f;
            if(AirCargo.AirRoom(air,seats)>0){
                for(int i=waitingAid.Count-1;i>=0;i--){
                    var item=waitingAid[i];var g=item.group;
                    bool keep=g.redirections==item.order&&now<=item.deadline&&!CalledElsewhere(g)&&
                        FieldMedical.ForPickup(g)&&PickupDistance(g)<=100*100;
                    if(keep&&AirCargo.Collect(g,air)){
                        CabinUpdate();keep=false;
                    }
                    if(!keep)waitingAid.RemoveAt(i);
                }
                if(waitingAid.Count>0)return true;
            }
            waitingAid=null;return false;
        }
        // Only the player's existing AUTO pickup can request this leg.
        // Explicit DROP points and manually piloted aircraft always win.
        bool MedicalReturn(float now){
            if(approach==null){
                noSafeSite=false;checking=0;
                approach=new List<Candidate>(6);
                var registry=FactionRegistry.airbaseLookup;
                if(registry!=null)foreach(var site in registry.Values){
                    if(!FieldMedical.Hospital(site,ownerSide))continue;
                    float d=Person.Flat(site.center.position-air.transform.position).sqrMagnitude;
                    int at=0;
                    while(at<approach.Count&&approach[at].distance<=d)at++;
                    if(at>=6)continue;
                    if(approach.Count==6)approach.RemoveAt(5);
                    approach.Insert(at,new Candidate(site,d));
                }
            }
            // Same bounded safety survey as an explicit land order. Try one
            // candidate per pilot tick and never substitute an enemy location.
            if(checking<approach.Count){
                var site=approach[checking++].field;
                if(FieldMedical.Hospital(site,ownerSide)){
                    var center=site.center.position;
                    var radial=Person.Flat(air.transform.position-center).normalized;
                    float r=FieldMedical.Radius(site);
                    var edge=center+radial*Min(120,r*.42f);
                    if(ZoneSurvey.MapPlan(air,edge.ToGlobalPosition(),out var plan)&&
                       Person.Flat(plan.at.ToLocalPosition()-center).sqrMagnitude<r*r){
                        captureField=null;nextMark=plan;hasNext=true;ResetTimer();return true;
                    }
                }
                if(checking<approach.Count)return false;
            }
            approach=null;noSafeSite=true;onwardAt=now+AutoDelay;
            return false;
        }
    }
}
