using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
using static AH16N.Airborne.Person;

namespace AH16N.Airborne {
    // A detail can request one side of a stationary open truck. This never
    // substitutes a prefab or commandeers a passing / occupied vehicle.
    internal sealed partial class Team {
        internal Truck truck;
        internal int bench;
        internal float roadDeadline;
        internal bool dismount;
        internal Goal onward;
        internal bool MountTruck(GroundVehicle v){
            var f=Flight.action;
            if(!f||truck!=null||!Truck.CanOffer(v)||v.NetworkHQ!=faction||!Truck.Still(v))return false;
            int count=0;float x=0;
            foreach(var p in members){
                if(p==null||p.state==State.Gone)continue;
                if(!FieldEligible(p)||!FieldMedical.Ready(p)||p.ride||p.van!=null||p.collect!=null||p.vaulting||
                   Flat(p.point-v.transform.position).sqrMagnitude>walkLimit*walkLimit)return false;
                count++;x+=v.transform.InverseTransformPoint(p.point).x;
            }
            if(count==0)return false;
            Truck carrier=null;
            foreach(var unit in f.trucks)if(unit.mount==v){carrier=unit;break;}
            if(carrier==null)carrier=new Truck(v);
            bool alreadyWaiting=PassengerSeats.Held(v)>0;
            if(!carrier.Reserve(this,x>0?1:0)){
                if(!alreadyWaiting)PassengerSeats.Clear(v);
                if(!f.trucks.Contains(carrier))carrier.Reset();
                return false;
            }
            personalRide=PassengerSeats.Personal;
            if(!f.trucks.Contains(carrier))f.trucks.Add(carrier);
            f.NoticeHull(v);
            return true;
        }
        internal bool OnRoad {
            get {
                if(truck==null&&!remoteRide||dismount)return false;
                bool any=false;
                foreach(var p in members){
                    if(p==null||p.state==State.Gone)continue;
                    if(p.van!=truck||p.state!=State.Road)return false;
                    any=true;
                }
                return any;
            }
        }
    }
    internal sealed partial class Flight {
        internal static bool PassengerIn(Container b,Truck wagon)=>action&&action.outboard.TryGetValue(b,out var p)&&p.van==wagon;
        internal readonly List<Truck> trucks=new List<Truck>(4);
        void WheelTick(float now,float dt){
            for(int i=trucks.Count-1;i>=0;i--){
                var wagon=trucks[i];
                if(wagon.Tick(now,dt))continue;
                wagon.ClearRamp(now);wagon.Reset();trucks.RemoveAt(i);
            }
        }
    }
    internal sealed partial class Truck {
        internal readonly GroundVehicle mount;
        internal readonly Transform root;
        // Passenger groups and physical seats have independent lifetimes. Two
        // groups cover a normal full load. Grow only for mixed survivors.
        internal Team[] row=new Team[2];
        int EmptyGroup(){
            for(int n=0;n<row.Length;n++)if(row[n]==null)return n;
            int old=row.Length;
            // A casualty can free a seat before the manifest's next sweep.
            // Do not overrun the bounded group list in that short interval.
            if(old>=8)return -1;
            System.Array.Resize(ref row,Min(8,old*2));
            return old;
        }
        int Reserved(out int mask){
            mask=0;int count=0;
            foreach(var group in row)if(group!=null)foreach(var p in group.members){
                if(p==null||p.state==State.Gone||p.van!=this)continue;
                count++;
                mask|=1<<(p.baySeat+(Tray?4*p.bedSide:0));
            }
            return count;
        }
        int Vacancies=>Max(0,layout.count-Reserved(out _));
        static int CountBits(int mask){
            int n=0;while(mask!=0){mask&=mask-1;n++;}return n;
        }
        readonly Collider[] panels;
        readonly FactionHQ side;
        readonly bool longBed;
        readonly float floor,front;
        internal int boarded;
        SeatSupply supplies;
        internal float mass;
        internal V lean;
        V lastVelocity;
        float check,stillSince=-1,braking=-1;
        bool assigned,locked,advancing,driving;
        GlobalPosition dest;
        // Native mobile artillery clears its route once a second while
        // emplaced. Keep the passengers' own request until the gun releases.
        readonly MobileArtilleryAI artillery;
        static readonly System.Reflection.FieldInfo artilleryState=
            HarmonyLib.AccessTools.Field(typeof(MobileArtilleryAI),"currentState");
        bool gunWait,blocked;
        float gunCheck,roadStart;
        int shiftCount;
        float closestLeg,closerAt,probeAt,shortcutAt;
        float departRange;
        int headingBias;
        float tiltedSince=-1;
        bool lastMile,walkCorner;
        GlobalPosition nextCorner;
        bool ShortApproach(float now,float range){
            // If the native driver keeps circling an unapproachable
            // hillside, try a dry, walkable final leg from this bank.
            // Never apply it mid-bridge, to an active threat, or to a
            // hold/revised order. The original squad goal stays intact.
            if(range<closestLeg-6){closestLeg=range;closerAt=now;}
            // A driver making a second pass on a winding mountain road can cross
            // a steep embankment before a full circling timeout has elapsed.
            bool slipping=range>closestLeg+8.5f&&closestLeg<162f&&(shiftCount>0||departRange>range+48);
            if(closestLeg>210||now-closerAt<(slipping?3.25f:16f)||now<probeAt||mount.GetHoldPosition()||
               root.up.y<.975f||destination.target||braking>=0||range<12||
               driver!=null&&driver.IsOnBridge())return false;
            probeAt=now+(shiftCount>0?.82f:1.45f);
            var v=mount.rb.linearVelocity;
            V p=root.position;
            V stop=p+V.ClampMagnitude(Flat(v)*.53f,11f);
            V goal=destination.At;
            float reach=destination.field&&destination.field.SavedAirbase!=null?
                Min(195,destination.field.SavedAirbase.CaptureRange*.61f):195;
            if(Flat(stop-goal).sqrMagnitude>reach*reach)return false;
            if(!LandingRoutes.Parking(stop,out var safe)&&
               (shiftCount==0||!LandingRoutes.SupportedBay(stop,root.forward,mount.definition.length,out safe)))return false;
            bool pass=LandingRoutes.FootPass(safe,goal);
            if(destination.field&&!pass)return false;
            if(!destination.field&&(!pass||!LandingRoutes.WalkIn(safe,goal))){
                if(LandingRoutes.FootTurn(safe,goal,dest.ToLocalPosition(),out var via)){
                    walkCorner=roadEnd=true;nextCorner=via.ToGlobalPosition();return true;
                }
                // The driver may have stopped below a road cut. Try the bank with a walkable exit.
                if(now-closerAt>=16f&&shiftCount<2&&SeekShoulder(true,true))roadEnd=true;
                return false;
            }
            roadEnd=true;
            return true;
        }
        bool WaitingForGun(float now){
            if(!artillery||artilleryState==null)return false;
            if(gunWait){
                if(mount.GetHoldPosition()||Flat(mount.GetDestination()-dest).sqrMagnitude>1){
                    gunWait=driving=false;return true;
                }
                if(now<gunCheck)return true;
            }
            if(artilleryState.GetValue(artillery)?.ToString()!="Attack"){
                gunWait=false;return false;
            }
            if(!gunWait){
                dest=mount.GetDestination();
                if(mount.GetHoldPosition())mount.SetHoldPosition(false);
                locked=false;gunWait=true;
                roadStart=now;
            }
            if(now-roadStart>132){gunWait=driving=false;blocked=true;}
            gunCheck=now+.47f;
            return true;
        }
        Goal destination;
        Team[] waitingExit;
        void NoteExit(Team team,float now){
            if(team.onward.field)foreach(var other in row){
                if(other==null||!other.dismount||other.onward.field!=team.onward.field)continue;
                if(waitingExit==null)waitingExit=new Team[8];
                for(int k=0;k<waitingExit.Length;k++)if(waitingExit[k]==null){
                    waitingExit[k]=team;team.releaseBarrier=now+18;break;
                }
                return;
            }
            if(waitingExit==null)return;
            for(int k=0;k<waitingExit.Length;k++){
                var prior=waitingExit[k];if(prior==null)continue;
                if(prior.releaseBarrier>0){prior.regroupAt=0;prior.releaseBarrier=0;}
                waitingExit[k]=null;
            }
        }
        GlobalPosition motorGoal,priorOrder;
        readonly PathfindingAgent driver;
        static readonly System.Reflection.FieldInfo navigation=HarmonyLib.AccessTools.Field(typeof(GroundVehicle),"pathfinder");
        internal static PathfindingAgent DriverOf(GroundVehicle v)=>navigation?.GetValue(v) as PathfindingAgent;
        static readonly System.Reflection.FieldInfo currentSpan=HarmonyLib.AccessTools.Field(typeof(PathfindingAgent),"currentRoad");
        RoadPathfinding.Road queuedDeck;
        bool queueBridge,wasHolding;
        internal bool roadEnd,routeRejected;
        internal bool Trip=>advancing||driving;
        readonly string passengerLabel;
        // Reuse the hatch sampling result. A blocked exit must not be
        // presented as an unloading countdown that will never finish.
        internal bool ExitBlocked=>door!=null&&!offload&&stillSince>=0&&Time.time-stillSince>.85f&&
            (door.Failed||!clearPath&&door.Closed&&sampleRoad>Time.time);
        internal string Label(Team g)=>offload?"Parking":g.dismount?(ExitBlocked?"Exit blocked":"Unloading"):g.OnRoad?
            (gunWait?"Guns busy":blocked?"Stopped":advancing?(roadEnd?"To drop-off":"En route"):driving?(queueBridge?"Crossing":"Waiting"):passengerLabel):"Boarding";
        internal static bool CanOffer(GroundVehicle v){
            if(!v||v.disabled||!v.definition||!v.rb||v.IsSlung()||(!v.IsServer||!v.UnitCommand)&&!AirNetwork.Client)return false;
            var code=v.definition.jsonKey;
            return MotorLayout.Match(code)!=null;
        }
        // Ramp deployment can leave the native drive script asleep until
        // the aircraft taxis away. Test actual support at pick and reservation
        // time, without waking the driver or sampling physics on map refresh.
        internal static bool OnRoadSurface(GroundVehicle v){
            if(!v||!v.definition||!v.gameObject.activeInHierarchy)return false;
            V p=v.transform.position;
            float h=Clamp(Abs(v.definition.spawnOffset.y)+.55f,1.32f,1.98f);
            return Transport.Support(p+V.up*.2f,h+.2f,out var floor,out _)&&
                floor.y<p.y+.04f&&floor.y>WaterManager.GetPositionOnWater(floor).y+.035f;
        }
        internal static bool Still(GroundVehicle v)=>v.transform.up.y>.957f&&v.rb.linearVelocity.sqrMagnitude<.43f*.43f&&v.rb.angularVelocity.sqrMagnitude<.057f;
        Truck(GroundVehicle v,MotorLayout fit){
            mount=v;root=v.transform;side=v.NetworkHQ;layout=fit;
            longBed=v.definition.jsonKey=="HLT-L";
            // Local heights measured at the rim of the two stock trays.
            floor=longBed?.719f:.279f;
            front=longBed?-.338f:.617f;
        }

