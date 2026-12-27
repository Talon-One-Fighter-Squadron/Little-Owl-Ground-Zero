using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
using static AH16N.Airborne.Person;

namespace AH16N.Airborne {
    internal sealed partial class Team {
        // A two-place cab can take a pair. Keep the gun and support together,
        // including their current magazine and the identity of the spare carrier.
        // The other pair appears on the map with its own orders. Never clone men.
        internal Team remnant,leadPair;
        int previousCall;
        string call;
        internal int MapKey=>((leadPair??this).id+1)*3+(leadPair!=null?2:detached?1:0);
        internal static string TeamName(int key)=>(key/3).ToString("00")+(key%3==2?"B":key%3==1?"A":"");
        internal string Callsign{
            get{
                int k=MapKey;
                if(k!=previousCall){call=TeamName(k);previousCall=k;}
                return call;
            }
        }
        float linkAfter;
        internal bool detached;
        Team(int number,Team founder){
            id=number;faction=founder.faction;origin=founder.origin;
            leadPair=founder;order=Instruction.Hold;
        }
        internal int LiveSeats(){
            int n=0;
            foreach(var p in members)if(p!=null&&p.state!=State.Gone)n++;
            return n;
        }
        internal bool SplitCab(){
            if(LiveSeats()<=2)return true;
            if(detached||leadPair!=null)return false;
            var f=Flight.action;
            if(remnant==null){remnant=new Team(f.groups.Count,this);f.groups.Add(remnant);}
            if(remnant.LiveSeats()!=0)return false;
            int bits=0,n=0;
            for(int pass=0;pass<2&&n<2;pass++)for(int i=0;i<4&&n<2;i++){
                var p=members[i];if(p==null||p.state==State.Gone||(bits&(1<<i))!=0)continue;
                if(pass==0&&p.crew==null)continue;
                bits|=1<<i;n++;
            }
            if(n<2)return false;
            for(int i=0;i<4;i++){
                var p=members[i];
                if((bits&(1<<i))!=0||p==null||p.state==State.Gone)continue;
                remnant.members[i]=p;members[i]=null;p.team=remnant;
            }
            guide=remnant.guide=null;
            remnant.origin=origin;
            remnant.formed=true;
            remnant.BeginOrder(Instruction.Hold,null,default);
            detached=true;f.splitPairs.Add(this);linkAfter=Time.time+4.3f;
            return true;
        }
        internal void RegroupCab(float now){
            if(!detached||now<linkAfter||remnant==null)return;
            linkAfter=now+.82f;
            if(inbound!=null||remnant.inbound!=null||truck!=null||remnant.truck!=null||order!=Instruction.Hold||remnant.order!=Instruction.Hold||
               goal.priority||remnant.goal.priority||working||remnant.working)return;
            V first=default;int n=0;
            for(int i=0;i<4;i++){
                var p=members[i]??remnant.members[i];if(p==null||p.state==State.Gone)continue;
                if(!Valid(p)||p.collect!=null||p.vaulting||p.van!=null||p.ride)return;
                if(n++==0)first=p.point;
                else if((first-p.point).sqrMagnitude>10f*10f)return;
            }
            for(int i=0;i<4;i++){
                var p=remnant.members[i];if(p==null)continue;
                p.team=this;members[i]=p;remnant.members[i]=null;
            }
            detached=false;guide=remnant.guide=null;
            BeginOrder(Instruction.Hold,null,default);
        }
    }
    internal sealed partial class Truck {
        internal readonly MotorLayout layout;
        internal bool Tray=>layout.entry==MotorLayout.Entry.Tray;
        internal bool Rail=>layout.entry==MotorLayout.Entry.Rail;
        internal HatchDock door;
        internal float height;
        float sampleRoad=-1;
        bool clearPath;
        Person queue;
        float queueUntil;
        readonly Transform[] steps=new Transform[5];
        internal static int OpenSeats(GroundVehicle v){
            if(!CanOffer(v))return 0;
            int n=MotorLayout.Match(v.definition.jsonKey).count;
            var f=Flight.action;
            if(f&&f.Incoming(v)!=null)return 0;
            if(f)foreach(var w in f.trucks)if(w.mount==v){
                if(w.Trip||w.door!=null&&w.door.Failed)return 0;
                for(int i=0;i<2;i++)if(w.row[i]!=null)n-=Min(4,w.layout.count);
                break;
            }
            return Max(n,0);
        }
        internal V TailSeat(int k){
            // Step clear of the tracks. Outermost rail centers sit inside the
            // width of the existing hull, with feet hanging behind the transom.
            float x=(k-(layout.count-1)*.5f)*(layout.count==4?.842f:1.26f);
            return layout.sill+new V(x,0,-.451f);
        }
        internal V Axis=>Flat(root.rotation*(layout.inward*V.back)).normalized;
        internal V Toe=>root.TransformPoint(layout.From(new V(0,-height,-layout.reach-.39f)));
        internal static bool Landing(V at,out V ground){
            return Transport.Support(at+V.up*.43f,2.93f,out ground,out var normal)&&
                   ground.y>Datum.LocalSeaY+.08f&&normal.y>.901f&&Footing.Room(ground,.344f);
        }
        bool WayClear(V from,V to){
            int mask=PhysicsLayers.StaticsMask|PhysicsLayers.CockpitAndExternalMask;
            int n=Physics.OverlapCapsuleNonAlloc(from,to,.401f,overlap,mask,QueryTriggerInteraction.Ignore);
            return ClearOfOthers(n);
        }
        bool ClearOfOthers(int n){
            if(n>=overlap.Length)return false;
            for(int i=0;i<n;i++){
                var c=overlap[i];if(!c||c.attachedRigidbody==mount.rb||c.transform.IsChildOf(root))continue;
                if(c.TryGetComponent<Container>(out var unit)&&Flight.PassengerIn(unit,this))continue;
                return false;
            }
            return true;
        }
        // The centre aisle can be clear even when the outer edge of a moving
        // door would catch a post. Include its full arc and the LCV spare.
        // Reuse the boarding buffer only during the stopped gate check.
        bool DoorSpace(){
            bool doorHinge=layout.Side||layout.split||layout.SpareDoor;
            float span=layout.span,tail=layout.SpareDoor?.51f:layout.split?.188f:.096f;
            float depth=doorHinge?(layout.split?span*.5f:span)+Max(0,layout.slope*layout.high)+.085f:layout.high+.07f;
            float halfWidth=span*.5f+(layout.split?tail:tail*.5f);
            float centre=layout.split?0:tail*.5f;
            var at=layout.From(new V(centre,layout.high*.505f,-.5f*depth));
            int n=Physics.OverlapBoxNonAlloc(root.TransformPoint(at),
                new V(halfWidth,layout.high*.481f,depth*.5f),overlap,root.rotation*layout.inward,
                PhysicsLayers.StaticsMask|PhysicsLayers.CockpitAndExternalMask,QueryTriggerInteraction.Ignore);
            return ClearOfOthers(n);
        }
        bool DockSpace(){
            if(!layout.Inside)return true;
            var sill=root.TransformPoint(layout.sill);
            V end=root.TransformPoint(layout.From(new V(0,0,-layout.reach)));
            if(!Landing(end,out var floor))return false;
            height=-layout.To(root.InverseTransformPoint(floor)).y;
            // Twin vertical doors need no floor sweep. Low curb exits are safe
            // only if the door volume and the walkway to the curb are both clear.
            if(height<(layout.split?.115f:.205f)||height>1.95f)return false;
            if(height<.205f){
                V walk=Flat(end-sill);
                for(int i=1;i<4;i++){
                    var probe=sill+walk*(i*.25f);
                    if(!Transport.Support(probe+V.up*.264f,1.02f,out var support,out var normal)||
                        normal.y<.901f||layout.To(root.InverseTransformPoint(support)).y>-.061f)return false;
                }
            }
            var axis=Axis;
            var stop=end+axis*.46f;
            if(!Landing(stop,out var feet)||Abs(floor.y-feet.y)>.26f)return false;
            return WayClear(sill+V.up*.717f+axis*.71f,feet+V.up*.84f+axis*.66f)&&DoorSpace();
        }
        internal bool TailSpace(int k,out V ground,float extra=0){
            return RailStep(k,extra,0,out ground);
        }
        // Probe the pad below the rail first. At a curb, use a short step
        // along the rail only if the full landing and the arc are clear.
        bool RailStep(int k,float extra,float across,out V ground){
            V at=root.TransformPoint(TailSeat(k));V s=at+Axis*(.71f+extra)+Flat(root.right).normalized*across;
            if(!Landing(s,out ground)||!WayClear(at+Axis*.135f+V.up*.38f,ground+V.up*1.01f+Axis*.55f))return false;
            float rise=at.y-ground.y;
            return rise>.53f&&rise<1.36f;
        }
        internal bool StartTransit(Team g){
            int r=0;
            if(row[0]!=null){
                if(row[1]!=null||layout.count<8)return false;
                r=1;
            }
            if(door!=null&&door.Failed||layout.Inside&&!DockSpace())return false;
            if(Rail)for(int i=0;i<layout.count;i++)if(!TailSpace(i,out _))return false;
            if(layout.count==2&&!g.SplitCab())return false;
            row[r]=g;g.truck=this;g.bench=r;g.dismount=false;g.onward=default;
            g.BeginOrder(Instruction.Ride,null,default);
            int seat=4*r;
            int assignedDoor=0;
            float far=0;
            foreach(var p in g.members){
                if(p==null||p.state==State.Gone)continue;
                p.van=this;p.baySeat=seat++;p.arrange=p.checkQueue=-1;p.ResetLane();
                if(door!=null){
                    int half=V.Dot(p.point-Toe,V.Cross(V.up,Axis))<0?0:1;
                    int preferred=half;
                    if((assignedDoor&(1<<preferred))!=0)preferred+=2;
                    if((assignedDoor&(1<<preferred))!=0){
                        preferred=1-half;
                        if((assignedDoor&(1<<preferred))!=0)preferred+=2;
                    }
                    assignedDoor|=1<<preferred;
                    p.baySeat=4*r+preferred;
                }
                far=Max(far,(p.point-root.position).magnitude);
            }
            g.roadDeadline=Time.time+Min(297,89+far*.91f);
            if(!mount.GetHoldPosition()){
                mount.SetHoldPosition(true,true);locked=true;
            }
            FitRails();
            check=sampleRoad=0;return true;
        }
        void FitRails(){
            if(Rail&&!steps[4]){
                string kit=mount.definition.jsonKey;
                string brace=kit=="MBT"?"TypeBrace":kit=="MBT1"?"SpearBrace":kit=="SPAAG1"?"AeroBrace":"AnvilBrace";
                steps[4]=AirObjects.Attach(brace,root,layout.sill);
            }
            if(Rail)for(int k=0;k<layout.count;k++){
                if(steps[k])continue;
                var seatPad=AirObjects.Attach("RiderRail",root,TailSeat(k));
                seatPad.localRotation=Q.Euler(0,180,0);
                steps[k]=seatPad;
            }
        }
        void StopTransit(){
            for(int i=0;i<steps.Length;i++)if(steps[i])Object.Destroy(steps[i].gameObject);
            door?.Release();door=null;
        }
        // Seats are chosen as a person crosses the toe. A late-arriving file
        // never needs to walk through someone sitting next to the threshold.
        // Field baySeat is a queue lane only. It becomes a seat here.
        internal bool Enter(Person p){
            if(!door.Clear||p!=queue)return false;
            int mask=0;
            foreach(var group in row){
                if(group==null)continue;
                foreach(var man in group.members){
                    if(man==null||man.van!=this||man.state==State.Gone||man.state==State.Field)continue;
                    if(man.state==State.Alight||man.state==State.Mount&&
                        Depth(man)<-layout.reach-.39f+1.33f)return false;
                    mask|=1<<man.baySeat;
                }
            }
            for(int n=0;n<layout.count;n++)if((mask&(1<<n))==0){
                p.baySeat=n;
                queue=null;
                return true;
            }
            return false;
        }
        float Depth(Person p)=>layout.To(root.InverseTransformPoint(p.rig.Root.position)).z;
        bool AisleClear(Person p){
            float depth=door.Chair(p.baySeat).z;
            foreach(var group in row){
                if(group==null)continue;
                foreach(var man in group.members){
                    if(man==null||man.van!=this)continue;
                    if(man.state==State.Mount||man.state==State.Alight&&
                        (man.time<1.12f||Depth(man)>depth-1.28f))return false;
                }
            }
            return true;
        }
        void PrepareHatch(float now,float dt,bool stopped){
            if(door==null||door.Failed)return;
            // With the transport sealed the people still ride with its body.
            // Skip ground queries, panel movement and gate arbitration in transit.
            if(door.Closed){
                bool work=false;
                foreach(var group in row)if(group!=null&&(group.dismount||!group.OnRoad)){work=true;break;}
                if(!work){queue=null;return;}
            }
            if(now>=sampleRoad){
                sampleRoad=now+.18f;
                clearPath=stopped&&DockSpace();
            }
            // A person in the opening owns it until they are clear, even if
            // the default ground AI receives an unrelated move order.
            Person nearest=null,off=null;
            bool usingGate=false,leaving=false;
            float best=1e8f;
            V toe=Toe;
            foreach(var group in row){
                if(group==null)continue;
                foreach(var man in group.members){
                    if(man==null||man.van!=this||man.state==State.Gone)continue;
                    if(man.state==State.Mount||man.state==State.Alight){
                        usingGate=true;leaving|=man.state==State.Alight;continue;
                    }
                    if(group.dismount&&man.state==State.Road&&now>=man.roadRelease){
                        if(off==null||man.baySeat>off.baySeat)off=man;
                    }else if(man.state==State.Field&&!group.dismount&&man.ReadyForRamp){
                        float dist=Flat(man.point-toe).sqrMagnitude;
                        if(man==queue&&now<queueUntil)dist*=.034f;
                        if(dist<best){best=dist;nearest=man;}
                    }
                }
            }
            bool enabled=stopped&&clearPath;
            var next=!enabled?null:off!=null?(AisleClear(off)?off:null):leaving?null:nearest;
            if(next!=queue){queue=next;queueUntil=now+5;}
            door.Tick(usingGate||enabled&&(off!=null||nearest!=null&&Flat(nearest.point-toe).sqrMagnitude<9.1f*9.1f),height,dt);
        }
        // A wheel can be on the verge with the toe of the ramp at a
        // curb. Look for a clear step within the width of the doorway.
        bool RailExit(Person p,out V landing){
            for(int i=0;i<9;i++){
                float ahead=i==0?.315f:i==1?.078f:i==2?.478f:i<5?.286f:i<7?.032f:.446f;
                float side=i<3?0:((i&1)==1?1:-1)*(i<5?.218f:.241f);
                if(!RailStep(p.baySeat,ahead,side,out var exit)||
                    !TerrainFit.Free(exit,p,null,.746f)||!p.ExitClear(exit))continue;
                landing=exit;return true;
            }
            landing=default;return false;
        }
        bool WalkOff(Person p,out V landing){
            V axis=Axis,toe=Toe;
            V right=V.Cross(V.up,axis);
            for(int i=0;i<7;i++){
                float along=i==0?.487f:i<3?.496f:i<5?.764f:.284f;
                float across=i==0?0:(i%2==1?1:-1)*(i<3?.212f:.257f);
                V dest=toe+axis*along+right*across;
                if(!Landing(dest+V.up*.24f,out var exit)||Abs(exit.y-toe.y)>.37f||
                   !TerrainFit.Free(exit,p,null,.79f)||!p.ExitClear(exit))continue;
                landing=exit;return true;
            }
            landing=toe+axis*.487f;return false;
        }
        void Transit(Person p,Team group,float now){
            if(door!=null){
                if(p.state==State.Field){
                    if(p!=queue){
                        p.HoldForTurn(now);return;
                    }
                    V toe=Toe;
                    if(Landing(toe+V.up*.24f,out var foot))p.ApproachTruck(foot,now);
                }else if(p==queue&&p.state==State.Road&&door.Clear&&group.dismount){
                    if(WalkOff(p,out var ground))p.GetOff(ground,now);
                    else ClearApron(p,ground,Axis);
                }
            }else if(Rail){
                if(p.state==State.Field){
                    // Settle on the apron first when the suspension compresses
                    // or another rider briefly interrupts the last step.
                    if(TailSpace(p.baySeat,out var edge)||TailSpace(p.baySeat,out edge,.226f)||
                       TailSpace(p.baySeat,out edge,-.214f)||
                       RailStep(p.baySeat,-.134f,.167f,out edge)||RailStep(p.baySeat,-.134f,-.167f,out edge))p.ApproachTruck(edge,now);
                    else if(Landing(root.TransformPoint(TailSeat(p.baySeat))+Axis*2.46f,out var wait)&&
                            Flat(wait-p.point).sqrMagnitude>1.76f*1.76f&&now>=p.arrange&&!p.Shifting(now)){
                        p.arrange=now+.278f;p.Travel(wait,now,false,false,true);
                    }
                }
                else if(p.state==State.Road&&group.dismount&&now>=p.roadRelease){
                    if(RailExit(p,out var ground))p.GetOff(ground,now);
                    else ClearApron(p,root.TransformPoint(TailSeat(p.baySeat))+Axis,Axis);
                }
            }
        }
    }
    internal sealed partial class Person {
        internal void HoldForTurn(float now){
            if(!ReadyForRamp||now<arrange||Shifting(now))return;
            if(AroundTruck(now))return;
            var toe=van.Toe;
            float s=(baySeat&1)==0?-1:1;
            V x=V.Cross(V.up,van.Axis);
            var at=toe+van.Axis*(1.22f+1.33f*(baySeat/2))+x*(s*1.58f);
            float d=Flat(at-point).sqrMagnitude;
            if(d>.53f*.53f||Flat(point-toe).sqrMagnitude<1.26f*1.26f){
                if(Truck.Landing(at+V.up*.464f,out var where))Travel(where,now,d>512,false,true);
            }else{
                meeting=boots;advancing=false;prefer=Flat(toe-point).normalized;
            }
            arrange=now+.436f+.057f*Abs(Sin(seed));
        }
    }
}
