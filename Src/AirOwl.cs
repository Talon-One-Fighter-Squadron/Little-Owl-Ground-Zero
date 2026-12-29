using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
using AH16N.Airborne;

namespace AH16N {
    internal sealed partial class Transport {
        // The eight installed latches are the seat map. Groups follow the
        // original bench sides. They keep their own identities on pickup.
        internal Deck squad;
        bool enlisted;
        float retryKit;
        // A loadout preview can become the live aircraft before the first
        // single-player update. Replace its display-only riders once.
        void JoinFlight(){
            if(squad){Muster();return;}
            if(!air.networked||!AirNetwork.Playing||
                Time.time<retryKit||active||roster==null||riders==null||team.ammo!=(emptyKit?0:8))return;
            retryKit=Time.time+.5f;
            var preview=riders;
            riders=new Rider[8];
            if(!FieldKit()){riders=preview;return;}
            foreach(var actor in preview)if(actor!=null&&actor.Root){
                actor.Root.gameObject.SetActive(false);
                Destroy(actor.Root.gameObject);
            }
            Muster();
        }
        static readonly int[] sections={0,2,1,7,3,5,4,6};
        static readonly Job[] benchRoles={Job.Scout,Job.Grenadier,Job.Marksman,Job.Grenadier,
                                        Job.Gunner,Job.Marksman,Job.Assistant,Job.Automatic};
        bool FieldKit(){
            if(!AirNetwork.Playing)return false;
            AirCargo.Register(Airborne.Cabin.Ibis);
            if(!AirCargo.Ready)return false;
            Deck d=squad=team.gameObject.AddComponent<Deck>();
            d.enabled=false;d.owl=this;d.plane=air;d.live=true;
            if(AirNetwork.Host&&air.networked)AirNetwork.TrackDeck(d);
            d.seats=new Person[8];d.aboard=emptyKit?0:8;d.floor=hp.part;d.station=hp;
            if(d.aboard==0){
                for(int i=0;i<8;i++)roster[i].rounds=0;
                return true;
            }
            bool pala=Rider.IsPala(air);
            foreach(int i in sections){
                var kit=i==0||i==3?TubeRole.Javelin:i==2||i==5?TubeRole.Stinger:TubeRole.None;
                var p=new Person(benchRoles[i],i,team.transform,kit,Deck.RoadId(),pala);
                p.on=d;p.slot=i;p.state=State.Seated;
                roster[i].member=d.seats[i]=p;
                roster[i].rounds=p.remainingTubes;
                riders[i]=p.rig;
                p.rig.Sit(i,transform,Time.time);
            }
            return true;
        }
        void Muster(){
            if(enlisted||!squad||!air.IsServer||!air.NetworkHQ||!air.networked)return;
            // Pickup-only benches have no roster to create or register.
            if(squad.aboard==0){enlisted=true;return;}
            var ordered=new Person[8];
            for(int n=0;n<8;n++)ordered[n]=roster[sections[n]].member;
            Flight.SetupFlight();
            Flight.Assemble(ordered,squad,null);
            enlisted=true;
        }
        void ReleaseKit(){
            GroundDamping(false);contactPause=0;
            if(squad)squad.DisposeRack();
            squad=null;enlisted=false;retryKit=0;
        }
        void BriefOwl(Airborne.Team only=null){
            Muster();
            if(!enlisted)return;
            var goal=only==null?(reportedGoal??Goal.Deploy(air)):default;
            if(only==null)reportedGoal=null;
            squad.signal=Time.time;
            squad.Notify("Deploying · "+squad.aboard+" aboard",false);
            for(int i=0;i<8;i++){
                var t=squad.seats[i]?.team;
                if(t==null||trips[i]==null||only!=null&&t!=only)continue;
                bool sent=false;
                for(int j=0;j<i;j++)if(trips[j]!=null&&squad.seats[j]?.team==t){sent=true;break;}
                if(!sent)t.Send(Instruction.Dispatch,squad,goal);
            }
        }
        void LoseOwl(int slot){
            if(!squad)return;
            var p=squad.seats[slot];if(p==null)return;
            squad.seats[slot]=null;squad.aboard--;
            p.slot=-1;p.on=null;p.state=State.Gone;p.health=0;
            p.crew?.Lost(p);
        }
    }
}
namespace AH16N.Airborne {
    internal sealed partial class Deck {
        internal Transport owl;
    }
    internal sealed partial class Person {
        // Step out of the actual cabin with the same rig and inventory.
        // The game damage proxy only exists while exposed on the ground.
        internal bool StepFromOwl(Aircraft a,Passenger seat,V ground,Q yaw,GlobalPosition destination,bool fatal){
            if(!on||!on.owl||on.plane!=a||team==null||!Flight.action||!rig.Root)return false;
            health=Clamp01(seat.health*.01f);
            readyAgain=seat.reloadAt;remainingTubes=seat.rounds;tubeFlight=seat.inFlight;
            if(!Claim(a,ground+V.up*.645f))return false;
            var d=on;
            if(!fatal&&d.owl&&a.rb&&a.rb.linearVelocity.sqrMagnitude<.36f&&a.IsLanded())d.ClearRunner(this,slot);
            d.seats[slot]=null;d.aboard--;d.sent++;
            d.Notify(d.aboard==0?"Clear · 0 aboard":"Deploying · "+d.aboard+" aboard",false);
            rig.Root.SetParent(Flight.action.transform,true);rig.InWorld();
            on=null;slot=-1;transferFrame=Time.frameCount;team.assigned=false;
            if(fatal){DropOut(V.down*6);return true;}
            var exit=Flat(destination.ToLocalPosition()-ground);
            facing=Q.LookRotation(exit.sqrMagnitude>.05f?exit.normalized:yaw*V.forward);
            takeFoot=1;pace=1.4f;
            rig.Place(ground+V.up*.81f,yaw);
            Ground(ground,direction,0);
            meeting=destination;
            return true;
        }
    }
}