        // Check the actual stopped vehicle, before opening or replacing its
        // hatch. Suspension, road camber and nearby banks affect the step.
        internal static bool CanReceive(GroundVehicle v,MotorLayout fit,int passengers){
            var test=new Truck(v,fit);
            if(fit.Inside)return test.DockSpace();
            if(test.Rail){
                for(int k=0;k<fit.count;k++)if(!test.TailSpace(k,out _))return false;
                return true;
            }
            if(!test.Tray||!test.ClearTop())return false;
            for(int r=0;r<2;r++)for(int k=0;k<4;k++)
                if(test.Room(r,k,out _)&&--passengers==0)return true;
            return false;
        }

        internal Truck(GroundVehicle v):this(v,MotorLayout.Match(v.definition.jsonKey)){
            driver=DriverOf(v);
            if(v.definition.jsonKey=="Truck2-MLRS"||v.definition.jsonKey=="HLT-MART")
                artillery=v.GetComponentInChildren<MobileArtilleryAI>(true);
            passengerLabel=(layout.Inside?"In ":"On ")+MotorLayout.Family(v.definition.jsonKey);
            if(layout.Inside)door=new HatchDock(v);
            panels=v.GetComponentsInChildren<Collider>();
            lastVelocity=v.rb.linearVelocity;
        }
        internal static int SignX(int r)=>r==0?-1:1;
        internal V Edge(int r,int k)=>new V(SignX(r)*1.312f,floor,front-1.48f*k);
        internal Q Facing(int r)=>Q.Euler(0,90*SignX(r),0);
        internal bool Room(int r,int k,out V foot,float extra=0,float step=0){
            int s=SignX(r);
            var rim=root.TransformPoint(Edge(r,k));
            V reach=rim+root.right*(s*(.612f+extra))+root.forward*step;
            if(!Transport.Support(reach+.16f*V.up,2.44f,out foot,out var n)||n.y<.894f||
               foot.y<Datum.LocalSeaY+.105f||rim.y-foot.y<1.17f||rim.y-foot.y>1.96f)return false;
            return Footing.Room(foot,.33f)&&Footing.Room(rim+root.right*(s*.11f),.46f);
        }
        static readonly Collider[] overlap=new Collider[24];
        bool ClearTop(){
            int n=Physics.OverlapBoxNonAlloc(root.TransformPoint(new V(0,floor+.68f,front-2.22f)),
                new V(1.293f,.535f,2.77f),overlap,root.rotation,ray|PhysicsLayers.CockpitAndExternalMask,QueryTriggerInteraction.Ignore);
            return ClearOfOthers(n);
        }
        internal bool Reserve(Team g,int preferred){
            if(Trip||layout==null)return false;
            if(!PassengerSeats.Personal&&PassengerStop)PassengerSeats.Refresh(mount,Vacancies,true);
            if(!Tray)return StartTransit(g);
            int demand=g.LiveSeats();
            int space=g.Offered(layout.count-Reserved(out int used)-PassengerSeats.Held(mount));
            if(space<=0||demand<=0||!ClearTop())return false;
            // Keep a group on its nearest clear side when possible. Only
            // straddle the bed if neither side alone fits the survivors.
            int open=0;
            for(int j=0;j<2;j++){
                int side=preferred^j,available=0;
                for(int k=0;k<4;k++){
                    int flag=1<<(4*side+k);
                    if((used&flag)==0&&Room(side,k,out _))available|=flag;
                }
                if(CountBits(available)>=Min(demand,space)){open=available;break;}
                open|=available;
            }
            if(CountBits(open)<Min(demand,space))return false;
            int placeInList=EmptyGroup();
            if(placeInList<0||!g.SplitForSeats(space))return false;
            row[placeInList]=g;g.truck=this;g.dismount=false;g.onward=default;
            g.BeginOrder(Instruction.Ride,null,default);
            float far=0;bool first=true;
            foreach(var p in g.members){
                if(p==null||p.state==State.Gone)continue;
                var at=root.InverseTransformPoint(p.point);
                int place=0;float best=float.MaxValue;
                for(int k=0;k<8;k++){
                    if((open&(1<<k))==0)continue;
                    float d=(at-Edge(k/4,k%4)).sqrMagnitude;
                    if(d<best){place=k;best=d;}
                }
                open&=~(1<<place);
                p.van=this;p.bedSide=place/4;p.baySeat=place%4;
                if(first){g.bench=p.bedSide;first=false;}
                p.arrange=p.checkQueue=-1;p.ResetLane();
                far=Max(far,at.magnitude);
            }
            g.roadDeadline=Time.time+Min(250,55+far*.84f);
            if(!mount.GetHoldPosition()){
                mount.SetHoldPosition(true,true);locked=true;
            }
            check=0;return true;
        }
        void QueueTray(Team g){
            // Swap only unclaimed foot positions. A pair approaching around
            // opposite corners can reach the tray in the reverse of seat order.
            for(int i=0;i<4;i++){
                var a=g.members[i];
                if(a==null||a.van!=this||a.state!=State.Field)continue;
                V p=root.InverseTransformPoint(a.point);
                if(p.x*SignX(a.bedSide)<1.3f||p.sqrMagnitude>81f)continue;
                for(int j=i+1;j<4;j++){
                    var b=g.members[j];
                    if(b==null||b.van!=this||b.state!=State.Field)continue;
                    V q=root.InverseTransformPoint(b.point);
                    if(b.bedSide!=a.bedSide||q.x*SignX(b.bedSide)<1.3f||q.sqrMagnitude>81f||
                        (a.baySeat<b.baySeat?p.z-q.z:q.z-p.z)>-.23f)continue;
                    int slot=a.baySeat;a.baySeat=b.baySeat;b.baySeat=slot;
                    a.arrange=b.arrange=a.checkQueue=b.checkQueue=0;
                }
            }
        }
        internal void Contact(Person p,bool board){
            var box=p.body?p.body.GetComponent<BoxCollider>():null;
            if(box)foreach(var c in panels)if(c&&c.enabled&&!c.isTrigger)Physics.IgnoreCollision(box,c,board);
            if(!board&&p.roadWeight<=0)return;
            float kg=board?p.Weight:-p.roadWeight;
            p.roadWeight=board?kg:0;
            p.SeatMap(board);
            if(mount&&mount.rb)mount.rb.mass=Max(1,mount.rb.mass+kg);
            mass+=kg;boarded+=board?1:-1;
            if(boarded<=0)supplies=default;
            else supplies.Changed(board?p:null);
        }
        internal void DriverReassigned(){
            passengerExit=default;
            PassengerSeats.Clear(mount);after=default;
            if(landing)landing.Forget();
            locked=offload=advancing=driving=gunWait=false;
            braking=-1;backing=null;
        }
        internal void Reset(){
            passengerExit=default;
            PassengerSeats.Clear(mount);
            landing=null;
            for(int r=0;r<row.Length;r++){
                var g=row[r];if(g==null)continue;
                foreach(var p in g.members)if(p!=null&&p.van==this){Contact(p,false);p.van=null;}
                row[r]=null;g.truck=null;
            }
            if(locked&&!assigned&&mount&&!mount.disabled&&mount.GetHoldPosition())mount.SetHoldPosition(false);
            StopTransit();ClearSteps();
        }

