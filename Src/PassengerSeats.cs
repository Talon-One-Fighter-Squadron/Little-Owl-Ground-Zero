using System.Collections.Generic;
using UnityEngine;

namespace AH16N.Airborne {
    // An invitation is not a ticket. A walker keeps their body, motor, order
    // and network lease until B actually commits a seat. Never add payload,
    // open a ramp or change a driver's orders while sizing an invitation.
    internal static partial class PassengerSeats {
        struct Invitation {
            internal Person rider;
            internal Unit carrier;
            internal int seats;
            internal float kg;
        }
        static readonly List<Invitation> invitations=new List<Invitation>(4);
        static Person booking;
        internal static bool Personal=>booking!=null;
        internal static string Failure{get;private set;}
        internal static void Reset(){
            invitations.Clear();exchanges.Clear();booking=null;Failure=null;
        }
        static bool Deny(string why){Failure=why;return false;}
        static bool Controlled(Person p)=>p!=null&&p.state==State.Field&&
            (p.directControlled||FieldPassenger.Viewing(p))&&p!=booking;
        internal static bool Protected(Person p){
            if(Controlled(p))return true;
            var c=p.crew;
            return c!=null&&(Controlled(c.gun)||Controlled(c.hand));
        }
        static bool Ready(Person p,FactionHQ side)=>FieldControl.Eligible(p,side)&&p.ReadyToDrive&&
            !FieldMedical.Busy(p)&&!FieldPassenger.Viewing(p);
        static bool Party(Person p,Unit carrier,float reach,out Person mate,out string reason){
            mate=null;reason="Unavailable";
            if(p==null||!p.directControlled||!Ready(p,carrier.NetworkHQ))return false;
            var g=p.team;
            // RoadCall.Finish clears teams in sequence. A rider in a later
            // team still has an inbound reference at the first reservation.
            if(g.truck!=null||g.recall||g.inbound!=null&&g.inbound.vehicle!=carrier)return false;
            reason="Move closer to the door";
            if(!FieldPassenger.Near(p,carrier,reach))return false;
            if(p.crew!=null){
                var c=p.crew;
                reason="Pack the weapon first";
                if(c.Busy)return false;
                var other=c.gun==p?c.hand:c.gun;
                if(other!=null&&other.state!=State.Gone){
                    reason="Crew partner unavailable";
                    if(other.directControlled||other.team!=g||!Ready(other,g.faction))return false;
                    reason="Bring your crew closer";
                    if(!FieldPassenger.Near(other,carrier,32f))return false;
                    mate=other;
                }
            }
            reason="Regroup before boarding";
            if(g.LiveSeats()>(mate==null?1:2)&&!g.CanSeparate&&!g.detached&&g.leadPair==null)return false;
            if(carrier is Aircraft a){
                var cabin=Cabin.Find(a);
                reason="Crew equipment won't fit";
                if(!p.AbleToBoard(a,cabin)||mate!=null&&!mate.AbleToBoard(a,cabin))return false;
            }
            return true;
        }
        internal static void Clear(Unit carrier){
            for(int i=invitations.Count-1;i>=0;i--)
                if(invitations[i].carrier==carrier||!invitations[i].carrier)invitations.RemoveAt(i);
        }
        static int Index(Person rider){
            for(int i=0;i<invitations.Count;i++)if(invitations[i].rider==rider)return i;
            return -1;
        }
        internal static int Held(Unit carrier){
            int count=0;
            foreach(var h in invitations)if(h.carrier==carrier&&h.rider!=booking)count+=h.seats;
            foreach(var x in exchanges)if(x.plane==carrier&&x.rider!=booking)count+=x.mate==null?1:2;
            return count;
        }
        internal static int HeldBy(Unit carrier,Person rider){
            foreach(var h in invitations)if(h.carrier==carrier&&h.rider==rider)return h.seats;
            return 0;
        }
        internal static float HeldKg(Unit carrier){
            float kg=0;
            foreach(var h in invitations)if(h.carrier==carrier&&h.rider!=booking)kg+=h.kg;
            foreach(var x in exchanges)if(x.plane==carrier&&x.rider!=booking)kg+=x.rider.Weight+(x.mate?.Weight??0);
            return kg;
        }
        // Only scheduled, stationary pickups call this. Keep earlier claims
        // first and require walking clear of the wider radius to give one up.
        internal static bool Refresh(Unit carrier,int free,bool admit,float capacity=float.MaxValue){
            if(!carrier||carrier.disabled||!AirNetwork.Authority||FieldControl.DriverCount==0||free<=0){
                Clear(carrier);return false;
            }
            int before=free;
            for(int i=0;i<invitations.Count;i++){
                var h=invitations[i];
                if(h.carrier!=carrier)continue;
                if(!Party(h.rider,carrier,11f,out var partner,out _)||
                   (partner==null?1:2)!=h.seats||h.seats>free){
                    invitations.RemoveAt(i--);continue;
                }
                h.kg=h.rider.Weight+(partner?.Weight??0f);
                if(h.kg>capacity){invitations.RemoveAt(i--);continue;}
                invitations[i]=h;
                free-=h.seats;capacity-=h.kg;
            }
            if(admit)for(int i=0;free>0&&i<FieldControl.DriverCount;i++){
                var p=FieldControl.DriverAt(i);
                if(Index(p)>=0||!Party(p,carrier,8f,out var partner,out _))continue;
                int n=partner==null?1:2;
                float kg=p.Weight+(partner?.Weight??0f);
                if(n>free||kg>capacity)continue;
                invitations.Add(new Invitation{rider=p,carrier=carrier,seats=n,kg=kg});
                free-=n;capacity-=kg;
            }
            return before>free;
        }
        internal static bool Book(Person p,Unit carrier){
            Failure=null;
            if(!AirNetwork.Authority||!Flight.action||booking!=null||!carrier||!carrier.IsServer||
                carrier.disabled||!carrier.rb||!carrier.NetworkHQ)return Deny("Unavailable");
            if(!Party(p,carrier,4.5f,out var partner,out var reason))return Deny(reason);
            int n=partner==null?1:2;
            int room;
            if(carrier is Aircraft a){
                if(!a.networked||a.TryGetComponent<SortiePilot>(out var flight)&&!flight.CanLoad)
                    return Deny("Wait for pickup");
                if(Exchanging(a))return Deny("Wait for boarding");
                room=AirCargo.OpenAirSeats(a,out bool parked);
                if(!parked)return Deny("Wait for landing");
            }else if(carrier is GroundVehicle v){
                if(!Truck.CanOffer(v)||!v.isActiveAndEnabled||v.Networkowner||!Truck.Still(v)||!Truck.OnRoadSurface(v)||
                   !v.GetHoldPosition()&&Truck.Busy(v)||
                   Flight.action.Incoming(v)!=null)return Deny("Wait for a safe stop");
                foreach(var w in Flight.action.trucks)
                    if(w.mount==v&&!w.PassengerStop)return Deny("Wait for a safe stop");
                room=Truck.OpenSeats(v);
            }else return Deny("No passenger seats");
            booking=p;
            try{
                int free=room-Held(carrier);
                if(free<n){
                    if(!(carrier is Aircraft full)||room>=n||free<0||!StartExchange(p,partner,full,n-free))
                        return Deny(n==2?"Crew needs two seats":"No free seat");
                }else if(!p.team.PersonalRide(p,partner,carrier))return Deny("Boarding unavailable");
                int index=Index(p);
                if(index>=0)invitations.RemoveAt(index);
                return true;
            }finally{booking=null;}
        }
        internal static bool Unload(Person p){
            Failure=null;
            if(!AirNetwork.Authority||!Flight.action||p?.team==null||!FieldPassenger.Viewing(p))
                return Deny("Unavailable");
            var group=p.team;
            foreach(var other in group.members)
                if(other!=null&&other!=p&&other.state!=State.Gone&&(p.crew==null||other.crew!=p.crew))
                    return Deny("Wait for group unload");
            if(p.van!=null){
                var v=p.van.mount;
                if(p.state!=State.Road||!group.OnRoad||!Truck.CanOffer(v)||v.Networkowner||
                   !Truck.Still(v)||!Truck.OnRoadSurface(v)||v.NetworkHQ!=group.faction||
                   !p.van.PassengerStop||!p.van.PersonalExit(group))return Deny("Wait for a safe stop");
                return true;
            }
            var d=p.on;
            if(!d||!d.live||d.disposed||!d.plane||d.plane.disabled||d.plane.NetworkHQ!=group.faction||
               !d.Grounded||d.plane.rb.linearVelocity.sqrMagnitude>.36f||d.plane.transform.up.y<.972f)
                return Deny("Wait for a safe landing");
            foreach(var other in group.members)
                if(other!=null&&other.state!=State.Gone&&(other.on!=d||other.state!=State.Seated))
                    return Deny("Wait for boarding");
            if(d.Receiving||d.queued>0||d.inTransit>0||d.returning||
                !(d.owl?d.owl.PersonalExit(group):d.PersonalExit(group)))return Deny("Wait for clear exit");
            return true;
        }
    }

