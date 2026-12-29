using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
using AH16N.Airborne;

namespace AH16N.Airborne {
    internal static partial class AirCargo {
        internal static bool PassengerAircraft(Aircraft a)=>a&&
            (Cabin.Find(a)!=null||a.TryGetComponent<Transport>(out var t)&&t.squad);
    }
    internal sealed partial class Person {
        internal void ToBench(Deck d,int i){
            Retire();
            rig.Root.SetParent(d.transform,true);
            rig.InCabin();
            slot=i;on=d;state=State.Seated;transferFrame=Time.frameCount;
            d.aboard++;d.seats[i]=this;
            advancing=false;time=0;
        }
    }
    internal sealed partial class Deck {
        static readonly int[] benchOrder={7,6,2,5,0,3,1,4};
        // A walker owns a kinematic damage proxy. Pushing it through the
        // skid or doorway during pickup can shove even a parked helicopter.
        // Pair only the booked walker's box with this airframe, and undo
        // only exclusions that this ticket acquired on every exit path.
        Collider[] entryPanels;
        System.Collections.Generic.List<Collider>[] entryPairs;
        void BenchContact(Person p,int i,bool entering){
            var box=p.body?p.body.GetComponent<BoxCollider>():null;
            if(!entering){
                var used=entryPairs?[i];
                if(used==null)return;
                SkidRelease deferred=null;
                if(box&&box.enabled)foreach(var c in used){
                    if(SkidRelease.Clear(box,c))continue;
                    if(!deferred&&!box.TryGetComponent(out deferred)){
                        deferred=box.gameObject.AddComponent<SkidRelease>();
                        deferred.walker=box;deferred.pending=new System.Collections.Generic.List<Collider>(4);
                    }
                    deferred.pending.Add(c);
                }
                used.Clear();
                return;
            }
            if(!box||!box.enabled||!plane||!plane.rb)return;
            if(entryPairs==null){
                entryPairs=new System.Collections.Generic.List<Collider>[8];
                entryPanels=plane.GetComponentsInChildren<Collider>(true);
            }
            var pairs=entryPairs[i]??(entryPairs[i]=new System.Collections.Generic.List<Collider>(16));
            if(box.TryGetComponent<SkidRelease>(out var deferredPairs)){
                for(int j=deferredPairs.pending.Count-1;j>=0;j--){
                    var c=deferredPairs.pending[j];
                    if(!c||c.attachedRigidbody!=plane.rb)continue;
                    pairs.Add(c);deferredPairs.pending.RemoveAt(j);
                }
            }
            foreach(var c in entryPanels){
                if(!c||c.isTrigger||!c.enabled||!c.gameObject.activeInHierarchy||c.attachedRigidbody!=plane.rb||
                    Physics.GetIgnoreCollision(box,c))continue;
                Physics.IgnoreCollision(box,c,true);
                pairs.Add(c);
            }
        }
        internal void ClearRunner(Person p,int index){
            // The last walkers can cross a runner as the ship unloads.
            // Transfer their own pairs to the short dismount guard, even
            // if the original seat is reused or the helicopter lifts.
            if(!p.body||!p.body.TryGetComponent<BoxCollider>(out var box)||!box.enabled)return;
            BenchContact(p,index,true);
            var used=entryPairs?[index];
            if(used==null||used.Count==0)return;
            if(!box.TryGetComponent<SkidRelease>(out var guard))guard=box.gameObject.AddComponent<SkidRelease>();
            guard.walker=box;guard.leaving=plane;guard.releaseBy=Time.time+12f;
            if(guard.pending!=null&&guard.pending.Count!=0)used.AddRange(guard.pending);
            guard.pending=used;entryPairs[index]=null;
        }
        internal int OpenBench(){
            int open=0;
            foreach(int i in benchOrder)
                if(seats[i]==null&&(waiting==null||waiting[i]==null)&&owl.Intact(i))open++;
            return open;
        }
        bool CanOwl(Team group,out int need,out float kg){
            need=0;kg=0;
            if(group==null||disposed||!live||!plane||!owl.ReadyToLoad||
                group.faction!=plane.NetworkHQ||group.truck!=null)return false;
            foreach(var p in group.members){
                if(p==null||p.state==State.Gone||p.on==this||p.ride==this)continue;
                if(p.van!=null||p.ride||!p.AbleToBoard(plane,null))return false;
                need++;kg+=p.Weight;
            }
            if(need==0)return group.recall==this;
            int free=group.Offered(OpenBench()-PassengerSeats.Held(plane));
            if(need>free){
                if(need!=group.LiveSeats()||(need=group.Booking(free))==0)return false;
            }
            return true;
        }
        bool InviteOwl(Team group){
            if(!CanOwl(group,out int count,out _))return false;
            if(count==0)return true;
            if(TicketsNeeded(group)>count&&!group.SplitForSeats(count))return false;
            if(waiting==null)waiting=new Person[8];
            // Reserve AA sightlines first, then retain previous latches and
            // fill the cabin. No role, ammunition or health comes from a seat.
            for(int pass=0;pass<2;pass++)foreach(var p in group.members){
                if(p==null||p.on||p.ride||p.state!=State.Field||
                    (p.launcher==TubeRole.Stinger)!=(pass==0))continue;
                int best=-1,score=int.MinValue;
                bool left=plane.transform.InverseTransformPoint(p.point).x<0;
                foreach(int i in benchOrder){
                    if(seats[i]!=null||waiting[i]!=null||!owl.Intact(i))continue;
                    int rank=(owl.Previous(i,p)?3:0)+((i<3||i==7)==left?9:0);
                    if(i==2||i==5)rank+=pass==0?16:-3;
                    // A volunteer can step off before the other passengers.
                    // Prefer a free outer latch over crossing another rider.
                    if(i>=6)rank+=PassengerSeats.Personal?-32:2;
                    if(rank>score){best=i;score=rank;}
                }
                if(best<0){Withdraw(group);return false;}
                waiting[best]=p;p.ride=this;p.ticket=best;
                BenchContact(p,best,true);
                p.queueSide=best<3||best==7?-1:1;
                p.arrange=0;p.enteredFile=false;p.checkQueue=-1;p.ResetLane();
                p.benchGate=p.benchBlocked=0;
                p.until=Time.time+64+(p.point-plane.transform.position).magnitude*.85f;
                reserved++;reservedKg+=p.Weight;
            }
            owl.StartCollection();
            return true;
        }