        readonly Transform[] rails=new Transform[2];
        void Steps(){
            Reserved(out int seats);
            for(int r=0;r<2;r++){
                if((seats&(15<<(4*r)))==0){
                    if(rails[r])Object.Destroy(rails[r].gameObject);
                    rails[r]=null;
                }else if(!rails[r]){
                    var t=AirObjects.Attach("TraySteps",root,Edge(r,0)+V.back*2.22f);
                    t.localRotation=Facing(r);rails[r]=t;
                }
            }
        }
        void ClearSteps(){
            for(int r=0;r<2;r++)if(rails[r])Object.Destroy(rails[r].gameObject);
        }

        internal bool Command(Team who,Goal plan){
            routeRejected=false;
            if(who==null||who.truck!=this||!CanOffer(mount)||mount.NetworkHQ!=side)return false;
            if(plan.task==Directive.Embark){
                PassengerSeats.Clear(mount);
                after=default;
                if(!offload){
                    if(OurDrive()&&mount.rb.linearVelocity.sqrMagnitude>1&&AllSeated(false)&&
                       (driver==null||!driver.IsOnBridge())&&!BrakeSite()){
                        offload=true;stopUntil=Time.time+4;requestedStop=root.position.ToGlobalPosition();
                        check=0;
                    }else CancelTrip();
                }
                Unload(who,default);
                if(landing)landing.Request();
                return true;
            }
            if(plan.task==Directive.Hold){
                PassengerSeats.Clear(mount);
                after=default;
                CancelTrip();
                if(!who.OnRoad)Unload(who,default);
                if(landing)landing.Request();
                return true;
            }
            if(!plan.field&&!plan.fixedPoint)return false;
            if(plan.field&&plan.field.CurrentHQ!=side)plan.contested=true;
            if(PassengerStop&&PassengerSeats.Held(mount)>0&&mount.GetHoldPosition()){
                Follow(plan,Time.time);return true;
            }
            if(after.task!=Directive.None){
                for(int r=0;r<row.Length;r++)if(row[r]!=null&&!row[r].OnRoad){Follow(plan,Time.time);return true;}
            }
            // A player may redirect a stopped, sealed truck if an unsafe
            // grade prevented the first exit. Never interrupt a transfer.
            bool redirect=who.dismount&&plan.task==Directive.Move&&mount.GetHoldPosition()&&
                root.up.y<=.957f&&AllSeated(true);
            if(!redirect){
                if(!who.OnRoad)return false;
                for(int r=0;r<row.Length;r++)if(row[r]!=null&&!row[r].OnRoad)return false;
            }
            var f=Flight.action;
            float radius=plan.task==Directive.Attack&&!plan.field?55f:6.5f;
            float zone=plan.field&&plan.field.SavedAirbase!=null?plan.field.SavedAirbase.CaptureRange:0;
            bool staged=zone>1&&Assault(plan);
            if(staged&&f)radius=CaptureStop(f.Defenders(side,plan.field,Time.time),CanPush(plan));
            else if(zone>1&&plan.task==Directive.Attack&&plan.contested)
                radius=Min(zone*.74f,CanPush(plan)?138f:205f);
            V start=root.position;
            var span=driver!=null&&driver.IsOnBridge() ? currentSpan?.GetValue(driver) as RoadPathfinding.Road : null;
            if(span==null||!span.IsBridge())span=LandingRoutes.Deck(start);
            bool crossing=span!=null||driver!=null&&driver.IsOnBridge();
            if(crossing&&!LandingRoutes.ExitBank(span,root.forward,out start)){
                routeRejected=true;return false;
            }
            if(!f||!f.routes.Approach(start,plan.At,radius,zone,out var to,out var byFoot,staged)){
                routeRejected=true;
                return false; // retain previous valid orders and rider state
            }
            if(redirect)foreach(var g in row)if(g!=null)g.dismount=false;
            if(landing)landing.Forget();
            after=default;
            motorGoal=to.ToGlobalPosition();roadEnd=byFoot;
            plannedStop=staged?Flat(to-plan.At).magnitude:0;nextReport=0;
            queueBridge=crossing;queuedDeck=span;shiftCount=0;walkCorner=false;
            priorOrder=mount.GetDestination();wasHolding=mount.GetHoldPosition();
            offload=false;
            destination=plan;driving=true;advancing=false;assigned=true;blocked=gunWait=false;
            braking=-1;check=0;return true;
        }
        void CancelTrip(){
            offload=false;
            blocked=gunWait=driving=advancing=false;assigned=true;braking=-1;
            if(mount&&!mount.disabled&&!mount.GetHoldPosition())mount.SetHoldPosition(true,true);
        }
        void CancelFoot(Person p){
            p.van=null;p.advancing=false;p.meeting=p.boots;p.way?.Clear();
            // A cancelled approach may leave a teammate exactly below another rider's boots.
            // Keep the step and the landing lane clear until everyone above them is down.
            if(!mount||mount.disabled||!root||p.vaulting)return;
            if(!Tray){
                V to=p.point+Axis*1.82f;
                if(Footing.Leg(p.point,to,out var step)&&Footing.Room(step)&&TerrainFit.Free(step,p,null,.82f)){
                    p.meeting=step.ToGlobalPosition();p.movedClear=false;
                }
                return;
            }
            V at=p.point;
            V local=root.InverseTransformPoint(at);
            if(Abs(local.x)>3.65f||Abs(local.x)<1.19f||local.z<front-5.48f||local.z>front+1.04f)return;
            V outboard=Flat(root.right).normalized*Sign(local.x);
            for(int k=0;k<5;k++){
                float offset=k==0?0:((k+1)/2)*((k&1)==0?-.91f:.91f);
                V to=at+outboard*(4.27f-Abs(local.x))+root.forward*offset;
                if(!Footing.Leg(at,to,out var end)||!Footing.Room(end)||!TerrainFit.Free(end,p,null,.86f))continue;
                p.meeting=end.ToGlobalPosition();
                p.movedClear=false;
                return;
            }
        }
        void Unload(Team g,Goal plan){
            if(!g.dismount){
                float at=Time.time;
                foreach(var p in g.members){
                    if(p==null||p.van!=this)continue;
                    if(p.state==State.Field){CancelFoot(p);continue;}
                    // Give each pair time to clear the rail before the next moves.
                    int lane=Tray?p.bedSide:p.baySeat/4;
                    int phase=(p.baySeat*3+lane*2)&3;
                    p.roadRelease=Max(p.roadRelease,at+.242f*phase+.098f*lane+.095f*Abs(Sin(p.seed)));
                }
            }
            g.dismount=true;g.onward=plan;
        }
        // Braking can leave a high sill below an embankment, even when the
        // centre of the intended parking position had a suitable grade.
        // Check every occupied exit before releasing *any* passenger.
        // A flat bed can straddle a bank. Check the whole landing and
        // first stride on every occupied side, with a short diagonal step
        // available when a rut interrupts the usual line.
        // Keep a clear landing area for the next rider. Only ask our
        // own dismounted group to shift, never pull an unrelated unit.
        void ClearApron(Person next,V landing,V away){
            float now=Time.time;
            if(now-next.roadRelease<2.4f||now<nextApron)return;
            nextApron=now+.55f;
            V lateral=V.Cross(V.up,away);
            for(int j=0;j<row.Length;j++){
                var g=row[j];
                if(g==null||!g.dismount)continue;
                foreach(var p in g.members){
                    if(p==null||p==next||p.van!=null||p.directControlled||!p.ReadyForRamp||p.Shifting(now)||p.pace>.42f)continue;
                    V delta=Flat(p.point-landing);
                    if(delta.sqrMagnitude>2.62f*2.62f)continue;
                    V side=lateral*(V.Dot(delta,lateral)<0?-1:1);
                    for(int i=0;i<5;i++){
                        V dir=i==0?away:i<3?(away+(i==1?side:-side)*1.07f).normalized:i==3?side:-side;
                        V goal=p.point+dir*(i<3?2.63f:1.94f);
                        if(!Footing.Leg(p.point,goal,out var step)||!TerrainFit.Free(step,p,null,.93f)||
                           Flat(step-landing).sqrMagnitude<4.15f)continue;
                        p.meeting=step.ToGlobalPosition();p.advancing=true;p.seekUntil=now+2.17f;
                        p.marchSpeed=2.16f;p.movedClear=false;p.way?.Clear();
                        break;
                    }
                }
            }
        }
        float nextApron;
        // Once a tray starts unloading its suspension can settle on the bank.
        // Reserve one adjacent place before shifting. Never walk someone off a ledge.
        bool AlongBench(Person p,Team g,int r,float now){
            if(now-p.roadRelease<(p.benchMoves==0?3.12f:.085f)||now<p.checkBench||p.benchMoves>=3)return false;
            p.checkBench=now+.62f;
            int full=0;
            foreach(var group in row)if(group!=null)foreach(var m in group.members){
                if(m==null||m.van!=this||m.bedSide!=r||m==p||m.state==State.Gone)continue;
                if(m.slidingTo!=0||m.state!=State.Road)return false;
                full|=1<<m.baySeat;
            }
            // A long obstruction can cover two places. Trace free seats toward a
            // checked exit, advance a single seat, then reassess after suspension settles.
            int best=4,move=-1;
            V outwards=root.right*SignX(r);
            for(int sign=-1;sign<=1;sign+=2){
                int start=p.baySeat;
                for(int d=1;d<best&&d+p.benchMoves<=3;d++){
                    int k=start+sign*d;
                    if(k<0||k>=4||(full&(1<<k))!=0)break;
                    var mid=root.TransformPoint((Edge(r,k)+Edge(r,k-sign))*.5f);
                    if(!Footing.Room(mid+outwards*.114f,.46f)||
                       !Footing.Room(mid+outwards*.467f-root.up*.52f,.31f))break;
                    if(DropFromBed(p,r,out _,k)){best=d;move=start+sign;break;}
                    V edge=root.TransformPoint(Edge(r,k));
                    if(!Footing.Room(edge+outwards*.114f,.46f)||
                       !Footing.Room(edge+outwards*.467f-root.up*.52f,.31f))break;
                }
            }
            if(move>=0){p.StartSlide(move,now);return true;}
            return false;
        }