    internal sealed partial class Team {
        internal bool personalRide,personalLeaving;
        internal bool CanSeparate=>!individual&&!detached&&leadPair==null&&(remnant==null||remnant.LiveSeats()==0);
        // A and B already exist when several players from the same squad
        // walk up separately. Only an explicit B press can create another
        // file. Its ordinary team ID and slot are reused on the next ride.
        bool individual;
        Team[] riders;
        bool RidersAway(float now){
            if(riders==null)return false;
            bool away=false;
            foreach(var g in riders){
                if(g==null||!g.individual)continue;
                if(!Reunite(g,now)){away=true;continue;}
                g.individual=false;
                var page=Flight.action.page;
                if(page!=null&&page.chosen.Remove(g))page.chosen.Add(this);
            }
            return away;
        }
        // Stage only the existing Person references. Leave the original
        // roster intact on failure, and publish a new team only on success.
        internal bool PersonalRide(Person rider,Person partner,Unit carrier,Deck exiting=null,bool waiting=false){
            bool split=LiveSeats()>(partner==null?1:2);
            var f=Flight.action;
            int row=System.Array.IndexOf(members,rider);
            if(row<0||partner!=null&&System.Array.IndexOf(members,partner)<0)return false;
            bool extra=split&&!CanSeparate;
            Team group=this;
            if(split){
                if(extra){
                    if(!detached&&leadPair==null)return false;
                    group=riders?[row]??new Team(f.groups.Count,null,null,faction);
                    if(group.individual||group.LiveSeats()!=0)return false;
                }else group=remnant??new Team(f.groups.Count,this);
                for(int i=0;i<members.Length;i++){
                    var p=members[i];
                    if(p==null||p!=rider&&p!=partner)continue;
                    group.members[i]=p;p.team=group;
                }
            }
            bool success=false;
            try{
                if(exiting)success=exiting.owl?exiting.owl.PersonalExit(group):exiting.PersonalExit(group);
                else if(waiting){
                    group.BeginOrder(Instruction.Hold,null,new Goal{footOrder=true});
                    success=true;
                }else success=carrier is Aircraft a?AirCargo.CollectComplete(group,a):group.MountTruck((GroundVehicle)carrier);
                return success;
            }finally{
                if(split){
                    for(int i=0;i<members.Length;i++){
                        var p=members[i];
                        if(p==null||p!=rider&&p!=partner)continue;
                        if(success)members[i]=null;
                        else {p.team=this;group.members[i]=null;}
                    }
                    if(success){
                        if(extra){
                            if(riders==null)riders=new Team[members.Length];
                            if(riders[row]==null){riders[row]=group;f.groups.Add(group);}
                            group.individual=true;
                        }else{
                            if(remnant==null){remnant=group;f.groups.Add(group);}
                            detached=true;f.splitPairs.Add(this);
                        }
                        if(pair!=null&&pair==rider.crew){
                            group.pair=pair;pair.owner=group;pair=null;
                        }
                        group.sectionAT=sectionAT;group.origin=origin;group.fromBeach=fromBeach;
                        group.assigned=false;group.formed=!exiting;group.guide=guide=null;
                        StopFollowing(rider);
                        (leadPair??this).linkAfter=Time.time+4.3f;
                    }
                }
            }
        }
    }

