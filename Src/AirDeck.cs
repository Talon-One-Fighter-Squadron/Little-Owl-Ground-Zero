using System;
using System.Collections.Generic;
using UnityEngine;
using HarmonyLib;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal enum State : byte { Seated, Rise, Aisle, Ramp, StepDown, Freefall, Canopy, Landing, Clearing, Field, Approaching, Climb, Board, Sit, Gone, Mount, Road, Alight, FastRope, LineClear }
    // A roster member exists independently of a deck, a team leader or a seat.
    // Slot is temporary. Identity, equipment and wounds are not.
    internal sealed partial class Person {
        internal Job role;
        internal readonly int id;
        internal readonly float seed;
        internal readonly Rider rig;
        internal Team team;
        internal int transferFrame;
        internal State state;
        internal Deck on;
        internal int slot;
        internal float time,health=1;
        internal float Weight=>Manifest.Load(role)+Manifest.TubeMass(launcher)+extraKg;
        internal V rest;
        internal Q restYaw;
        bool atRest;
        internal Person(Job j,int index,Deck carrier,int identity):this(j,index,carrier.transform,carrier.manifest.tubes[index],identity,
            Rider.IsPala(carrier.plane?(Unit)carrier.plane:carrier.shore?.ship)){
            SetSeat(carrier,index);state=State.Seated;
        }
        internal Person(Job j,int index,Transform holder,TubeRole kit,int identity,bool pala=false){
            role=j;id=identity;seed=(identity*2.39996323f)%31.41f;
            slot=-1;
            stores=new Stores(j);
            rig=new Rider(AirCargo.model,holder,true,pala);
            rig.Root.name="Airborne "+j+" "+identity;
            rig.passenger=this;rig.EnableFormation();rig.AirFit(role);
            launcher=kit;
            if(launcher!=TubeRole.None)FitLauncher(index);
        }
        internal void SetSeat(Deck carrier,int index){
            slot=index;on=carrier;atRest=false;
            var h=carrier.manifest;
            rest=h.cabin.Seat(index,carrier.seats?.Length??h.count)+V.forward*carrier.seatOffset;
            restYaw=Q.Euler(0,h.cabin.Toward(index)*90,0);
        }
        internal Posture SeatedPose(float clock,V sway){
            float f=clock+seed;
            var p=new Posture{
                time=f,seat=1,cabinSeat=true,
                look=18*Sin(f*.47f)*Sin(f*.73f)+4*Sin(f*1.3f),
                nod=3+2*Sin(f*.85f), pitch=4+.85f*Sin(f*1.72f)+sway.z*1.6f,
                twist=2*Sin(f*.85f)+1.5f*Sin(seed),lean=sway.x*2+1.3f*Sin(seed),
                footL=new V(-.142f,-.437f,.292f+.031f*Sin(seed)),
                footR=new V(.146f,-.435f,.296f-.029f*Sin(seed)),
                rotL=Q.Euler(0,-8,0),rotR=Q.Euler(0,8,0)
            };
            if(on&&on.queued>0&&!on.stopped){
                float u=clock-on.signal-slot*.088f;
                float ack=E(0,.34f,u)*(1-E(1.15f,2.3f,u));
                p.look=Lerp(p.look,41f*on.cabin.Toward(slot),ack);
                p.nod+=7*ack*Sin(5*u);
            }
            if(FieldMedical.Wounded(this)){
                p.pitch+=9;p.nod+=17;p.lean+=6*Sin(seed);p.look*=.31f;
            }
            return p;
        }
        internal void SitStill(float clock,V sway){
            // The floor moves the passenger. Keep animating the upper body, but
            // only bind the root when a row changes or the rider sits back down.
            if(!atRest){
                on.InBay(rig,rest+V.up*.54f,restYaw);
                atRest=true;
            }
            var p=SeatedPose(clock,sway);
            rig.AirPose(ref p);
        }
        internal void Dispose(){
            rig.LeaveFormation();
            if(rig.Root){rig.Root.gameObject.SetActive(false);UnityEngine.Object.Destroy(rig.Root.gameObject);}
            on=null;state=State.Gone;
        }
    }

    [DefaultExecutionOrder(535)]
    internal sealed partial class Deck : MonoBehaviour {
        static readonly List<Deck> active=new List<Deck>();
        static int nextId;
        internal static int RoadId()=>++nextId;
        internal Aircraft plane;
        internal UnitPart floor;
        internal Manifest manifest;
        internal UnitCargo bay;
        internal CarriedUnit rack;
        internal Person[] seats;
        internal int aboard;
        internal bool live,disposed,recoveryRig;
        internal OwlSeat carriedOwl;
        internal bool OwlAboard=>carriedOwl!=null&&!carriedOwl.released;
        internal float CurrentValue=>manifest==null?0:(manifest.price-(manifest.packed?OwlArrival.LoadedCost:0))*aboard/manifest.count+
            (OwlAboard?OwlArrival.LoadedCost:0);
        internal Hardpoint station;
        internal CargoRamp ramp;
        internal Cabin cabin;
        internal float removed;
        internal V sway;
        Transform frames;
        V floorOrigin;
        Q floorHeading;
        void BindFloor(Aircraft a){
            // The cargo hardpoint is attached to a floor with its own physics
            // body. Read the neutral offset from the original prefab, before
            // interpolation, suspension motion or a physics LOD transition.
            var def=((Unit)a).definition;
            var model=def?def.unitPrefab:null;
            var mounts=model?model.GetComponentInChildren<WeaponManager>(true)?.hardpointSets:null;
            var points=mounts!=null&&cabin.slot<mounts.Length?mounts[cabin.slot]?.hardpoints:null;
            var anchor=points!=null&&points.Count>0?points[0]?.transform:null;
            var holder=transform;
            if(anchor&&holder.parent==station.transform){
                var q=Q.Inverse(holder.localRotation);
                floorOrigin=q*(anchor.InverseTransformPoint(model.transform.position)-holder.localPosition);
                floorHeading=q*Q.Inverse(anchor.rotation)*model.transform.rotation;
            }else{
                floorOrigin=holder.InverseTransformPoint(a.transform.position);
                floorHeading=Q.Inverse(holder.rotation)*a.transform.rotation;
            }
            frames.SetLocalPositionAndRotation(floorOrigin,floorHeading);
        }
        internal void InBay(Rider rig,V pos,Q rotation){
            rig.PlaceOnFloor(floorOrigin+floorHeading*pos,floorHeading*rotation);
        }
        // An eight-person load is the purchased complement, not the airframe's
        // extraction limit. Open empty rails only for an actual boarding, after
        // the last physical freight item clears. Never create reserve soldiers.
        internal int PickupLimit=>!disposed&&!OwlAboard&&live&&bay&&rack&&frames&&cabin!=null&&!owl&&
            seats!=null&&manifest!=null&&seats.Length<cabin.Limit&&reserved==0&&inTransit==0&&
            climbing==0&&queued==0&&!returning?cabin.Limit:seats?.Length??0;
        internal int PickupRoom=>Max(0,PickupLimit-aboard-reserved);
        internal bool ExtendSeats(int capacity,bool replica){
            if(!frames||!bay||!rack||!live||owl||OwlAboard||disposed||cabin==null||manifest==null||
               capacity!=cabin.Limit||capacity<=seats.Length||AirCargo.physical(bay).Count!=1||
               AirCargo.Occupied(bay)||!replica&&(capacity!=PickupLimit||!CanReceive))return false;
            int initial=seats.Length;
            int shift=(capacity-initial)/2;
            if(shift%cabin.Columns!=0||frames.childCount!=initial)return false;
            if(replica)StartMirror();
            // All supported layouts grow by whole row pairs. Keep existing
            // occupants in place and fill the new rows ahead and behind.
            var extended=new Person[capacity];
            Array.Copy(seats,0,extended,replica?0:shift,initial);
            seats=extended;
            waiting=null;
            frames.localPosition=floorOrigin;seatOffset=0;
            for(int i=0;i<capacity;i++){
                bool prior=i>=shift&&i<shift+initial;
                V pos=cabin.Seat(i,capacity);
                if(prior)frames.GetChild(i-shift).localPosition=pos;
                else AirObjects.Attach("Seat",frames,pos).localRotation=Q.Euler(0,cabin.Toward(i)*90,0);
                if(replica||!prior)continue;
                var p=seats[i];
                if(p!=null&&p.on==this){p.SetSeat(this,i);p.SitStill(Time.time,sway);}
            }
            // Passenger mass is still booked separately when each rider boards.
            // Replica mass follows the host's absolute correction in ApplyLoad.
            if(!replica)Payload(-5.5f*(capacity-initial));
            return true;
        }
        internal void Fit(Aircraft a,UnitPart part,UnitCargo cargo,CarriedUnit physical,Manifest plan,bool empty){
            recoveryRig=empty;
            plane=a;floor=part;manifest=plan;bay=cargo;rack=physical;cabin=plan.cabin;
            station=a.weaponManager.hardpointSets[cabin.slot].hardpoints[0];
            foreach(var d in station.bayDoors)if(d is CargoRamp r){ramp=r;break;}
            live=a.networked;
            if(live&&cabin==Cabin.Mercator)MercatorLights.Bind(a,part);
            active.Add(this);
            if(live&&AirNetwork.Host)AirNetwork.TrackDeck(this);
            seats=new Person[plan.count];
            frames=new GameObject("Seat rails").transform;
            frames.SetParent(transform,false);
            BindFloor(a);
            frames.gameObject.layer=AirCargo.model.gameObject.layer;
            for(int i=0;i<seats.Length;i++){
                if(empty){
                    AirObjects.Attach("Seat",frames,cabin.Seat(i,seats.Length)).localRotation=Q.Euler(0,cabin.Toward(i)*90,0);
                    continue;
                }
                var s=seats[i]=new Person(plan.roles[i],i,this,live?++nextId:-(i+1));
                AirObjects.Attach("Seat",frames,s.rest).localRotation=s.restYaw;
                s.SitStill(Time.time,V.zero);
                aboard++;
            }
            if(plan.packed&&!empty){
                // Keep the first bench forward of the tips of the folded
                // blades. Keep every row in the same place after deployment.
                Shift(4.87f);
                carriedOwl=new OwlSeat(this);
            }
            if(empty){Payload(plan.mass-5.5f*plan.count);return;}
            if(live&&AirNetwork.Authority)Flight.Enlist(this);
            LittleOwl.Log.LogDebug($"Airborne {cabin.label} {(live?"live":"preview")} {aboard}, {plan.mass} kg, uniform {seats[0].rig.Uniform}");
        }
        internal static void ClearAll(){
            for(int k=active.Count-1;k>=0;k--)if(active[k])active[k].DisposeRack();
            active.Clear();nextId=0;
        }
        internal void DisposeRack(){
            if(disposed)return;
            carriedOwl?.Dispose();carriedOwl=null;
            AirNetwork.ForgetDeck(this);
            if(mirrored)reserved=climbing=0;
            ReleaseLip(Time.time,true);ReleaseLine();RestoreRampTravel();Withdraw();disposed=true;active.Remove(this);
            if(frames){frames.gameObject.SetActive(false);Destroy(frames.gameObject);}
            if(removed!=0&&floor){floor.ModifyMass(removed);removed=0;}
            if(seats!=null)foreach(var s in seats)if(s!=null&&s.on==this){
                if(mirrored)s.on=null;else s.Dispose();
            }
            manifest=null;aboard=0;enabled=false;
            if(this)Destroy(this);
        }
        void OnDestroy(){DisposeRack();}
        void LateUpdate(){
            if(lipPairs!=null&&lipPairs.Count!=0)ReleaseLip(Time.time);
            if(disposed||!plane||plane.disabled&&ClearWreck()||!floor||!bay||!rack)return;
            float now=Time.time;
            if(live&&plane.rb){
                var w=plane.transform.InverseTransformDirection(plane.rb.angularVelocity);
                sway=V.Lerp(sway,V.ClampMagnitude(new V(w.z,0,w.x),1),1-Exp(-5*Time.deltaTime));
            }
            if(live&&OwlAboard)carriedOwl.Step(now);
            if(live&&AirNetwork.Client){RemoteDeck(now);return;}
            if(live&&AirNetwork.Authority)Operate(now,Time.deltaTime);
            else foreach(var p in seats)if(p!=null&&p.on==this&&p.state==State.Seated&&p.rig.Root)p.SitStill(now,sway);
        }
    }
}
