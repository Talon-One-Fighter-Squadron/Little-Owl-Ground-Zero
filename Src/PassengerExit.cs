using UnityEngine;
using V=UnityEngine.Vector3;

namespace AH16N.Airborne {
    // Only the rider actually crossing this exit owns the threshold. Store
    // the step in carrier space so a floating-origin shift cannot clear it.
    internal struct PassengerExit {
        Person rider;
        Unit carrier;
        V step;
        float handoff;
        internal static bool Rider(Person p)=>p!=null&&p.state!=State.Gone&&p.health>0&&
            FieldPassenger.Viewing(p)&&!FieldMedical.Wounded(p);
        internal static bool RiderOrCrew(Person p){
            if(Rider(p))return true;
            var pair=p?.crew;
            return pair!=null&&(Rider(pair.gun)||Rider(pair.hand));
        }
        internal void Cross(Person p,Unit u,V foot){
            if(!u||!Rider(p))return;
            rider=p;carrier=u;step=u.transform.InverseTransformPoint(foot);
            handoff=Time.time+1.5f;
        }
        internal bool Waiting(){
            var p=rider;
            if(p==null)return false;
            if(carrier&&!carrier.disabled&&carrier.rb&&carrier.rb.linearVelocity.sqrMagnitude<2.56f&&
               p.team!=null&&p.team.faction==carrier.NetworkHQ&&p.health>0&&!p.on&&!p.ride&&p.van==null&&
               p.body&&!p.body.disabled&&!FieldMedical.Wounded(p)){
                // A short gap is normal between the passenger lease ending
                // and the walking motor being claimed again on the server.
                if(Time.time<handoff&&(p.state==State.StepDown||p.state==State.Landing||p.state==State.Clearing))return true;
                if(p.state==State.Field&&(p.directControlled||Time.time<handoff)){
                    var offset=carrier.transform.InverseTransformPoint(p.point)-step;
                    if(Mathf.Abs(offset.y)<2&&offset.x*offset.x+offset.z*offset.z<1.55f*1.55f)return true;
                }
            }
            this=default;
            return false;
        }
    }
    internal sealed partial class Deck {
        PassengerExit passengerExit;
        internal bool PassengerBlocked=>passengerExit.Waiting();
        internal void RememberPassenger(Person p,V foot)=>passengerExit.Cross(p,plane,foot);
        // The pilot may dispatch passengers with the same team. Never
        // split a weapon pair with someone working the door gun.
        internal int FlyingCount=>RopeCount;
        internal bool PassengerJumpClear()=>personalExit==null&&!returning&&!stopped&&
            !walkOut&&!roping&&!releaseHeld&&plane&&plane.rb&&!Grounded&&CanGo(out _);
        Person FirstExit(){
            foreach(var p in seats)
                if(p!=null&&p.on==this&&(personalExit==null||p.team==personalExit)&&PassengerExit.Rider(p))return p;
            return null;
        }
    }
    internal sealed partial class Truck {
        PassengerExit passengerExit;
        internal bool PassengerBlocked=>passengerExit.Waiting();
        internal void RememberPassenger(Person p,V foot)=>passengerExit.Cross(p,mount,foot);
        Person FirstExit(){
            foreach(var g in row){
                if(g==null||!g.dismount)continue;
                foreach(var p in g.members)
                    if(p!=null&&p.van==this&&PassengerExit.Rider(p))return p;
            }
            return null;
        }
    }
}