    internal sealed partial class Truck {
        internal bool PassengerStop{
            get{
                if(Trip||offload||braking>=0||!mount||mount.Networkowner||door!=null&&door.Failed)return false;
                foreach(var g in row)if(g!=null&&g.dismount)return false;
                return true;
            }
        }
        // A new invitation needs a real boarding operation. Once everyone
        // is seated, maintain existing invitations only, never recruit a
        // passerby at a traffic stop, on a cargo ramp or on a saved route.
        void PassengerTick(bool stopped){
            bool held=PassengerSeats.Held(mount)>0;
            if(!held&&FieldControl.DriverCount==0)return;
            if(!stopped||!PassengerStop||!mount.GetHoldPosition()){
                if(held)PassengerSeats.Clear(mount);
                return;
            }
            bool loading=false;
            foreach(var g in row)if(g!=null&&!g.personalRide&&!g.OnRoad){loading=true;break;}
            if(held||loading)PassengerSeats.Refresh(mount,Vacancies,loading);
        }
        internal bool PersonalExit(Team g){
            if(g.truck!=this||!mount.GetHoldPosition()||!Unloadable())return false;
            g.personalLeaving=true;
            Unload(g,default);check=0;
            return true;
        }
    }

    internal sealed partial class SortiePilot {
        bool InviteWalkers(){
            if(PassengerSeats.Exchanging(air))return true;
            if(!CanLoad||!PilotOK){PassengerSeats.Clear(air);return false;}
            var d=seats;
            float kg=float.MaxValue;
            if(d&&!d.owl){
                if(!d.CanReceive){PassengerSeats.Clear(air);return false;}
                kg=d.cabin.kg+.01f-d.bay.currentMass-d.reservedKg-5.5f*(d.PickupLimit-d.seats.Length);
            }
            return PassengerSeats.Refresh(air,AirCargo.AirRoom(air,d),!boarded||RampBusy,kg);
        }
    }
}
