using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal sealed partial class Team {
        // Keep the objective axis independent of the current path segment.
        // A path can legitimately turn back around a ridge or across a bridge.
        internal V push;
        internal bool Pushing=>moving&&order==Instruction.Advance&&!rallyCrew&&distanceLeft>6f&&!heldUp&&
            V.Dot(push,line)>.57f;

        // Don't call a man back to his nominal slot as the rear catches up.
        // Explicit orders, a turn in the route, actual cover and blocked paths
        // still take precedence over this formation preference.
        bool AheadOfFile(Person p,V dest,bool contact,bool catching){
            if(!contact||catching||!Pushing||p==guide||p.regaining||p.way?.pending==true)return false;
            return V.Dot(dest-p.point,push)<-.62f;
        }

        bool BackFile(){
            if(!LiveCrew||!Pushing)return LiveCrew||(id&1)!=0;
            var gun=pair.gun;
            float rel=0;
            int n=0;
            foreach(var q in members){
                if(q==null||q.crew==pair||q.state!=State.Field||q.collect!=null)continue;
                rel+=V.Dot(q.boots-gun.boots,push);n++;
            }
            return n==0||rel>=-.36f*n;
        }
    }

    internal sealed partial class Person {
        float proposedUntil,proposedAt,occupiedUntil;
        internal int delayedPosts,clearedPosts;

        // A reservation only covers the short rendezvous and unfold. A set
        // gun provides cover while another pair moves into place. This runs
        // on a setup attempt, never per-frame for every soldier.
        bool YieldSetup(float now,V axis){
            if(now>proposedUntil)proposedAt=now;
            proposedUntil=now+.88f;
            var near=Flight.action.space.Near(boots,19f);
            bool other=false;
            while(near.Take(out var p)){
                var c=p.crew;
                if(c==null||c.gun!=p||p==this||p.team.faction!=team.faction||!c.Live||c.Missing)continue;
                V delta=Flat(p.boots-boots);
                if(delta.sqrMagnitude>18f*18f)continue;
                // Include positions already reserved while the other team is
                // joining the gun, even if the crew has not arrived yet.
                if(c.Busy&&!c.Walk&&!c.depart&&Flat(c.center-boots).sqrMagnitude<10.4f*10.4f){
                    // An already occupied post won't open on the next
                    // planning tick. Release the reservation and move on.
                    occupiedUntil=now+1.21f+.38f*Abs(Sin(seed));
                    proposedUntil=0;
                    return true;
                }
                if(c.mode==CrewMode.Join||c.mode==CrewMode.Open){
                    // An obstructed join cannot tie up a whole formation.
                    if(c.mode==CrewMode.Open||now-c.since<4.25f)return true;
                    continue;
                }
                if(c.Busy||p.team.rallyCrew||p.team.order==Instruction.Recall||
                   p.team.order==Instruction.Ride||p.collect!=null||c.hand.collect!=null||
                   p.stores.changing||c.hand.stores.changing||now<c.next||p.Shifting(now)||
                   p.advancing||p.time<.83f||p.team.WaitForShot(now))continue;
                if(V.Dot(delta,axis)>-1.45f||V.Dot(p.team.push,axis)<.52f)continue;
                // Let a trailing crew acquire the shot before locking a lead
                // element in place. No permanent wait on an unready partner.
                if(now-proposedAt<.56f||p.Follows&&p.denies<2&&now<=p.proposedUntil&&now-proposedAt<2.08f)
                    other=true;
            }
            return other;
        }

        // Move the proposed stand forward until BOTH feet stations are
        // reachable without either man needing to fall back to the other.
        bool SharedPost(ref V n,V forward,V advance){
            if(advance.sqrMagnitude<.9f||crew==null||!crew.Live||crew.Missing)return true;
            V right=new V(forward.z,0,-forward.x);
            float gunLoss=V.Dot(point-n,advance);
            float handLoss=V.Dot(crew.hand.point-n-right*FootRoster.StationMate.x-forward*FootRoster.StationMate.z,advance);
            float shift=Max(gunLoss,handLoss)-.10f;
            if(shift>0)n+=advance*shift;
            return Flat(n-point).sqrMagnitude<=9.25f*9.25f;
        }
    }
}
