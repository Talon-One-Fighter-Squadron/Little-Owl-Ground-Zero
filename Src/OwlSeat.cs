using System.Collections.Generic;
using NuclearOption.Networking;
using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    // Short visual continuation only for the carrier pilot. All simulation,
    // ownership and collision remain on the newly spawned remote aircraft.
    [DefaultExecutionOrder(1250)]
    internal sealed class OwlExitVisual:MonoBehaviour {
        Aircraft carrier,owl;
        OwlPallet model;
        RotorVisual rotor;
        readonly List<Renderer> hidden=new List<Renderer>();
        V position,velocity;
        float elapsed;
        int frame;
        internal void Begin(OwlPallet visual,Aircraft jet,Aircraft bird,V speed){
            model=visual;carrier=jet;owl=bird;position=transform.localPosition;velocity=speed;
            frame=Time.frameCount;
            try{
                var r=bird.GetComponent<RotorVisual>();
                if(r&&r.enabled){rotor=r;rotor.enabled=false;}
                foreach(var item in bird.GetComponentsInChildren<Renderer>(true)){
                    if(!(item is MeshRenderer||item is SkinnedMeshRenderer)||item.forceRenderingOff)continue;
                    hidden.Add(item);item.forceRenderingOff=true;
                }
            }catch(System.Exception){Release();}
        }
        void LateUpdate(){
            if(model==null||frame==Time.frameCount)return;
            try{
                float dt=Time.deltaTime;
                elapsed+=dt;
                if(elapsed>=.30f||!carrier||carrier.disabled||!owl||owl.disabled||owl.LocalSim||
                    transform.parent!=carrier.transform||!GameManager.IsLocalAircraft(carrier)){Release();return;}
                var target=carrier.transform.InverseTransformPoint(owl.transform.position);
                float fade=1-SmoothStep(0,1,InverseLerp(.24f,.30f,elapsed));
                var residual=(position+velocity*dt-target)*Exp(-dt/.026f);
                position=target+V.ClampMagnitude(residual,.65f)*fade;
                var turn=Q.Inverse(carrier.transform.rotation)*owl.transform.rotation;
                transform.SetLocalPositionAndRotation(position,Q.Slerp(transform.localRotation,turn,1-Exp(-dt/.026f)*fade));
                model.Flying(dt);
            }catch(System.Exception){Release();}
        }
        void OnDisable()=>Release();
        void OnDestroy()=>Release();
        internal void Release(){
            if(model==null)return;
            model=null;
            foreach(var r in hidden)if(r)r.forceRenderingOff=false;
            hidden.Clear();
            if(rotor)rotor.enabled=true;
            if(gameObject.activeInHierarchy)gameObject.SetActive(false);
        }
    }
    internal sealed partial class Deck {
        internal void HoldOwlDoor()=>KeepOpen();
        internal void DebitOwl()=>Payload(OwlArrival.LoadedMass+OwlSeat.Dolly);
    }
    // One real manifest entry pays for one armed helicopter, its fuel and the
    // wheeled cradle. Until it clears the door this is cargo, with no second
    // flight model, physics authority or colliders inside the transport.
    internal sealed partial class OwlSeat {
        internal const float Dolly=96f;
        const float Duration=4.61f,Stowed=-3.04f;
        static readonly List<OwlSeat> bays=new List<OwlSeat>(3);
        internal readonly Deck deck;
        internal Aircraft Plane=>deck?deck.plane:null;
        internal OwlPallet pallet;
        OwlPallet retiring;
        internal bool open,released;
        internal uint occupant;
        internal float progress;
        bool pending,rolling,returning;
        float began,elapsed,grade,edge=-19.39f,checkAt,arrivalDeadline;
        Player pilot,guest;
        bool Valid=>deck&&deck.live&&!deck.disposed&&Plane&&Plane.rb&&!Plane.disabled&&deck.floor&&
            !deck.floor.IsDetached()&&deck.ramp&&deck.rack&&pallet!=null&&pallet.Root;
        internal OwlSeat(Deck d){
            deck=d;
            pallet=OwlPallet.Create(d.plane.transform);
            if(pallet==null){d.Notify("Owl cradle unavailable");return;}
            if(d.live)bays.Add(this);
            Place(0);
        }
        internal void Dispose(){
            if(mine==this)LeaveView(false);
            bays.Remove(this);pallet?.Dispose();pallet=null;
            // Deck.DisposeRack also runs on scene teardown, even when the
            // carrier and its pending coroutine are being destroyed.
            retiring?.Dispose();retiring=null;
        }
        System.Collections.IEnumerator ReleasePallet(int hiddenFrame){
            // Pilot panels and HUD commit on frames 2–4. Allow the exterior
            // renderer to settle before retiring the hidden visual hierarchy.
            float timeout=Time.unscaledTime+1f;
            while(retiring!=null&&(Time.frameCount-hiddenFrame<8||
                  Time.unscaledTime<timeout&&retiring.Root&&retiring.Root.gameObject.activeInHierarchy))yield return null;
            retiring?.Dispose();retiring=null;
        }
        internal static OwlSeat For(Aircraft a){
            if(a)for(int i=0;i<bays.Count;i++)if(bays[i].Plane==a&&!bays[i].released)return bays[i];
            return null;
        }
        internal static int List(FactionHQ side,OwlSeat[] dest,int offset){
            System.Array.Clear(dest,0,dest.Length);
            int count=0;
            foreach(var b in bays){
                if(!b.open||b.released||!b.Valid||b.Plane.NetworkHQ!=side||!b.Plane.Player)continue;
                int row=count++-offset;
                if(row>=0&&row<dest.Length)dest[row]=b;
            }
            return count;
        }
        internal bool Busy=>pending||rolling;
        internal static bool Owns(Player p){
            if(!p)return false;
            foreach(var b in bays)if(!b.released&&(b.guest==p||b==mine&&FieldControl.Local==p))return true;
            return false;
        }
        internal static bool Practice(Deck d){
            var b=d?d.carriedOwl:null;
            if(GameManager.gameState!=GameState.SinglePlayer||!AirNetwork.Authority||b==null||!b.Valid||
               b.Plane.Player||b.released||b.rolling)return false;
            b.open=true;return true;
        }
        static uint Id(Player p)=>!p?0:p.NetId!=0?p.NetId:GameManager.gameState==GameState.SinglePlayer?1u:0u;
        bool Connected=>GameManager.gameState==GameState.SinglePlayer?!Plane.Player:
            pilot&&pilot==Plane.Player&&pilot.Aircraft==Plane&&pilot.HQ==Plane.NetworkHQ&&AirNetwork.OwlOwner(pilot);
        void Close(){
            open=false;guest=pilot=null;occupant=0;pending=false;
            if(rolling)returning=true;
            if(mine==this)LeaveView(false);
            Publish();
        }
        string Limit(){
            var a=Plane;
            if(a.IsLanded()||a.radarAlt<120)return "Owl · climb above 120 m";
            V speed=a.transform.InverseTransformDirection(a.rb.linearVelocity-a.GetWindVelocity());
            if(speed.z<45)return "Owl · increase speed";
            if(speed.sqrMagnitude>98*98)return "Owl · slow below 98 m/s";
            if(a.transform.up.y<.981f||Abs(speed.x)>12||Abs(a.rb.linearVelocity.y)>9||
               a.rb.angularVelocity.sqrMagnitude>.075f)return "Owl · hold level";
            return null;
        }
        internal void Dispatch(){
            if(!AirNetwork.Authority||released||!Valid)return;
            if(pending||rolling){deck.Notify("Owl · launching");return;}
            if(!open||!guest){deck.Notify(open?"Owl · waiting for pilot":"Owl · open seats in CREW");return;}
            if(!Connected||!OwlArrival.CanLaunch(guest,Plane,out _)){Close();return;}
            string stop=Limit();
            if(stop!=null){deck.Notify(stop);return;}
            if(deck.queued+deck.inTransit>0||deck.Receiving||deck.returning){
                deck.Notify("Owl · ramp busy");return;
            }
            pending=true;began=Time.time;deck.HoldOwlDoor();deck.Notify("Owl · opening ramp");Publish();
        }
        void Place(float seconds){
            // Ease into the roll, sample both axles against the real ramp and
            // ease the skid pitch across its hinge. No snap at the trailing lip.
            float travel=10.4f*(seconds<2?.25f*seconds*seconds:seconds-1);
            float z=Stowed-travel;
            float dy=Max(0,deck.cabin.sill-z);
            const float axle=.924f;
            float bend=Clamp01((deck.cabin.sill-z+axle)/(2*axle));
            float rise=dy>axle?dy:axle*bend*bend;
            float off=Max(0,edge-axle-z)/10.4f;
            float spread=InverseLerp(.35f,Duration-1-(Stowed-edge+axle)/10.4f,off);
            float unfold=SmoothStep(0,1,spread);
            // Gravity off the lip, then rotor lift progressively arrests the drop.
            float free=Min(off,1.6f);
            float fall=free*free*(4.875f-1.5625f*free)+3.6f*(off-free);
            float pitch=Atan(grade)*Rad2Deg*SmoothStep(0,1,bend)*(1-unfold);
            var turn=Q.Euler(-pitch-2.5f*unfold,0,0);
            var origin=new V(0,deck.cabin.deck-rise*grade-fall,z)+turn*V.up*OwlPallet.Height;
            pallet.Root.SetLocalPositionAndRotation(origin,turn);
            pallet.Pose(spread,travel,Clamp01(off/.93f));
        }
        internal void Arrived(){
            if(released)return;
            // Reliable load and native spawn travel on separate channels. Hold
            // the seat until the pilot owns the actual airframe on this peer.
            if(mine==this&&AirNetwork.Client){
                if(arrivalDeadline==0)arrivalDeadline=Time.unscaledTime+2;
                return;
            }
            Complete();
        }
        void Complete(bool success=true,Aircraft remote=null){
            if(released)return;
            released=true;pending=rolling=returning=open=false;progress=1;
            if(AirNetwork.Authority)deck.DebitOwl();
            if(mine==this)LeaveView(true);
            guest=pilot=null;occupant=0;
            if(success&&deck&&deck.isActiveAndEnabled&&pallet!=null&&pallet.Root){
                retiring=pallet;pallet=null;
                if(remote&&!remote.LocalSim&&AirNetwork.Authority&&!GameManager.IsHeadless&&Plane&&GameManager.IsLocalAircraft(Plane))
                    retiring.Bridge(Plane,remote,grade);
                else retiring.Root.gameObject.SetActive(false);
                deck.StartCoroutine(ReleasePallet(Time.frameCount));
            }else{
                pallet?.Dispose();pallet=null;
            }
            deck.Notify("Owl clear · "+deck.aboard+" aboard");
            Publish();
        }
        internal void Step(float now){
            if(released||!Valid)return;
            if(!GameManager.IsHeadless){
                pallet.ShowPilot(occupant!=0&&mine!=this);
                if(occupant!=0)FlightDeck.StageAirframe();
            }
            if(arrivalDeadline>0&&Time.unscaledTime>=arrivalDeadline){
                if(mine==this)LeaveView(false);
                Complete(false);return;
            }
            if(AirNetwork.Authority){
                if(open&&(!Connected||occupant!=0&&(!guest||guest.HQ!=Plane.NetworkHQ||!AirNetwork.OwlOwner(guest)||
                   guest.Aircraft&&!guest.Aircraft.disabled||guest.AircraftSpawnPending))){Close();}
                if(pending){
                    deck.HoldOwlDoor();
                    var stop=Limit();
                    if(stop!=null||now-began>11){
                        pending=false;deck.Notify(stop??"Owl · check ramp");Publish();
                    }else if(deck.ReadRamp()){
                        grade=Clamp(deck.grade,0,.6f);edge=deck.endZ;
                        pending=false;rolling=true;elapsed=0;
                        deck.Notify("Owl · rolling");Publish();
                    }
                }
                if(rolling){
                    deck.HoldOwlDoor();
                    if(!returning&&elapsed<2&&Limit()!=null){returning=true;deck.Notify("Owl · launch paused");Publish();}
                    elapsed=MoveTowards(elapsed,returning?0:Duration,Time.deltaTime);
                    progress=elapsed/Duration;Place(elapsed);
                    if(returning&&elapsed<=0){rolling=returning=false;Publish();}
                    else if(!returning&&elapsed>=Duration){
                        var at=pallet.Root;
                        var speed=Plane.rb.GetPointVelocity(at.position)-Plane.transform.forward*10.4f-Plane.transform.up*(3.6f+grade*10.4f);
                        var result=OwlArrival.Launch(guest,Plane,at.position.ToGlobalPosition(),at.rotation,speed);
                        if(result){Complete(true,result);return;}
                        deck.Notify("Owl · pilot unavailable");Close();
                    }
                }
                if(now>=checkAt){checkAt=now+(rolling?.19f:1f);Publish(false);}
            }else{
                if(pending||rolling)deck.HoldOwlDoor();
                if(rolling){
                    elapsed=MoveTowards(elapsed,returning?0:Duration,Time.deltaTime);
                    progress=elapsed/Duration;Place(elapsed);
                }
            }
        }
    }
}
