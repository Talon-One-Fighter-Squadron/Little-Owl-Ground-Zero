using UnityEngine;

namespace AH16N.Airborne {
    // Pilot jumps and hover insertions use the normal aisle order.
    // Keep a crew together if one is working a door gun.
    internal static class PassengerRope {
        static bool Gun(Person p)=>p!=null&&FieldPassenger.AtGun(p);
        internal static bool KeepSeat(Person p){
            if(p==null)return false;
            var pair=p.crew;
            return Gun(p)||pair!=null&&(Gun(pair.gun)||Gun(pair.hand));
        }
        // On the Owl the physical latch remains assigned until Touch. Use
        // the same glove/rope pose as the mirror, excluding the reverse
        // boarding motion and the ordinary step onto a landing pad.
        internal static bool OnLine(Person p){
            if(p==null)return false;
            if(p.state==State.FastRope||p.state==State.LineClear)return true;
            if(!p.on||!p.on.owl||p.state!=State.Seated)return false;
            ref var m=ref p.rig.lastPose;
            return !m.dismount&&m.hang>.08f&&m.release<.5f&&m.hi.sqrMagnitude>.01f;
        }
        internal static bool Descending(Person p){
            if(OnLine(p))return true;
            if(p==null||!p.on)return false;
            if(!p.on.owl)return p.on.roping&&(p.state==State.Rise||p.state==State.Aisle||p.state==State.Ramp);
            ref var m=ref p.rig.lastPose;
            return !m.dismount&&m.reach>.01f&&m.hi.sqrMagnitude>.01f;
        }

        // Terrain checks are for a single local prompt. Cache no Unity
        // objects, and always run the complete check again on the host.
        static int lastPerson,lastAircraft;
        static float until;
        static string reason;
        internal static bool CanDescend(Person p)=>Reason(p)==null;
        internal static string Reason(Person p){
            if(p==null||!p.on||!p.on.plane||p.state!=State.Seated)return "Wait for seat";
            int aircraft=p.on.plane.GetInstanceID();
            if(lastPerson==p.id&&lastAircraft==aircraft&&Time.unscaledTime<until)return reason;
            lastPerson=p.id;lastAircraft=aircraft;until=Time.unscaledTime+.14f;
            return reason=Check(p);
        }
        static string Check(Person p){
            if(!PassengerExit.Rider(p)||!p.on||p.state!=State.Seated||p.team==null||KeepSeat(p))return "Wait for seat";
            var d=p.on;
            var a=d.plane;
            if(!d.live||d.disposed||!a||!a.rb||a.disabled||a.NetworkHQ!=p.team.faction||d.seats==null||
               p.slot<0||p.slot>=d.seats.Length||d.seats[p.slot]!=p)return "Seat unavailable";
            if(!d.owl&&(d.cabin==null||!d.cabin.HeloRamp))return "No fast rope";
            if(a.IsLanded()||a.radarAlt<1.25f)return "Hover clear of ground";
            if(a.radarAlt>=31f)return "Lower to fast rope";
            if(d.Receiving||d.queued!=0||d.inTransit!=0||d.returning||d.approachFile||
               d.lowering!=null||d.PassengerBlocked)return "Wait for exit";
            if(FieldMedical.Aboard(d))return "CASEVAC · land to unload";
            foreach(var other in p.team.members){
                if(other==null||other==p||other.state==State.Gone)continue;
                if(p.crew==null||other.crew!=p.crew||other.on!=d||other.state!=State.Seated)
                    return "Wait for group rappel";
            }
            if(d.owl)return d.owl.RopeReason();
            if(!d.ramp||!d.ramp.enabled||!d.floor||d.floor.IsDetached()||d.station==null)return "Ramp unavailable";
            return TailLine.Preview(d);
        }
        internal static bool Request(Person p){
            until=0;
            if(!AirNetwork.Authority||p==null||!p.on||!p.on.plane||!p.on.plane.IsServer||Check(p)!=null)return false;
            var d=p.on;
            if(d.owl)return d.owl.PersonalRope(p.team);
            return d.PersonalRope(p.team);
        }
    }

    internal sealed partial class Deck {
        internal int RopeCount {
            get {
                int n=aboard;
                foreach(var p in seats)if(p!=null&&p.on==this&&PassengerRope.KeepSeat(p))n--;
                return Mathf.Max(0,n);
            }
        }
        internal int DispatchCount=>walkOut?aboard:roping?RopeCount:FlyingCount;
        internal bool PersonalRope(Team group){
            if(group==null||personalExit!=null||group.LiveSeats()<=0)return false;
            personalExit=group;brief=default;
            walkOut=false;roping=true;signal=Time.time;nextJump=decision=0;
            lanesSet=streaming=stopped=allRequested=false;
            queued=group.LiveSeats();KeepOpen();
            Notify("Fast rope · hold hover");
            return true;
        }
        bool CancelPersonalRope(){
            if(Grounded||plane.radarAlt>=31f||!plane.rb||plane.rb.linearVelocity.sqrMagnitude>11.56f||
                Mathf.Abs(plane.rb.linearVelocity.y)>1.75f||plane.transform.up.y<.975f)return true;
            // Cancel an uncommitted request if its passenger gave up the
            // seat. A rider already on the physical rope always finishes.
            if(queued+inTransit<personalExit.LiveSeats())return false;
            foreach(var p in seats)
                if(p!=null&&p.team==personalExit&&PassengerExit.Rider(p))return false;
            return true;
        }
    }
}

namespace AH16N {
    internal sealed partial class Transport {
        internal string RopeReason(){
            if(!Active||active||stowing||PickingUp||Time.time<lockout||!squad||lines==null||lines.Length<2)
                return "Wait for exit";
            if(WeaponsRaised)return "Stow launcher";
            string condition=Condition();
            if(condition!="READY")return condition=="SLOW"?"Hold hover":condition=="TOO HIGH"?"Lower to fast rope":
                condition=="LEVEL"?"Level aircraft":"Check landing zone";
            return null;
        }
        internal bool PersonalRope(Airborne.Team only){
            if(only==null||active||!squad)return false;
            RequestGroup(only,true);
            return active&&!walking;
        }
    }
}
