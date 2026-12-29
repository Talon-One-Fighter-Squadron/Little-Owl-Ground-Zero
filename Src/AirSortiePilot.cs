using System.Collections;
using HarmonyLib;
using NuclearOption.SavedMission;
using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    // A short-lived task for a single, explicitly authored delivery. Keep
    // the game's pilot, aerodynamics, weapons, controls and physics intact.
    internal sealed partial class SortiePilot:MonoBehaviour {
        internal static readonly AccessTools.FieldRef<PilotBaseState,GlobalPosition> aim=
            AccessTools.FieldRefAccess<PilotBaseState,GlobalPosition>("destination");
        static readonly AccessTools.FieldRef<AIHeloTransportState,float> rotorAlt=
            AccessTools.FieldRefAccess<AIHeloTransportState,float>("targetAlt");
        static readonly AccessTools.FieldRef<AIHeloTransportState,float> rotorRange=
            AccessTools.FieldRefAccess<AIHeloTransportState,float>("targetDist");
        internal static readonly AccessTools.FieldRef<AIPilotTransportState,float> flyAlt=
            AccessTools.FieldRefAccess<AIPilotTransportState,float>("targetAlt");
        internal Aircraft air;
        internal DropMark mark;
        internal SavedAircraft saved;
        internal ZoneSurvey survey;
        internal bool unloading;
        internal string phase;
        Pilot pilot;
        Deck deck;
        Transport owl;
        bool fixedWing,driving,close,descending;
        float checkAt,entry=-1,clearSince=-1;
        V heading;
        PilotBaseState state;
        bool jump=>mark.mode==Sortie.Jump;
        bool rope=>mark.mode==Sortie.Rope;
        bool Live=>air&&air.rb&&air.IsServer&&!air.disabled&&air.Player==null&&
            AirNetwork.Authority&&(mapOrder?air.NetworkHQ==ownerSide:air.SavedUnit==saved);
        internal bool Owns(Pilot p)=>driving&&pilot==p&&Live&&p.currentState==state;
        internal bool OnFinal(Pilot p)=>Owns(p)&&!jump&&(descending||unloading);
        internal bool LandingCargo(Pilot p)=>fixedWing&&!jump&&pilot==p&&Live&&p.currentState==p.AILandingState;
        // The transport controller cuts collective just above the pad.
        // Ease out the last fraction of lift on the loaded Owl while the
        // skids settle. Never hold a preset throttle or change velocity.
        float finalPower;
        internal void SettleSkids(Pilot p){
            if(!owl||!OnFinal(p)||rope||unloading)return;
            var input=air.GetInputs();
            float limit=Mathf.Max(0,finalPower-.87f*Time.fixedDeltaTime);
            if(air.radarAlt<.1f&&input.throttle<limit)input.throttle=limit;
            finalPower=Mathf.Min(.55f,input.throttle);
        }
        bool Busy=>(deck?deck.queued!=0||deck.inTransit!=0:owl&&owl.active)||seats&&seats.PassengerBlocked;
        int Aboard=>deck?deck.aboard:owl&&owl.team?owl.team.ammo:0;
        int DispatchLeft=>rope&&seats?seats.RopeCount:jump&&seats?seats.FlyingCount:Aboard;
        struct Cyclic {
            PID instance;
            float savedP,savedD;
            internal void Fit(object hover,string key){
                if(hover==null||instance!=null)return;
                instance=AccessTools.Field(hover.GetType(),key)?.GetValue(hover) as PID;
                if(instance==null)return;
                savedP=instance.pFactor;savedD=instance.dFactor;
                // The Owl's low-inertia rotor also receives the native
                // velocity correction. Leave the inner flight control loop
                // alone and soften the outer attitude demand on final only.
                instance.pFactor=savedP*.255f;instance.dFactor=savedD*.60f;
            }
            internal void Settle(){
                if(instance==null)return;
                instance.pFactor=savedP*.205f;instance.dFactor=savedD*.37f;
            }
            internal void Restore(){
                if(instance==null)return;
                instance.pFactor=savedP;instance.dFactor=savedD;instance=null;
            }
        }
        Cyclic pitch,roll;
        // The AI hover pilot already brakes to a commanded speed. Minimize
        // the second, zero-speed hold on the inbound leg, then restore it
        // before the aircraft settles. Only this AI aircraft owns the override.
        object speedHold;
        System.Reflection.FieldInfo gain;
        float beforeHold;
        void ApproachHold(bool inbound){
            if(inbound==(speedHold!=null))return;
            if(!inbound){
                gain.SetValue(speedHold,beforeHold);speedHold=null;return;
            }
            var controller=AccessTools.Field(typeof(ControlsFilter),"autoHover")?.GetValue(air.GetControlsFilter());
            if(controller==null)return;
            gain=AccessTools.Field(controller.GetType(),"errorGain");
            if(gain==null||gain.FieldType!=typeof(float))return;
            beforeHold=(float)gain.GetValue(controller);
            speedHold=controller;
            gain.SetValue(controller,beforeHold*.37f);
        }
        // The long Mercator door can reach the runway before the
        // actuator reaches its stop. Ease only its last few degrees
        // during an assigned unloading. Keep the real hinge and load.
        void OnDestroy(){if(mapOrder)PassengerSeats.Clear(air);EndCalls();if(mapOrder&&Flight.action)Flight.action.liftOrders.Remove(this);if(mapOrder&&seats)seats.mapBoarding=false;ApproachHold(false);pitch.Restore();roll.Restore();survey?.Clear();}
        void Start(){if(phase==null)Begin();}
        internal void Begin()=>StartCoroutine(Delivery());
        IEnumerator Delivery(){
            try{
                phase="Preparing";
                float until=Time.time+28;
                var nextStep=new WaitForFixedUpdate();
                // Take control as soon as a loaded AI pilot is ready. Do
                // not give an airborne spawn an extra frame of combat inputs.
                for(;;){
                    if(!air||air.disabled||air.Player!=null||Time.time>until)yield break;
                    if(Live&&air.pilots!=null&&air.pilots.Length!=0){
                        pilot=air.pilots[0];
                        if(pilot&&!pilot.dead&&pilot.currentState!=null){
                            deck=Deck.Aboard(air);
                            if(!deck&&saved.type=="AH16N_LittleOwl")owl=air.GetComponent<Transport>();
                            if(Aboard>0)break;
                        }
                    }
                    yield return nextStep;
                }
                fixedWing=deck&&deck.cabin==Cabin.Mercator;
                if(!fixedWing||jump)survey=new ZoneSurvey(air,mark,deck?deck.cabin:null);
                var wait=new WaitForSeconds(.19f);
                phase="Departure";
                // A parked aircraft must complete the native takeoff sequence.
                while(Live&&pilot&&!pilot.dead&&(pilot.currentState==pilot.AIHeloTakeoffState||
                    pilot.currentState==pilot.AITakeoffState||pilot.currentState==pilot.AITaxiState)){
                    if(Time.time>until+210)yield break;
                    survey?.Search();
                    yield return wait;
                }
                if(!Live||!pilot||pilot.dead||pilot.currentState==null)yield break;
                if(fixedWing&&!jump){
                    yield return Runway(wait);yield break;
                }
                if(fixedWing){
                    if(pilot.AITransportState==null)pilot.AITransportState=new AIPilotTransportState(air);
                    state=pilot.AITransportState;
                }else{
                    if(pilot.AIHeloTransportState==null)pilot.AIHeloTransportState=new AIHeloTransportState(air);
                    state=pilot.AIHeloTransportState;
                }
                // An airborne mission spawn skips the native takeoff state's
                // LeaveState. Its next lift is a departure, not a first spawn.
                if(!fixedWing&&!air.IsLanded()&&air.radarAlt>20)pilot.flightInfo.HasTakenOff=true;
                driving=true;
                pilot.SwitchState(state);
                phase="Approach";
                float stop=Time.time+Max(180,(mark.at-air.GlobalPosition()).magnitude/22f+180);
                if(fixedWing&&jump)stop+=210f*Clamp(Aboard/16,1,4);
                while(Live&&pilot&&!pilot.dead&&pilot.currentState==state){
                    // Manifest count reaches zero as the last passenger takes
                    // the line. Stay overhead until the line is fully stowed.
                    if(unloading&&!Busy&&DispatchLeft==0&&(!deck||deck.lowering==null)){
                        if(clearSince<0)clearSince=Time.time;
                        if(jump||Time.time-clearSince>(rope?.6f:2.6f)){Depart(true);yield break;}
                    }else clearSince=-1;
                    if(!unloading&&(Time.time>stop||survey.exhausted||survey.replans>10)){
                        Depart(false);yield break;
                    }
                    if(!survey.valid&&!survey.Search()){Depart(false);yield break;}
                    if(fixedWing)FlyPast();else Hover();
                    if(survey.valid)yield return wait;else yield return null;
                }
            }finally{
                ApproachHold(false);pitch.Restore();roll.Restore();
                survey?.Clear();
                if(deck&&deck.approachFile){
                    if((deck.queued>0||deck.inTransit>0)&&!deck.returning)deck.StandDown();
                    deck.approachFile=deck.overZone=false;
                }
                driving=false;
                if(this)Destroy(this);
            }
        }
        void Depart(bool success){
            driving=false;
            // Also retire a failed helicopter assignment. The native chooser
            // otherwise treats the same occupied seats as fresh AI freight
            // and tries an unrelated drop with no approved landing site.
            if(success||!fixedWing)pilot.flightInfo.LastCargoDelivery=Time.timeSinceLevelLoad;
            if(!success)LittleOwl.Log.LogWarning("No clear deployment for "+air.name+" near "+mark.at+" ("+survey?.reason+")");
            if(fixedWing){
                if(PreferredField(air.GlobalPosition(),out _,out _))pilot.SwitchState(pilot.AILandingState);
                else if(pilot.currentState==pilot.AITransportState)
                    air.gameObject.AddComponent<StripWait>().Begin(air,pilot,saved);
                else pilot.SwitchState(pilot.AICombatState);
            }else if(air.IsLanded()||air.radarAlt<5.5f){
                pilot.SwitchState(pilot.AIHeloTakeoffState);
            }else{
                air.GetControlsFilter().SetAutoHover(false);
                // Vanilla vertical landing ejects the crew when the mission
                // has no friendly helipad. Only request it with a valid base.
                if(!success&&air.NetworkHQ.TryGetNearestAirbase(air.transform.position,out var home,
                    new RunwayQuery{RunwayType=RunwayQueryType.Vertical,MinSize=air.maxRadius})&&home)
                    pilot.SwitchState(pilot.AIHeloLandingState);
                else pilot.SwitchState(pilot.AIHeloCombatState);
            }
        }
        void Hover(){
            var active=(AIHeloTransportState)state;
            GlobalPosition target=survey.valid?survey.site:mark.at;
            V delta=target-air.GlobalPosition();delta.y=0;
            float d=delta.magnitude;
            bool local=d<(owl?(close?352:233):(close?565:446));
            if(local&&!unloading&&!jump&&!close&&!survey.Recheck()){
                survey.Again();descending=false;entry=-1;return;
            }
            if(owl&&local!=close){
                if(local){
                    var h=AccessTools.Field(typeof(Autopilot),"hoverController")?.GetValue(air.autopilot);
                    pitch.Fit(h,"xPID");roll.Fit(h,"zPID");
                }else{pitch.Restore();roll.Restore();}
            }
            if(owl&&!jump){
                // Return to full braking before the destination. A faster
                // arrival needs more distance, including the pitch response.
                var v=air.rb.linearVelocity;v.y=0;
                float brake=Max(12f,6f+.202f*v.sqrMagnitude+.44f*v.magnitude);
                ApproachHold(local&&!descending&&!unloading&&d>brake&&(speedHold!=null||!close||d>brake+36f));
            }
            if(local!=air.IsAutoHoverEnabled())air.GetControlsFilter().SetAutoHover(local);
            close=local;
            bool gear=local&&!jump&&!rope;
            if(air.gearDeployed!=gear)air.SetGear(gear);
            float clearance=jump?146:rope?14:0;
            float above=jump?clearance:Clamp(26+d*.037f,26,105);
            if(local){
                V velocity=air.rb.linearVelocity;
                if(!descending&&survey.valid&&d<5&&velocity.sqrMagnitude<19){
                    if(!survey.Recheck()){survey.Again();entry=-1;return;}
                    if(owl){pitch.Settle();roll.Settle();}
                    checkAt=Time.time+1.6f;
                    descending=true;
                }
                if(descending&&!unloading&&!jump&&Time.time>=checkAt){
                    checkAt=Time.time+1.6f;
                    if(!survey.Recheck()){survey.Again();descending=false;entry=-1;return;}
                }
                if(descending&&!unloading&&d>13)descending=false;
                float goal=!survey.valid?Max(above,60):descending?clearance:Max(clearance,Clamp(d*.16f,17,62));
                if(owl&&!descending)goal=Max(goal,Min(33f,17f+Max(0,d-18)*.128f));
                // Native AIHeloTransportState subtracts 100 m in its Hover
                // call for touchdown. Give it an altitude-corrected waypoint
                // for approach and fast-rope. Never move the airframe directly.
                target.y+=100+goal;
                if(descending&&!jump&&!rope){
                    // Skids settle progressively during the last few metres.
                    // Keep the transport pilot on its normal hover controller.
                    if(owl){
                        float height=air.GlobalPosition().y-survey.site.y;
                        target.y+=Clamp(height-Lerp(.67f,1.95f,Clamp01((height-1.7f)*.65f)),.66f,4.5f);
                    }else target.y-=2.4f;
                }
                phase=unloading?"Deploying":descending?"Final":"Braking";
            }
            // The native transport chooser refreshes this field once a second.
            // An explicit delivery owns that decision, so supply the distance too.
            // Otherwise a tiltwing can keep the takeoff terrain warning latched
            // at full collective for the entire inbound leg.
            rotorRange(active)=d;
            aim(active)=target;rotorAlt(active)=above;
            if(mapOrder&&waitingAtLZ||!descending||!survey.valid||Busy||d>5)return;
            bool ready=air.rb.linearVelocity.sqrMagnitude<1.96f&&air.transform.up.y>.981f;
            if(rope)ready&=Abs(air.GlobalPosition().y-survey.site.y-clearance)<1.75f&&!air.IsLanded()&&(!owl||owl.Condition()=="READY");
            else if(jump)ready&=air.radarAlt>=105f;
            else ready&=mapOrder&&collectingFlight?air.IsLanded()&&air.radarAlt<1.25f:owl?owl.Condition()=="ON FOOT":deck&&deck.Grounded;
            if(!ready){entry=-1;return;}
            if(entry<0){entry=Time.time;return;}
            if(Time.time-entry<.58f)return;
            if(!unloading&&(!survey.Recheck()||rope&&!ClearRopes())){
                survey.Again();entry=-1;descending=false;return;
            }
            if(mapOrder&&collectingFlight){waitingAtLZ=unloading=true;return;}
        Send();
        }
        bool ClearRopes(){
            if(deck)return TailLine.Suitability(deck)==null&&survey.RopeClear(air.transform.TransformPoint(deck.edge+TailLine.hitch));
            if(!owl||owl.Condition()!="READY")return false;
            foreach(var line in owl.lines)if(!line||!survey.RopeClear(line.position))return false;
            return true;
        }
        void Send(){
            if(Aboard==0||Busy)return;
            if(DispatchLeft==0){unloading=true;return;}
            if(deck)deck.AutomaticDrop();else if(owl)owl.Request();
            unloading|=Busy;
        }
        int passes;
        bool outbound;
        float releaseWidth;
        void FlyPast(){
            var active=(AIPilotTransportState)state;
            var target=survey.valid?survey.site:mark.at;
            V delta=target-air.GlobalPosition();delta.y=0;
            float range=delta.magnitude;
            var control=air.GetInputs();
            // Use a slower straight run for more than a single squad.
            // The crosswind turn retains the normal transport airspeed.
            bool run=deck.seats.Length>8&&!outbound&&
                (heading.sqrMagnitude>.5f||range<4900&&V.Dot(air.transform.forward,delta.normalized)>.9f);
            float v=air.GetAircraftParameters().takeoffSpeed;
            float speed=run?Clamp(v*1.083f,82,91):Clamp(v*1.46f,85,111);
            control.throttle=Clamp01(.53f+(speed-air.speed)*.062f);
            control.customAxis1=1;
            flyAlt(active)=225;
            // Give a loaded jet room to turn and get back on the same
            // marker. A short turn from the ramp edge can orbit it forever.
            if(outbound){
                if(Busy||deck.returning||V.Dot(delta,heading)>-3680){
                    aim(active)=target+heading*8500;return;
                }
                heading=V.zero;outbound=false;phase="Return pass";
            }
            if(heading.sqrMagnitude<.5f&&range<Max(3900,Min(5500,(21.5f+Aboard*.265f)*speed+760))&&
               V.Dot(air.transform.forward,delta.normalized)>.9f)heading=delta.normalized;
            if(heading.sqrMagnitude>.5f){
                float along=V.Dot(delta,heading);
                float lateral=(delta-heading*along).sqrMagnitude;
                target+=heading*8500;
                // Start the file before reaching the release corridor. Its
                // physical length is capped, even with all 64 seats occupied.
                float lead=(21.3f+Min(64,Aboard)*.31f)*Max(speed,air.speed);
                if(survey.valid&&!unloading&&!Busy&&along<=lead&&along>0&&lateral<220*220&&
                   air.radarAlt>105&&air.speed<130&&air.transform.up.y>.93f&&air.rb.linearVelocity.y> -10){
                    // Keep a fresh 48/64-seat load in complete eight-person
                    // sections. Do not send the back half into the aisle
                    // only to reverse everyone when the first pass ends.
                    int wave=Aboard>32?((Aboard+15)/16)*8:Aboard;
                    releaseWidth=Clamp((3.7f+wave*.26f)*air.speed,480,977);
                    Send();
                    if(unloading)deck.queued=Min(deck.queued,wave);
                    deck.approachFile=unloading;phase="Dispatch";
                }
                // Lead the desired ground position by the canopy's forward
                // drift. Never chase a missed release into the sea.
                float error=along-Clamp(air.speed*3.85f,280f,500f);
                if(deck.approachFile)
                    deck.overZone=Abs(error)<=releaseWidth&&lateral<230*230;
                if(DispatchLeft>0&&(!unloading?along< -100:!Busy||error< -releaseWidth-32)){
                    deck.overZone=false;
                    if(Busy&&!deck.returning)deck.StandDown();
                    deck.approachFile=unloading=false;
                    phase="Reforming";
                    outbound=true;
                    if(++passes>=5)survey.exhausted=true;
                }
            }
            aim(active)=target;
        }
        bool PreferredField(GlobalPosition target,out Airbase field,out RunwayQuery query)=>
            PreferredField(air,target,out field,out query);
        internal static bool PreferredField(Aircraft air,GlobalPosition target,out Airbase field,out RunwayQuery query){
            var p=air.GetAircraftParameters();
            query=new RunwayQuery{
                RunwayType=RunwayQueryType.Landing,
                MinSize=p.takeoffDistance,
                LandingSpeed=Sqrt(air.GetMass()/air.definition.aircraftInfo.maxWeight)*p.landingSpeed,
                TailHook=air.weaponManager.HasTailHook()
            };
            field=air.NetworkHQ?air.NetworkHQ.GetNearestAirbase(target.ToLocalPosition(),query):null;
            return field;
        }
        // Join the native traffic pattern for the friendly runway nearest the
        // authored mark. Leave its clearance, glideslope and steering to the game.
        internal bool RequestStrip(Pilot p,ref Airbase field,ref Airbase.Runway.RunwayUsage use,ref float speed){
            if(!Live||!fixedWing||jump||pilot!=p||p.currentState!=p.AILandingState)return false;
            if(PreferredField(mark.at,out var chosen,out var query)){
                var ok=chosen.RequestLanding(air,query);
                if(ok.HasValue){
                    field=chosen;use=ok.Value;
                    speed=query.LandingSpeed;
                    return true;
                }
            }
            return false;
        }
        IEnumerator Runway(WaitForSeconds wait){
            phase="Airfield";
            if(!PreferredField(mark.at,out _,out _)){
                LittleOwl.Log.LogWarning("No usable friendly runway for "+air.name);
                yield break;
            }
            pilot.SwitchState(pilot.AILandingState);
            float timeout=Time.time+(mark.at-air.GlobalPosition()).magnitude/54f+480f;
            bool braking=false;
            while(Live&&pilot&&!pilot.dead&&pilot.currentState!=null&&deck){
                if(!braking&&Time.time>timeout)yield break;
                // The native pilot hands off to taxi during rollout, several
                // seconds before IsLanded becomes true. With no available
                // exit it can eject at walking speed. Brake during rollout,
                // but require the normal full stop before opening the ramp.
                if(!braking&&air.radarAlt<.8f&&air.rb.linearVelocity.sqrMagnitude<17*17&&
                   (deck.Grounded||pilot.currentState==pilot.AITaxiState||pilot.currentState==pilot.AILandingState)){
                    if(air.NetworkHQ.AnyNearAirbase(air.transform.position,out var apron)&&
                       apron.AircraftIsOnRunway(air,true,out var strip))strip.DeregisterLanding(air);
                    pilot.SwitchState(pilot.parkedState);
                    phase="Stopping";braking=true;
                }
                if(braking&&deck.Grounded&&air.rb.linearVelocity.sqrMagnitude<1.0f){
                    if(!unloading){Send();phase="Deploying";}
                    if(unloading&&!Busy&&Aboard==0){
                        pilot.flightInfo.LastCargoDelivery=Time.timeSinceLevelLoad;
                        yield return new WaitForSeconds(4);
                        // A plain airstrip may have no taxi network or service point.
                        // Native taxi disembarks the pilot there by ejecting them.
                        if(Live&&pilot&&!pilot.dead&&pilot.currentState==pilot.parkedState&&
                           air.NetworkHQ.AnyNearAirbase(air.transform.position,out var at)&&
                           pilot.flightInfo.HasTakenOff&&at.AircraftIsOnRunway(air,true,out var runway)&&
                           at.TryGetNearestServicePoint(air.transform.position,out _)&&
                           (!at.GetTaxiNetwork().Exists()||runway.TryGetExitTaxiPoint(air.transform,0,out _))){
                        // A previous taxi attempt can latch a disembark request.
                        pilot.AITaxiState=new AIPilotTaxiState();
                            pilot.SwitchState(pilot.AITaxiState);
                        }
                        yield break;
                    }
                }
                if(Time.time>timeout+160)yield break;
                yield return wait;
            }
        }
    }
}