        internal void BoardBench(float now){
            int left=0,right=0;
            var root=plane.transform;
            foreach(int i in benchOrder){
                var p=waiting[i];if(p==null)continue;
                var g=p.team;
                if(p.ride!=this||g.recall!=this||g.order!=Instruction.Recall||!p.rig.Root||
                    p.state!=State.Field||p.on||p.van!=null||now>p.until||!owl.Intact(i)){
                    if(now>p.until)ExpiredBoarding(p);
                    Forget(i);
                    if(g.recall==this){
                        bool pending=false;
                        foreach(var other in g.members)if(other!=null&&other.ride==this)pending=true;
                        if(!pending){g.recall=null;g.order=Instruction.Hold;}
                    }
                    continue;
                }
                if(!p.ReadyForRamp||!owl.Door(i,out var at))continue;
                int rank=p.queueSide<0?left++:right++;
                // A parked dismount can pin the next rider before the
                // boarding lane. Only a stopped ticket holder yields.
                if(p.Shifting(now)||p.FreeBoardingLane(now))continue;
                if(p.GuideToBench(root,at,now,rank))continue;
                if(rank>0||!owl.FreePassage(i)||!owl.ClearSide(i,now)){
                    var line=at+root.right*(p.queueSide*(1.46f+1.35f*rank));
                    if(Transport.Support(line+V.up*1.15f,2.3f,out var mark,out var n)&&n.y>.87f&&
                        mark.y>WaterManager.GetPositionOnWater(mark).y+.045f)p.ApproachRamp(mark,false,now);
                    continue;
                }
                // The walker's capsule can reach the runner alongside a door
                // before it reaches the centre of the mark. Accept one short
                // step along that runner and start the climb at the actual feet.
                var foot=p.point;
                var offset=foot-at;
                float side=V.Dot(offset,root.right)*p.queueSide;
                if(Abs(offset.y)>.42f||side<-.235f||side>.345f||
                   offset.x*offset.x+offset.z*offset.z>.46f*.46f||p.knee>.2f){
                    p.ApproachRamp(at,true,now);
                    continue;
                }
                Forget(i);
                owl.TakeSeat(i,p,foot,now);
            }
        }
    }
}