        bool DropFromBed(Person p,int r,out V exit,int seat=-1){
            if(seat<0)seat=p.baySeat;
            for(int j=0;j<5;j++){
                float across=j==0?.358f:j<3?.432f:.258f;
                float step=j==0?0:(j%2==0?-.31f:.31f);
                if(Room(r,seat,out exit,across,step)&&Footing.Room(exit,.37f)&&
                    TerrainFit.Free(exit,p,null,.79f)&&p.ExitClear(exit))return true;
            }
            exit=default;return false;
        }
        bool Unloadable(){
            if(door!=null)return !door.Failed&&DockSpace();
            for(int r=0;r<row.Length;r++){
                var g=row[r];if(g==null)continue;
                foreach(var p in g.members){
                    if(p==null||p.van!=this||p.state!=State.Road)continue;
                    if(Tray&&!DropFromBed(p,p.bedSide,out _)||Rail&&!RailExit(p,out _))return false;
                }
            }
            return true;
        }
        // Unload ordered in motion on a bank. Follow the existing route only
        // as far as the first level brake point, without asking for a new path.
        bool offload;
        float stopStamp,stopUntil;
        GlobalPosition requestedStop;
        bool OurDrive()=>advancing&&braking<0&&!mount.GetHoldPosition()&&
            Flat(mount.GetDestination()-dest).sqrMagnitude<1&&mount.UnitCommand&&
            mount.UnitCommand.GetCommandCached().time==stopStamp&&!mount.Networkowner;
        bool AllSeated(bool exiting){
            if(boarded==0||door!=null&&(!door.Closed||door.Failed))return false;
            int seated=0;
            foreach(var g in row)if(g!=null){
                if(g.dismount!=exiting||g.onward.task!=Directive.None)return false;
                foreach(var p in g.members){
                    if(p==null||p.state==State.Gone)continue;
                    if(p.van!=this||p.state!=State.Road||p.slidingTo!=0)return false;
                    seated++;
                }
            }
            return seated==boarded;
        }
        bool BrakeSite(){
            var v=Flat(mount.rb.linearVelocity);
            var stop=root.position+V.ClampMagnitude(v*(v.magnitude*.05f),14f);
            return root.up.y>.961f&&LandingRoutes.Parking(stop,out _);
        }
        void BrakeOnLevel(float now){
            if(!OurDrive()||mount.IsSlung()){
                offload=false;advancing=false;
                foreach(var g in row)if(g!=null&&g.dismount)g.dismount=false;
                return;
            }
            if(now<stopUntil&&Flat(root.position-requestedStop.ToLocalPosition()).sqrMagnitude<30*30&&
               mount.rb.linearVelocity.sqrMagnitude>1&&AllSeated(true)&&
               (driver==null||!driver.IsOnBridge())&&!BrakeSite())return;
            CancelTrip();
        }
        bool SeekShoulder(bool stoppedOnSlope=false,bool walkIn=false){
            if(shiftCount>=(door!=null||Tray?3:2)||door!=null&&(!door.Closed||door.Failed)||!stoppedOnSlope&&!mount.GetHoldPosition()||
                driver!=null&&driver.IsOnBridge()||boarded<1)return false;
            for(int r=0;r<row.Length;r++)if(row[r]!=null&&!row[r].OnRoad)return false;
            var at=root.position;
            V axis=Flat(root.forward).normalized;
            var mark=destination.At;
            float limit=destination.field&&destination.field.SavedAirbase!=null?Min(261,destination.field.SavedAirbase.CaptureRange*.66f):(roadEnd||walkIn)?223:45;
            // A threatened approach can stage outside a small objective.
            // Keep retries near the chosen drop, including when the nominal
            // capture radius would reject every nearby shoulder on this bank.
            float standOff=0;
            if(plannedStop>0&&Assault(destination)){
                float band=Min(plannedStop,Flat(at-mark).magnitude);
                standOff=Max(0,band-16);
                limit=Min(261,band+34);
            }
            V goal=default;float top=float.MaxValue;
            // Test flat ground ahead first. Keep each retry on this bank
            // and within walking distance of the original order.
            for(int k=0;k<18;k++){
                float dist=shiftCount==2?(k<6?44:k<12?54:36):k<6?(shiftCount==0?16:25):k<12?31:42;
                V spot=at+Q.AngleAxis((k%6)*60f,V.up)*axis*dist;
                float delta=Flat(spot-mark).magnitude;
                if(delta>limit||delta<standOff)continue;
                float gradePenalty=1-Clamp01(V.Dot(Flat(spot-at).normalized,axis));
                float cost=delta*(walkIn?1f:.47f)+dist*(walkIn?.38f:1f)+gradePenalty*21;
                if(cost>=top||!LandingRoutes.Parking(spot,out var park)||
                   !LandingRoutes.DriveLeg(at,park)||!LandingRoutes.FootPass(park,mark))continue;
                if(!destination.field&&(walkIn||roadEnd)&&!LandingRoutes.WalkIn(park,mark))continue;
                top=cost;goal=park;
            }
            if(top==float.MaxValue&&(stoppedOnSlope||Tray||Rail)){
                float reach=destination.field?Min(205,limit):188;
                if(Flight.action.routes.ParkAlongRoad(at,mark,reach,out goal)&&Flat(goal-mark).sqrMagnitude>=standOff*standOff){
                    top=0;
                    roadEnd=true;
                }else{
                    // A position above a cut bank can be level along the
                    // contour, while none of the nearest six headings are.
                    for(int k=0;k<36;k++){
                        float dist=k<12?21:k<24?45:72;
                        var pos=at+Q.AngleAxis((k%12)*30f+15,V.up)*axis*dist;
                        float delta=Flat(pos-mark).magnitude;
                        float cost=delta+dist*.53f;
                        if(delta>reach||delta<standOff||cost>=top||!LandingRoutes.Parking(pos,out var park)||
                            !LandingRoutes.DriveLeg(at,park)||!LandingRoutes.FootPass(park,mark))continue;
                        if(!destination.field&&!LandingRoutes.WalkIn(park,mark))continue;
                    goal=park;top=cost;roadEnd=true;
                    }
                }
            }
            if(top==float.MaxValue)return false;
            shiftCount++;walkCorner=false;
            motorGoal=goal.ToGlobalPosition();
            priorOrder=mount.GetDestination();wasHolding=mount.GetHoldPosition();
            braking=-1;blocked=advancing=false;driving=true;
            return true;
        }
        void CheckOrders(float now,bool atRest){
            if(driving){
                // The native driver discards a destination set on a bridge.
                // Queue until the far bank. An intervening player order wins.
                if(!gunWait&&(wasHolding!=mount.GetHoldPosition()||Flat(mount.GetDestination()-priorOrder).sqrMagnitude>1)){
                    driving=queueBridge=false;return;
                }
                if(queueBridge){
                    if(driver!=null&&driver.IsOnBridge()||LandingRoutes.OnSpan(queuedDeck,root.position))return;
                    queuedDeck=null;queueBridge=false;
                }
                if(PassengerBlocked||door!=null&&!door.Closed||WaitingForGun(now))return;
                var to=motorGoal;
                mount.UnitCommand.SetDestination(to,true);
                dest=mount.GetDestination();locked=false;driving=false;
                stopStamp=mount.UnitCommand.GetCommandCached().time;
                if(Flat(to-dest).sqrMagnitude>90*90){blocked=true;return;}
                tiltedSince=-1;
                roadStart=closerAt=probeAt=shortcutAt=now;closestLeg=float.PositiveInfinity;
                departRange=Flat(root.position-dest.ToLocalPosition()).magnitude;
                lastMile=false;
                openingSide=headingBias=LandingRoutes.TurningSide(root.position,root.forward,dest.ToLocalPosition(),mount.definition.length);
                if(openingSide!=0&&Flight.action)Flight.action.turns[mount]=this;
                // Waiting at the previous stop cannot count as time spent
                // stationary at this one. Give the driver a fresh approach.
                stillSince=-1;
                advancing=true;
            }
            if(!advancing)return;
            // A later native map command wins and never triggers a stale unload.
            if(Flat(mount.GetDestination()-dest).sqrMagnitude>1||mount.GetHoldPosition()&&braking<0){
                blocked=advancing=false;braking=-1;return;
            }
            float range=Flat(root.position-dest.ToLocalPosition()).magnitude;
            blocked=braking<0&&atRest&&now-Max(roadStart,stillSince)>9f;
            // A short final approach across a clear level field can be routed
            // through a junction behind the APC. Inspect the lane once, after
            // the native driver owns this command. Keep normal avoidance.
            if(plannedStop>0&&shiftCount==0&&!lastMile&&range<=230&&range>12&&
               now>roadStart+.11f&&driver!=null&&!driver.IsOnBridge()&&
               V.Dot(Flat(root.forward),Flat(dest.ToLocalPosition()-root.position))>.83f*range&&
               OurDrive()&&!mount.IsSlung()&&LandingRoutes.ApproachSlot()){
                lastMile=true;
                if(LandingRoutes.ClearApproach(root.position,dest.ToLocalPosition(),true))
                    driver.Shortcut(dest);
            }
            if(!lastMile&&shiftCount>0&&range>12&&range<=82&&braking<0&&now>=shortcutAt&&
               driver!=null&&!driver.IsOnBridge()&&V.Dot(Flat(root.forward),Flat(dest.ToLocalPosition()-root.position))>.55f*range){
                shortcutAt=now+.97f;
                if(LandingRoutes.ClearApproach(root.position,dest.ToLocalPosition())){
                    driver.Shortcut(dest);lastMile=true;
                }
            }
            // A native driver can come to a complete stop just short of
            // a pin on a bank. Find a dry pull-off before opening the bay.
            // Never re-route a bridge crossing or override a player's hold.
            if(braking<0&&!atRest&&range<63f&&shiftCount<2&&root.up.y<=.957f&&root.up.y>.862f&&
               mount.rb.linearVelocity.sqrMagnitude<.04f&&mount.rb.angularVelocity.sqrMagnitude<.0025f&&
               !mount.IsSlung()&&(driver==null||!driver.IsOnBridge())){
                if(tiltedSince<0)tiltedSince=now;
                if(now-tiltedSince>2.7f&&now>=probeAt){
                    probeAt=now+3.1f;
                    if(LandingRoutes.Deck(root.position)==null&&SeekShoulder(true))return;
                }
            }else tiltedSince=-1;
            // Brake only on an unloadable grade, not merely when close
            // in plan view. Leave the native driver room to finish.
            if(braking<0&&(driver==null||!driver.IsOnBridge())&&
               (range<(Tray&&shiftCount>0?6.4f:11f)&&(root.up.y>.962f||root.up.y>.862f&&mount.rb.linearVelocity.sqrMagnitude<.04f)||range<38f&&atRest&&stillSince>=roadStart&&now-stillSince>2.3f||BreakApproach(now)||ShortApproach(now,range))){
                mount.SetHoldPosition(true,!CanPush(destination));braking=now;
            }
            if(braking>=0&&!atRest&&now-braking>4&&now>=probeAt&&mount.GetHoldPosition()&&
               root.up.y>.862f&&mount.rb.linearVelocity.sqrMagnitude<.04f&&mount.rb.angularVelocity.sqrMagnitude<.0025f){
                probeAt=now+3.1f;
                if(SeekShoulder())return;
            }
            if(braking>=0&&atRest&&stillSince>=0&&now-stillSince>.42f){
                    // Let the suspension settle before opening the door.
                    if(now-stillSince<1.31f&&(mount.rb.linearVelocity.sqrMagnitude>.015f||
                       mount.rb.angularVelocity.sqrMagnitude>.001f))return;
                // Allow a moving vehicle or pedestrian to clear before
                // looking for another stopping place.
                if(Rail&&root.up.y<.9995f&&now-stillSince<4.75f)return;
                if(!Unloadable()){
                    // Keep both sticks aboard while the truck is on a crest.
                    // An independent exit test still runs for each passenger.
                    if(now-Max(braking,stillSince)<2.35f)return;
                    if(SeekShoulder())return;
                    if(shiftCount<2&&SeekShoulder(true))return;
                }
                if(!destination.field&&roadEnd&&Flat(root.position-destination.At).sqrMagnitude>19f*19f&&
                   (LandingRoutes.Parking(root.position,out var stop)||
                    LandingRoutes.SupportedBay(root.position,root.forward,mount.definition.length,out stop))&&
                   !LandingRoutes.WalkIn(stop,destination.At)){
                    if(LandingRoutes.FootTurn(stop,destination.At,walkCorner?nextCorner.ToLocalPosition():dest.ToLocalPosition(),out var corner)){
                        nextCorner=corner.ToGlobalPosition();walkCorner=true;
                    }else if(shiftCount<2&&SeekShoulder(true,true))return;
                }
                advancing=false;braking=-1;
                for(int r=0;r<row.Length;r++)if(row[r]!=null)Unload(row[r],destination);
            }
        }
        void ReleaseRow(int r,Team g,float now){
            row[r]=null;g.truck=null;g.dismount=g.personalRide=g.personalLeaving=false;
            if(g.onward.task!=Directive.None){
                if(g.Task(g.onward)){
                    if(mount&&mount.UnitCommand&&g.onward.field)g.RememberDrive(mount,dest);
                    if(walkCorner&&g.order==Instruction.Advance&&!g.onward.field&&
                       Flat(g.onward.At-destination.At).sqrMagnitude<1f){
                        g.bendThrough=nextCorner;g.bendUntil=now+55;
                    }
                    BackUp(g,g.onward);
                }
            }else g.BeginOrder(Instruction.Hold,null,default);
            NoteExit(g,now);
            g.onward=default;
        }
        // Retire the row in the same frame as its last seat. Guests can
        // issue a follow-up order before the next throttled truck tick.
        internal void FinishIfEmpty(Team g,float now){
            if(g==null||g.truck!=this)return;
            foreach(var p in g.members)if(p!=null&&p.van==this)return;
            for(int r=0;r<row.Length;r++)if(row[r]==g){ReleaseRow(r,g,now);return;}
        }
        internal bool Tick(float now,float dt){
            var v=mount;
            bool dead=!v||v.disabled||!v.rb||v.NetworkHQ!=side;
            // The stock chute can roll the suspended APC through vertical
            // as its lines tension. A grounded rollover still loses its crew.
            // Only tilted, drive-disabled vehicles need this component check.
            if(!dead&&root.up.y<.24f)
                dead=v.enabled||!v.GetComponentInChildren<CargoDeploymentSystem>()||OnRoadSurface(v);
            if(!dead){
                V vel=v.rb.linearVelocity;
                V force=root.InverseTransformDirection(V.ClampMagnitude((vel-lastVelocity)/Max(dt,.01f),11));
                lean=V.Lerp(lean,force,1-Exp(-dt*6.3f));lastVelocity=vel;
                if(door!=null)PrepareHatch(now,dt,!v.IsSlung()&&Still(v));
                if(now<check)return true;
                check=now+.123f;
            }
            bool atRest=!dead&&!v.IsSlung()&&Still(v);
            if(supplies.needed)supplies.Tick(now,v,null,this,atRest&&boarded>0&&!driving);
            // A loaded flatbed can settle just outside the pickup grade on
            // one axle. Only accept it on the final approach after the wheel
            // speed and angular motion have settled, with both sides clear.
            if(!atRest&&!dead&&Tray&&boarded>0&&shiftCount>=1&&!v.IsSlung()&&root.up.y>.948f&&
                v.rb.linearVelocity.sqrMagnitude<.014f&&v.rb.angularVelocity.sqrMagnitude<.001f&&
                (braking>=0||v.GetHoldPosition()||advancing&&Flat(root.position-dest.ToLocalPosition()).sqrMagnitude<31*31))
                atRest=Unloadable();
            if(!atRest)stillSince=-1;else if(stillSince<0)stillSince=now;
            PassengerTick(atRest);
            if(!dead){
                if(offload)BrakeOnLevel(now);
                else {LeaveWhenLoaded(now,atRest);CheckOrders(now,atRest);}
            }
            bool any=false,waiting=atRest&&PassengerBlocked;
            var first=atRest?FirstExit():null;
            for(int r=0;r<row.Length;r++){
                var g=row[r];if(g==null)continue;
                if(atRest&&Tray&&!g.dismount)QueueTray(g);
                bool occupants=false;
                foreach(var p in g.members){
                    if(p==null||p.van!=this)continue;
                    if(p.state==State.Gone||!p.rig.Root){
                        if(p.roadWeight>0)Contact(p,false);
                        p.van=null;continue;
                    }
                    if(dead||p.state==State.Field&&(now>g.roadDeadline||!atRest||g.dismount||door!=null&&door.Failed)){
                        if(p.state==State.Field){
                            // A moving carrier or an obstructed approach must not leave
                            // a partial row stranded with no usable commands.
                            if(!dead&&!g.dismount)Unload(g,default);
                            else CancelFoot(p);
                        }
                        else{
                            Contact(p,false);p.van=null;
                            p.DropOut(V.ClampMagnitude(lastVelocity,12)+V.up);
                        }
                        continue;
                    }
                    occupants=true;
                    if(!atRest||now-stillSince<.23f)continue;
                    if(p.state==State.Field&&p.FreeBoardingLane(now))continue;
                    if(g.dismount&&p.state==State.Road&&(waiting||first!=null&&
                        (first!=p||!g.personalLeaving&&FieldPassenger.WaitForExit(first))))continue;
                    if(!Tray){Transit(p,g,now);continue;}
                    if(p.state==State.Field&&Room(p.bedSide,p.baySeat,out V at)){
                        p.ApproachTruck(at,now);
                    }else if(p.state==State.Road&&g.dismount&&now>=p.roadRelease){
                        if(p.slidingTo!=0)continue;
                        if(DropFromBed(p,p.bedSide,out V exit))p.GetOff(exit,now);
                        else if(AlongBench(p,g,p.bedSide,now))continue;
                        else if(Room(p.bedSide,p.baySeat,out var step,.35f))ClearApron(p,step,SignX(p.bedSide)*Flat(root.right).normalized);
                    }
                }
                if(occupants)any=true;
                else ReleaseRow(r,g,now);
            }
            if(any&&Tray)Steps();
            return any||!dead&&(PassengerBlocked||door!=null&&!door.Closed&&!door.Failed);
        }
    }
}
