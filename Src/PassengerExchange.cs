using System.Collections.Generic;
using UnityEngine;

namespace AH16N.Airborne {
    internal static partial class PassengerSeats {
        // A claim blocks competing reservations and departure. The normal
        // manifest still owns every physical occupant until they walk out.
        sealed class Exchange {
            internal Aircraft plane;
            internal Deck deck;
            internal Person rider,mate,first,second;
            internal Team waiting,origin;
            internal float until;
        }
        static readonly List<Exchange> exchanges=new List<Exchange>(2);
        internal static bool Exchanging(Aircraft a){
            foreach(var x in exchanges)if(x.plane==a)return true;
            return false;
        }
        internal static void CancelSeat(Person p){
            for(int i=exchanges.Count-1;i>=0;i--)
                if(exchanges[i].rider==p)exchanges.RemoveAt(i);
        }
        static bool Parked(Deck d,Aircraft a)=>d&&d.live&&!d.disposed&&d.plane==a&&a&&a.networked&&
            !a.disabled&&a.rb&&d.Grounded&&a.rb.linearVelocity.sqrMagnitude<.36f&&a.transform.up.y>.972f;
        static bool CanYield(Person p,Deck d,Person rider){
            return p!=null&&p.team!=null&&p.team!=rider.team&&p.team.faction==rider.team.faction&&
                p.on==d&&p.state==State.Seated&&p.rig.Exists&&p.health>0&&p.crew==null&&
                !p.directControlled&&!p.remoteOccupied&&!FieldPassenger.Viewing(p)&&!FieldMedical.Busy(p)&&
                p.slot>=0&&p.slot<d.seats.Length&&d.seats[p.slot]==p&&(!d.owl||d.owl.Intact(p.slot));
        }
        static bool FindExit(Deck d,Person p,Person mate,int needed,out Person first,out Person second){
            first=second=null;
            if(!Parked(d,d.plane)||d.Receiving||d.queued!=0||d.inTransit!=0||d.returning||d.roping||
               d.PassengerBlocked||d.seats==null||needed<1||needed>2||
               (d.owl?!d.owl.ExchangeReady:!d.CanReceive))return false;
            // Near-side bench first. A Stinger rider benefits most from the
            // outer anti-air positions. Ramp seating starts at the aft row.
            bool left=d.plane.transform.InverseTransformPoint(p.point).x<0;
            int best=int.MaxValue;
            foreach(var ai in d.seats){
                if(!CanYield(ai,d,p))continue;
                int cost=ai.slot;
                if(d.owl){
                    if((ai.slot<3||ai.slot==7)!=left)cost+=10;
                    if(ai.slot>=6)cost+=32;
                    if(p.launcher==TubeRole.Stinger&&ai.slot!=2&&ai.slot!=5)cost+=20;
                }
                if(cost>=best)continue;
                Person other=null;
                if(needed==2){
                    foreach(var q in ai.team.members)
                        if(q!=ai&&CanYield(q,d,p)){other=q;break;}
                    if(other==null)continue;
                }
                if(!ai.team.CanIsolate(ai,other))continue;
                if(!d.owl&&d.bay.currentMass+d.reservedKg+HeldKg(d.plane)+p.Weight+(mate?.Weight??0)-
                    ai.Weight-(other?.Weight??0)+5.5f*(d.PickupLimit-d.seats.Length)>d.cabin.kg+.01f)continue;
                best=cost;first=ai;second=other;
                if(cost==0)break;
            }
            return first!=null;
        }
        internal static bool AirOffer(Person p,Aircraft a){
            int room=AirCargo.OpenAirSeats(a,out bool stopped);
            if(!stopped||Exchanging(a))return false;
            if(room>0)return true;
            var d=AirCargo.LiftDeck(a);
            if(!d||d.aboard==0||d.Receiving||d.queued!=0||d.inTransit!=0||!Parked(d,a))return false;
            // A guest only has a cabin snapshot. The host repeats the full
            // manifest, pilot and kit checks on the actual boarding request.
            if(AirNetwork.Client)return true;
            if(a.TryGetComponent<SortiePilot>(out var flight)&&!flight.CanLoad)return false;
            return Party(p,a,4.5f,out var mate,out _)&&p.team.CanIsolate(p,mate)&&
                FindExit(d,p,mate,mate==null?1:2,out _,out _);
        }
        static bool StartExchange(Person p,Person mate,Aircraft plane,int needed){
            var d=AirCargo.LiftDeck(plane);
            var origin=p.team;
            if(!d||!origin.CanIsolate(p,mate)||!FindExit(d,p,mate,needed,out var ai,out var other))return false;
            // Each side is its own element. Use the existing aisle / skid
            // planner, with no raw seat edits, payload writes or replacement AI.
            if(!ai.team.PersonalRide(ai,other,plane,exiting:d))return false;
            if(!origin.PersonalRide(p,mate,plane,waiting:true))return false;
            exchanges.Add(new Exchange{plane=plane,deck=d,rider=p,mate=mate,first=ai,second=other,
                origin=origin,waiting=p.team,until=Time.time+41});
            return true;
        }
        static bool Landed(Person p)=>p!=null&&p.state==State.Field&&!p.on&&p.body&&!p.body.disabled;
        internal static bool AwaitSeat(Person p,Unit u){
            for(int i=0;i<exchanges.Count;i++){
                var x=exchanges[i];if(x.rider!=p)continue;
                var d=x.deck;var a=x.plane;var mate=x.mate;
                if(u!=a||!Parked(d,a)||Time.time>x.until||!FieldPassenger.Near(p,a,8f)||
                   p.team!=x.waiting||p.team.order!=Instruction.Hold||p.team.LiveSeats()!=(mate==null?1:2)||
                   mate!=null&&(mate.team!=p.team||!Ready(mate,a.NetworkHQ)||mate.directControlled)||
                   x.first.state==State.Gone||x.second?.state==State.Gone)return false;
                x.origin.WaitForSeat();
                if(d.queued!=0||d.inTransit!=0||d.returning||d.owl&&d.owl.Dropping)return true;
                if(!Landed(x.first)||x.second!=null&&!Landed(x.second)){
                    // The exit may have stood down if the runway became unsafe.
                    return x.first.on!=d&&(x.second==null||x.second.on!=d);
                }
                if(a.TryGetComponent<SortiePilot>(out var flight)&&!flight.CanLoad)return false;
                if(!p.AbleToBoard(a,d.cabin)||mate!=null&&!mate.AbleToBoard(a,d.cabin))return false;
                // Once committed, the normal ticket and ramp clocks take over.
                // Until then the player has only a passenger camera and a real
                // body on the ground, never two simultaneous seats.
                booking=p;
                try{
                    if(!AirCargo.CollectComplete(x.waiting,a))return false;
                    exchanges.RemoveAt(i);return true;
                }finally{booking=null;}
            }
            return false;
        }
    }

    internal sealed partial class Team {
        internal bool CanIsolate(Person who,Person partner){
            int row=System.Array.IndexOf(members,who);
            if(row<0||partner!=null&&System.Array.IndexOf(members,partner)<0)return false;
            if(LiveSeats()<=(partner==null?1:2)||CanSeparate)return true;
            if(!detached&&leadPair==null)return false;
            var g=riders?[row];
            return g==null||!g.individual&&g.LiveSeats()==0;
        }
        internal void WaitForSeat()=>(leadPair??this).linkAfter=Time.time+4.3f;
    }
}

namespace AH16N {
    internal sealed partial class Transport {
        // RequestGroup rejects commands while the last bench rider settles.
        internal bool ExchangeReady=>ReadyToLoad&&!PickingUp&&!stowing&&Time.time>=lockout;
    }
}