namespace AH16N {
    internal sealed partial class Transport {
        internal bool ReadyToLoad=>enlisted&&!active&&CanBoard&&(!collecting||!interrupted);
        internal bool Intact(int i)=>BenchOK(i<3||i==7?0:1);
        internal bool Previous(int i,Person p)=>roster[i].member==p;
        internal bool ClearSide(int i,float now)=>now>=flankAvailable[i<3||i==7?0:1];
        internal void StartCollection(){
            if(collecting)return;
            collecting=true;interrupted=false;parkedCount=team.ammo;
            queryAt=0;flankAvailable[0]=flankAvailable[1]=0;
            Status="BOARDING";
        }
        static bool AvailableOwl(Person p)=>p!=null&&!p.on&&!p.ride&&p.van==null&&
            p.state==State.Field&&p.body&&!p.body.disabled;
        internal void TakeSeat(int i,Person p,V at,float now){
            var seat=roster[i];
            seat.member=p;
            p.ToBench(squad,i);
            squad.Notify("Boarding · "+squad.aboard+" aboard",false);
            seat.health=p.health*100;seat.rounds=p.remainingTubes;
            seat.inFlight=p.tubeFlight;seat.reloadAt=p.readyAgain;
            seat.lastVictim=null;seat.airDraw=seat.airShock=seat.airHeld=0;
            DropTrack(seat);
            SeatPassenger(i,p.rig,seat);
            seat.entry=transform.InverseTransformPoint(at);
            seat.seatTime+=BenchClimbSeconds;
            flankAvailable[i<3||i==7?0:1]=now+seat.seatTime+.055f;
        }
        float contactPause;
        // With a passenger load the four native dampers can overcorrect
        // alternating roll on soft ground. Ease their low-speed response only
        // while an AI Owl is settling or loading. Leave travel, spring rate,
        // friction, flight and all pilot-controlled handling untouched.
        static class Feet {
            internal static readonly HarmonyLib.AccessTools.FieldRef<LandingGear,float> drag=
                HarmonyLib.AccessTools.FieldRefAccess<LandingGear,float>("dampingRate");
        }
        LandingGear[] shoes;
        float[] normalDrag;
        bool groundTrim;
        void GroundDamping(bool on){
            if(groundTrim==on)return;
            if(shoes==null){
                shoes=air.GetComponentsInChildren<LandingGear>(true);
                normalDrag=new float[shoes.Length];
                for(int j=0;j<shoes.Length;j++){
                    var g=shoes[j];
                    if(!g||!g.name.StartsWith("Fixed skid ",System.StringComparison.Ordinal)){shoes[j]=null;continue;}
                    normalDrag[j]=Feet.drag(g);
                }
            }
            groundTrim=on;
            for(int j=0;j<shoes.Length;j++)
                if(shoes[j])Feet.drag(shoes[j])=normalDrag[j]*(on?.64f:1f);
        }
        void RecallOwl(float delta){
            if(!ValidKit||!deck||!enlisted){
                if(watching)ForgetCapture();
                if(squad.reserved>0)squad.Withdraw();
                if(collecting)StopPickup(true);
                return;
            }
            float now=Time.time;
            if(watching&&deck.RailsDown==0&&air.radarAlt>1.8f)ForgetCapture();
            if(regroup){
                var field=regroup;ForgetCapture();
                if(CanBoard&&field.CurrentHQ==air.NetworkHQ&&InField(field,transform.position))canCollect=true;
            }
            float dt=Min(.1f,delta);
            if(!collecting&&!canCollect){
                if(deck.RailsDown==0&&air.radarAlt>1.8f&&team.ammo<8)clearTime+=dt;
                else clearTime=0;
                if(clearTime>=.8f)canCollect=true;
                return;
            }
            if(!CanBoard){
                // A brief weight shift while a passenger climbs aboard must not
                // cancel every other ticket. Never board during this pause.
                if(collecting&&!interrupted&&squad.reserved>0&&contactPause<.56f&&
                    (deck.RailsDown>0||deck.BothSupported)&&air.transform.up.y>.98f&&
                    air.rb.linearVelocity.sqrMagnitude<.36f&&Abs(air.rb.linearVelocity.y)<.16f&&
                    air.rb.angularVelocity.sqrMagnitude<.04f){
                    contactPause+=dt;return;
                }
                contactPause=0;
                if(squad.reserved>0)squad.Withdraw();
                if(collecting)StopPickup(true);
                landTime=0;return;
            }
            contactPause=0;landTime+=dt;
            if(now<queryAt)return;
            queryAt=now+.14f;
            if(canCollect&&landTime>.73f&&now>=lockout&&!interrupted&&!squad.mapBoarding){
                foreach(var seat in roster){
                    var p=seat.member;
                    if(!AvailableOwl(p)||p.team==null||p.team.order!=Instruction.Hold||
                        p.team.goal.priority||p.team.inbound!=null||p.team.origin!=air||
                        (p.point-transform.position).sqrMagnitude>PickupRadius*PickupRadius)continue;
                    bool local=true;
                    foreach(var q in p.team.members)
                        if(q!=null&&q.state!=State.Gone&&!q.on&&(!AvailableOwl(q)||
                            (q.point-transform.position).sqrMagnitude>PickupRadius*PickupRadius))local=false;
                    if(local&&p.team.LiveSeats()<=squad.OpenBench())p.team.Send(Instruction.Recall,squad,default);
                }
            }
            if(!collecting)return;
            Status="BOARDING";
            if(squad.reserved>0)squad.BoardBench(now);
            if(squad.reserved==0&&!AnyClimbing())StopPickup(false);
        }
    }
    internal sealed partial class Rider {
        void BenchEquipment(V gun,Q gunRot,float ready,float sling){
            V pelvis=poseP[1];Q torso=poseR[1];
            if(native)TinyProp(ref joints[3],pelvis,torso);else Bone(3,pelvis,torso);
            kit.body.SetLocalPositionAndRotation(pelvis,torso);
            if(seatBelt)AirObjects.Set(kit.belt,seatBelt=false);
            V grip=gun+gunRot*V.Lerp(new V(.026f,.13f,.04f),new V(.023f,-.113f,.078f),ready);
            Q rot=gunRot*Q.Euler(-90,0,0);
            kit.weapon.SetLocalPositionAndRotation(grip,rot);
            kit.Secure(sling,pelvis,torso,grip,rot);
            kit.Present(pelvis,torso,grip,rot);
        }
    }
}
