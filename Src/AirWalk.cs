using UnityEngine;
using Q=UnityEngine.Quaternion;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;
namespace AH16N.Airborne {
    // An anchor is written in deck coordinates or map coordinates. It stays
    // fixed until toe-off. A leg in swing can adjust its next landing point.
    internal sealed partial class Person {
        internal struct Sole {
            internal V pos,to;
            internal Q facing,heading,land,roll;
            internal float rise;
            internal bool supported,nextSupported;
        }
        Sole leftBoot,rightBoot;
        int swing;
        bool pushStride;
        static readonly Q outLeft=Q.Euler(0,-5,0),outRight=Q.Euler(0,5,0);
        float step,interval,lastFoot,lastSpeed,upperStride;
        V strideOrigin,stepForward;
        float curve;
        float lastHipY;
        bool haveStride,hipRising;
        internal float knee;
        internal int steps;
        internal V FootL=>leftBoot.pos;
        internal V FootR=>rightBoot.pos;
        internal float Plant=>swing==0?0:swing*(1-step);
        // These functions use continuous support coordinates, even through
        // large map-origin shifts. Physics queries always use local coordinates.
        internal V Surface(V at,out Q tilt)=>SoleSurface(at,out tilt,out _);
        V SoleSurface(V at,out Q tilt,out bool supported){
            supported=false;
            if(localSoles)return HatchFloor(at,out tilt);
            if(on)return on.Project(at,out tilt);
            tilt=Q.identity;
            var point=new GlobalPosition(at).ToLocalPosition();
            if(Transport.Support(point+V.up*.54f,1.28f,out var ground,out var n)){
                tilt=Q.FromToRotation(V.up,n);
                supported=true;
                return ground.ToGlobalPosition().AsVector3();
            }
            return at;
        }
        internal static float Ease(float u){u=Clamp01(u);return u*u*(3-2*u);}
        internal static float E(float a,float b,float u)=>Ease((u-a)/(b-a));
        internal void Feet(V support,Q yaw,float separation=.115f,float lead=0){
            stanceKnown=haveStride=hipRising=false;
            swing=0;step=0;
            for(int k=-1;k<=1;k+=2){
                ref var foot=ref(k<0?ref leftBoot:ref rightBoot);
                foot.pos=SoleSurface(support+yaw*new V(k*separation,0,k*lead),out foot.roll,out foot.supported);
                foot.facing=yaw*Q.Euler(0,k*7,0);
            }
        }
        // Only reuse a completed, unchanging stance on solid ground. Feet
        // defined in carrier space and all live steps always sample the surface.
        bool stanceKnown,cacheFooting,stanceTread;
        // Special stances own their ankle clearance, notably the medic's
        // rear boot. A cached kneel must not cross that ownership change.
        bool PlainStep(float now)=>injury==null&&assisting==null&&!ride&&van==null&&
            !stationKeeping&&collect==null&&!vaulting&&prone<=0&&!RaisingOrder&&
            !Sheltered&&coverBlend<=0&&raiseBlend<=0&&turnIntoCover==0&&!Signalling(now);
        GlobalPosition stancePoint;
        Q stanceDir,stanceL,stanceR;
        V soleL,soleR;
        float nominal,solved,soleKnee,solePlant,soleSplit;
        bool LockedFeet(ref Posture pose,ref float height){
            cacheFooting=state==State.Field&&pace==0&&lastSpeed==0&&upperStride==0&&swing==0&&!hipRising&&
                (knee==0||knee==1&&managedKnee&&IsLow&&upperSet==1)&&van==null&&!ride;
            if(!cacheFooting){stanceKnown=false;return false;}
            // Once the knee is actually down the boot solve is rigid too. Upper body,
            // muzzle and terrain contacts continue independently.
            if(stanceKnown&&height==nominal&&soleKnee==knee&&soleSplit==upperSet&&stancePoint.Equals(boots)&&stanceDir.Equals(facing)&&
               (knee==0||stanceTread==PlainStep(pose.time-seed))){
                pose.plantedKnee=solePlant;
                pose.footL=soleL;pose.footR=soleR;pose.rotL=stanceL;pose.rotR=stanceR;
                height=solved;return true;
            }
            nominal=height;return false;
        }
        void SaveFeet(ref Posture pose,float height){
            stanceKnown=swing==0&&!hipRising;
            if(!stanceKnown)return;
            stancePoint=boots;stanceDir=facing;solved=height;
            soleKnee=knee;solePlant=pose.plantedKnee;soleSplit=upperSet;
            soleL=pose.footL;soleR=pose.footR;stanceL=pose.rotL;stanceR=pose.rotR;
        }
        // A weighted boot rolls over several parts of its curved sole.
        // z is the contact station along the shoe. The slightly longer
        // arc is the distance rolled along the deck before this point holds.
        static V RollAnkle(Q rotation,float pitch){
            float depth,z,arc;
            if(pitch< -8.13f){depth=.100f;z=-.095f;arc=-.09521f;}
            else if(pitch<1.31f){depth=.103f;z=arc=-.074f;}
            else if(pitch<7.94f){depth=.098f;z=.144f;arc=.14406f;}
            else if(pitch<20.32f){depth=.092f;z=.187f;arc=.18748f;}
            else{depth=.082f;z=.214f;arc=.21627f;}
            return rotation*new V(0,depth,-z)+V.forward*arc;
        }
        static float FootPitch(float trail,float push,float incline,bool flying,float progress,float stepUp=0){
            float flat=Max(0,push-.067f),down=Max(0,push-.2f);
            float lift=Lerp(409f*flat*flat,368f*down*down,incline);
            float excess=Max(0,lift-50f);
            lift-=excess*excess/(23f+excess);
            float strike=20f*E(.021f,-.301f,trail);
            if(flying){
                lift*=1-E(0,.652f,progress);
                strike*=E(.53f,.884f,progress);
            }
            // The toe extends the lever as the boot rolls. A fixed ankle
            // pivot needed much more angle, especially at the downhill seam.
            float leverage=Lerp(1,.724f,E(3.8f,27f,lift)*(1-stepUp));
            return lift*leverage-strike;
        }
        // Center is the projection of the hip on the moving deck.
        // At touch-down the hip must already be within reach of the new support.
        // A flat horizontal distance cap alone loses this on side-steps and slopes.
        static float LegDrop(V foot,int sign){
            float dx=foot.x-(sign<0?-.114f:.108f),dz=foot.z-.007f;
            float full=sign<0?.755f:.750f;
            return .001f-foot.y-Sqrt(Max(.1521f,full*full-dx*dx-dz*dz));
        }
        bool WalkFeet(ref Posture pose,V center,Q head,V travel,float dt,float speed,ref float stand,float strafe=0,bool outbound=false,Rider.PosePass pass=null){
            bool fieldStep=!on&&!localSoles&&state==State.Field;
            var delta=center-strideOrigin;
            bool follow=(fieldStep||outbound)&&haveStride&&dt>.0001f&&dt<.118f&&delta.sqrMagnitude<.56f;
            if(follow){
                // The soldier may be looking sideways, braking against cover, or
                // taking a shorter step than requested. Predict from actual travel.
                delta.y=0;
                float achieved=delta.magnitude/dt;
                if(achieved>.11f)travel=delta;
                speed=Min(speed,achieved+.026f);
            }
            strideOrigin=center;
            haveStride=fieldStep||outbound;
            bool moving=speed>.08f;
            float run=InverseLerp(1.7f,4.2f,speed),rate=Min(speed,5.5f);
            float accel=Clamp((speed-lastSpeed)/Max(.001f,dt),-6.3f,3.45f);
            lastSpeed=speed;
            float beat=moving?Min(Clamp(.425f-.069f*rate,.16f,.342f),.568f/rate):.284f;
            // Shorter, deliberate steps on steep vehicle ramps. The boot
            // clears the local tread rather than a high point in midair.
            if(outbound&&moving){
                // A loaded stride, with a small personal variation in cadence.
                // Match distance covered without speeding up the swing phase.
                float length=.697f+.014f*Sin(seed*.79f);
                beat=Min(Lerp(.419f,.339f,E(1.15f,2.24f,rate)),length/Max(.25f,rate));
            }
            if(localSoles&&moving)beat=Lerp(beat,Min(beat,.303f),E(.357f,.633f,grade));
            V direction=travel.sqrMagnitude>.0001f?travel.normalized:head*V.forward;
            // In a lateral transfer the outside foot opens first. Leave room
            // for the inside foot to follow without crossing either shin.
            // Free travel has a longer ground contact than shuffling at a corner.
            // Keep the ramp, boarding, guard and low stance timing separate.
            V heading=head*V.forward;
            if(fieldStep){
                float yaw=follow?Clamp((stepForward.z*heading.x-stepForward.x*heading.z)/dt,-3.9f,3.9f):0;
                curve=Lerp(curve,yaw,Min(1f,dt*18f));
                stepForward=heading;
            }
            bool open=fieldStep&&!ride&&van==null&&!stationKeeping&&collect==null&&knee<.001f&&guardAmount<.05f;
            float turning=open?E(.32f,2.13f,Abs(curve)):0;
            float flow=fieldStep&&!ride&&van==null&&!stationKeeping&&collect==null&&knee<.001f&&moving
                ?E(.25f,1.08f,speed)*E(.53f,.925f,V.Dot(heading,direction))*(1-E(.01f,.25f,guardAmount)):0;
            if(outbound)flow=E(.13f,1.12f,speed);
            float room=outbound?0:flow*(1-.82f*turning)*(1-.87f*E(.37f,2.45f,Abs(accel)));
            if(room>0)beat=Lerp(beat,Min(Lerp(.433f,.278f,E(1.08f,3.44f,speed)),Lerp(.7f,.908f,run)/Max(.1f,speed)),room);
            float stable=fieldStep?guardAmount:0;
            V along=stable>0?head*V.right:V.zero;
            float across=stable>0&&moving?V.Dot(along,direction):0;
            float lateral=stable*E(.33f,.805f,Abs(across));
            if(lateral>0)beat=Lerp(beat,Clamp(.292f-rate*.061f,.201f,.278f),lateral);
            float width=Lerp(.103f,.078f,run)+stable*.063f+lateral*.022f;
            float split=fieldStep&&upperSet!=0?Ease(upperSet)*(1-E(.045f,.557f,knee))*(1-E(.09f,.92f,speed)):0;
            width=Lerp(width,Lerp(.068f,.052f,run),flow)+.075f*turning;
            if(turning>0)beat=Lerp(beat,Min(beat,Lerp(.293f,.218f,E(.81f,2.56f,speed))),turning);
            width+=split*Lerp(.047f,.014f,stable);
            bool brace=stable>0&&peekSide!=0&&!overTop&&(shelter==Shelter.Lean||shelter==Shelter.Look);
            if(brace){
                width=Max(width,.233f*stable);
                beat=Min(beat,.218f);
            }
            bool kneeling=!on&&knee>.001f;
            float set=kneeling?E(.006f,managedKnee?.434f:.269f,knee):0;
            // A trailing knee is still bent for most of the first step out of a kneel.
            // Aim that step at the posture at touchdown, before it has to bear weight.
            bool rising=fieldStep&&managedKnee&&!IsLow&&prone<=.001f;
            // The Condor's wider tripod brings its rear-left pad under the
            // usual lead toe. Shorten only the gunner's kneeling step, so
            // the sole still lands through the normal swing and floor solve.
            bool shortPlant=kneeling&&stationKeeping&&crew!=null&&crew.cart&&crew.gun==this&&crew.Anchored;
            V Left(int s,float remaining=0){
                // Step back before lowering. Put the lead ankle almost under
                // the raised knee, never directly beside the down knee.
                float stride=s<0?(shortPlant?.062f:managedKnee?.421f:.187f):(managedKnee?-.536f:-.522f);
                float atRest=brace?-s*.119f:-s*(stable*.034f+split*(s<0?.176f:.123f));
                float plant=rising&&s>0&&remaining>0&&moving?
                    Min(set,E(.055f,.703f,knee-2.14f*remaining)*(1-E(.12f,.655f,speed))):set;
                return center+head*new V(s*(width+.072f*plant),0,Lerp(atRest,stride,plant));
            }
            V Candidate(int s){
                float remaining=Max(0,interval*(1-step)-(outbound?(step==0?dt:0):dt*.5f));
                float terminal=Clamp(speed+accel*remaining,0,Max(speed,2.2f));
                float lead=outbound?Min(.271f,terminal*beat*.432f):Min(.301f+.142f*room,terminal*beat*Lerp(.537f,.524f,room));
                if(outbound){
                    // Travel is longitudinal. The move away from the bench is
                    // already slowing by the time the next heel bears weight.
                    float length=(speed+terminal)*.5f*remaining+lead;
                    float decline=E(-.135f,.22f,on.cabin.sill-center.z+length);
                    V next=Left(s,remaining)+heading*(length-decline*Lerp(.098f,.118f,E(.132f,.185f,on.grade)));
                    float lateralStep=(on.cabin.PathX(slot)-center.x)*(1-Exp(-2.73f*remaining));
                    next.x+=Clamp(lateralStep,-.88f*remaining,.88f*remaining);
                    if(pushStride)next.z=on.LeaveZ+.204f;
                    if(on.cabin==Cabin.Tarantula){
                        // The hinge is a real step. Commit to one side of the
                        // riser at toe-off and keep the entire outsole clear.
                        float dz=next.z-on.Hinge;
                        if(dz>-.125f&&dz<.254f){
                            bool over=step>0?(s<0?leftBoot.to:rightBoot.to).z<on.Hinge:dz<.023f;
                            next.z=on.Hinge+(over?-.125f:.254f);
                        }
                    }
                    return next;
                }
                V aim=Left(s,remaining)+direction*((speed+terminal)*.5f*remaining+lead);
                if(open&&turning>.01f){
                    // Project the next foot across the curved path, then bound the
                    // correction against the support foot. Never slide a planted boot.
                    V right=head*V.right;
                    float arc=Clamp(curve*remaining,-.65f,.65f);
                    aim+=right*(arc*(lead+.5f*speed*remaining));
                    V support=s<0?rightBoot.pos:leftBoot.pos;
                    V normal=right-heading*arc;
                    float gap=s*V.Dot(aim-support,normal);
                    if(gap<.157f)aim+=right*(s*Min(.176f,.157f-gap)*turning);
                }
                if(lateral>.001f){
                    aim+=along*(s*.026f*lateral);
                    V support=s<0?rightBoot.pos:leftBoot.pos;
                    float gap=s*V.Dot(aim-support,along);
                    if(gap<.166f)aim+=along*((.166f-gap)*s);
                }
                return aim;
            }
            if(swing==0){
                // With an established alternating gait the stance-distance
                // test cannot choose the next foot. Keep it for starts and turns.
                float dl=0,dr=0;
                if(!moving||lastFoot==0){
                    dl=(Left(-1)-leftBoot.pos).sqrMagnitude;dr=(Left(1)-rightBoot.pos).sqrMagnitude;
                }
                // cos(27 degrees / 2). Do the angular threshold in quaternion
                // space to avoid two acos calls for every pair of planted boots.
                const float turnDot=.97236992f;
                bool rotating=!moving&&(Abs(Q.Dot(head,rightBoot.facing))<turnDot||Abs(Q.Dot(head,leftBoot.facing))<turnDot);
                if(moving||Max(dl,dr)>(brace?.0026f:set>.97f?.0051f:split>.91f?.0064f:.0324f)||rotating){
                    swing=moving&&lastFoot!=0?-(int)lastFoot:dl>dr?-1:1;
                    if(managedKnee&&knee>.151f&&knee<.85f&&!moving&&dr>.028f)swing=1;
                    else if(lateral>.44f&&V.Dot(rightBoot.pos-leftBoot.pos,along)<.401f)
                        swing=across>0?1:-1;
                    pushStride=false;
                    interval=!moving&&kneeling?(managedKnee?.256f:.251f):beat;step=0;
                    // On the first accelerating strides the heel can already be behind
                    // the hip. Time the next landing to the remaining supporting reach.
                    if((fieldStep||outbound)&&moving&&speed>.37f&&speed<3.36f&&accel>.42f&&!kneeling){
                        V support=swing<0?rightBoot.pos:leftBoot.pos;
                        if(speed<1.61f&&(rotating||(center-support).sqrMagnitude>.078f))interval=Min(interval,.267f);
                        float distance=.459f-V.Dot(center-support,direction);
                        float advance=interval*(speed+.5f*accel*interval);
                        if(advance>distance){
                            float reachable=2*Max(0,distance)/(speed+Sqrt(speed*speed+2*accel*Max(0,distance)));
                            interval=Min(interval,Max(Max(beat*.76f,.171f),reachable));
                        }
                    }
                    ref var foot=ref(swing<0?ref leftBoot:ref rightBoot);
                    if(outbound&&dt>.0001f&&dt<.075f){
                        // Bound the phase by the actual planted ankle. Do this
                        // once at toe-off, so the swing never speeds up midair.
                        V support=swing<0?rightBoot.pos:leftBoot.pos;
                        float downhill=E(-.17f,.42f,on.cabin.sill-center.z);
                        float trail=V.Dot(center-support,heading);
                        float load=.418f+downhill*.081f-trail;
                        // Share the adjustment to the pressure step across
                        // several strides. Pick the last heel strike at toe-off,
                        // not by teleporting a swinging foot to the ramp end.
                        if(!stepping&&speed>.76f){
                            float reach=center.z-on.LeaveZ+speed*dt-.367f;
                            if(reach>.048f&&reach<3.55f){
                                float count=Max(1,Ceil((reach-.05f)/Min(.704f,speed*.419f)));
                                pushStride=count==1;
                                interval=Clamp(reach/(count*speed),pushStride?.192f:.25f,.426f);
                            }
                        }
                        float tickLimit=1+Floor(load/(Max(.24f,speed)*dt)+.04f);
                        interval=Max(4f,Min(Round(interval/dt),Max(Ceil(.77f*interval/dt),tickLimit)))*dt;
                    }
                    foot.to=SoleSurface(Candidate(swing),out foot.land,out foot.nextSupported);
                    foot.heading=head*(swing<0?outLeft:outRight);
                    foot.rise=outbound?.074f:(managedKnee&&!moving&&swing<0?.07f:.099f)+.066f*run-flow*(.044f+.011f*run)-.038f*lateral-.043f*split-.023f*E(.66f,1.5f,speed)*Ease(upperSet)*E(3.25f,1.69f,speed)+.45f*Abs(foot.to.y-foot.pos.y);
                }
            }
            float phase=0,cycleCos=0;
            if(swing!=0){
                ref var foot=ref(swing<0?ref leftBoot:ref rightBoot);
                // Allow a short aerial phase in a sprint. Elliptic motion goes
                // through the planted pose rather than snapping back to rest.
                step+=dt/interval;
                if(outbound&&step>=1f-.46f*dt/interval)step=1;
                // If an order or obstacle arrests the body during a stride,
                // shorten the moving leg while it is still off the ground.
                // The supporting sole must never slide to make room.
                if(step<.75f+.068f*turning&&(moving||kneeling||fieldStep||outbound)){
                    V to=Candidate(swing);
                    float err=(to-foot.to).sqrMagnitude;
                    if(err>(outbound?.00024f:Lerp(.0036f,.0014f,turning))){
                        float rateTo=outbound?23f:fieldStep&&!moving?21f:15f+6f*turning;
                        foot.to=SoleSurface(V.Lerp(foot.to,to,dt*rateTo),out foot.land,out foot.nextSupported);
                        foot.heading=Q.Slerp(foot.heading,head,dt*8);
                    }
                }
                phase=Sin(PI*Min(step,1));
                if(step>=1){
                    foot.pos=foot.to;foot.facing=foot.heading;foot.roll=foot.land;foot.supported=foot.nextSupported;lastFoot=swing;swing=0;
                    steps++;
                    if(speed>.202f&&(!on||!stepping)){
                        Noise n=(Noise)((int)(on?Noise.Deck0:Noise.Dirt0)+(steps+id)%3);
                        Foley(n,Min(.465f,.213f+speed*.087f),on?27f:15f,!on);
                    }
                }
            }
            // The clearance solver can halt the stride in one tick, e.g. a
            // second rescuer stepping into the lane. Stop the actual body
            // immediately but absorb that momentum through the chest. Keep
            // foot and contact timing tied to the true displacement.
            upperStride=state==State.Field?MoveTowards(upperStride,speed,dt*11.4f):speed;
            float swingAmount=Min(1f,speed*.72f)*phase;
            float upperSwing=Min(1f,upperStride*.72f)*phase;
            pose.pitch+=Clamp(upperStride*2.9f,0,14)+1.8f*upperSwing;
            pose.lean+=1.9f*phase*swing+strafe;
            float armTwist=swing*Lerp(4.1f,7.2f,InverseLerp(1.7f,4.2f,upperStride))*upperSwing;
            pose.twist+=armTwist;
            pose.stride=swing*phase*(1-.53f*Ease(upperSet));pose.motion=Clamp01(upperStride*.59f);
            if(flow>0){
                // Transfer onto the arriving leg before the opposite foot leaves.
                // Shoulder and hand rotation trail the pelvis through each contact.
                if(swing!=0)cycleCos=Cos(PI*Min(1f,step));
                float contact=swing!=0?-swing*cycleCos:lastFoot;
                float arc=swing*phase;
                if(outbound){pose.advance=flow;pose.waist=flow*(4.5f*contact-1.7f*arc);}
                float arm=.904f*contact-.426f*arc;
                pose.shift.x+=flow*Lerp(.027f,.015f,run)*(.69f*contact-.72f*arc);
                pose.lean+=flow*(1.42f*contact-.94f*arc);
                pose.twist+=flow*(arm*Lerp(3.15f,5.1f,run)-armTwist);
                pose.pitch+=flow*(.74f-1.62f*phase+.47f*arc);
                pose.stride=Lerp(pose.stride,(.68f*contact-.73f*arc)*(1-.53f*Ease(upperSet)),flow);
            }
            var goal=new FootFrame{
                dt=dt,speed=speed,step=step,interval=interval,knee=knee,flow=flow,swingAmount=swingAmount,phase=phase,cycleCos=cycleCos,
                outbound=outbound,follow=follow,fieldStep=fieldStep,localSoles=localSoles,kneeling=kneeling,
                protectToe=fieldStep&&!outbound&&(kneeling||flow>0)&&PlainStep(pose.time-seed),
                swing=swing,
                head=head,
                center=center,direction=direction,heading=heading,
                leftBoot=leftBoot,rightBoot=rightBoot
            };
            if(cacheFooting)stanceTread=goal.protectToe;
            if(pass!=null&&fieldStep&&swing!=0&&rig.CanProject){
                rig.ScheduleStep(this,in goal,in pose,stand,point,lastHipY,pass);
                return true;
            }
            goal.Project(this,ref pose,ref stand,ref lastHipY,out hipRising);
            return false;
        }

        // A snapshot taken after the contact raycasts and footfall cues. Ground
        // projection has no Unity object, clock, collider, or sound dependency.
        // Cabin and ramp traversal use the same math on the simulation thread.
        internal struct FootFrame {
            internal float dt,speed,step,interval,knee,flow,swingAmount,phase,cycleCos;
            internal bool outbound,follow,fieldStep,localSoles,kneeling,protectToe;
            internal int swing;
            internal Q head;
            internal V center,direction,heading;
            internal Sole leftBoot,rightBoot;
            // The .114 m roll pivot is behind the tip of the curved sole.
            // Lift only a deeply buried toe along world up. During toe-off
            // the swing already provides some or all of that clearance.
            static float TreadLift(Q slope,V rise,Q dir,float air){
                V up=slope*V.up;
                if(up.y<.77f)return 0;
                float depth=-V.Dot(up,rise+dir*new V(0,-.082f,.214f))-air*up.y;
                if(depth<=.020f)return 0;
                return Min(.080f,(depth-.008f)*E(.020f,.040f,depth)/up.y);
            }
            internal void Project(Person live,ref Posture pose,ref float stand,ref float lastHipY,out bool hipRising){
                Q inv=Q.Inverse(head);
                float bend=0;
                if(outbound){
                    // Get tall over the supporting foot. One shallow rise per step.
                    // The narrower Ibis has less headroom before the open ramp.
                    stand=.836f+flow*(.021f*phase*phase-.018f);
                    if(live.on.cabin==Cabin.Ibis)stand-=.025f*(1-E(.28f,1.4f,live.on.cabin.sill-center.z));
                    if(live.state==State.Ramp)stand-=.003f*E(0,.75f,live.on.cabin.sill-center.z);
                    stand-=.007f*(1-E(0,.105f,Time.time-live.spokeAt));
                }
                V forward=fieldStep?inv*direction:V.zero;
                for(int k=-1;k<=1;k+=2){
                    ref var foot=ref(k<0?ref leftBoot:ref rightBoot);
                    V at=foot.pos;Q dir=foot.roll*foot.facing;
                    float air=0,rollAngle=0;
                    if(swing==k){
                        float u=Ease(step);
                        // Let the knee lead the foot. The boot passes below the
                        // pelvis later, leaving a shorter reach before heel strike.
                        if(outbound)u=Lerp(u,step,.157f)-(.032f-.022f*step)*phase*phase;
                        at=V.Lerp(at,foot.to,u);
                        if(localSoles){
                            float floor=live.HatchFloor(at,out _).y;
                            float toe=Lerp(.092f,.071f,E(.32f,.68f,live.grade));
                            at.y=Lerp(at.y,floor,E(0,.26f,phase))+phase*toe;
                        }else{
                            air=phase*foot.rise*(1+flow*.16f*(1-2*step));
                            at.y+=air;
                            if(flow>0)at+=head*V.right*(k*.012f*flow*phase);
                        }
                        dir=Q.Slerp(dir,foot.land*foot.heading,u);
                        if(!outbound&&swingAmount>0)dir*=Q.Euler((13*Sin(step*2*PI)+flow*(4.4f+2.4f*cycleCos))*swingAmount,0,0);
                    }
                    if(!fieldStep&&live.on){
                        // Account for ramp angle changing while the sole is planted.
                        V floor=live.on.Project(at,out var slope);
                        if(swing!=k){at=floor;dir=slope*foot.facing;}
                        else if(outbound){
                            float tread=floor.y;
                            if(live.on.cabin==Cabin.Tarantula&&foot.pos.z>=live.on.Hinge&&foot.to.z<live.on.Hinge){
                                // Lift before the toes cross the step. Re-evaluating
                                // a discontinuous floor under a swinging ankle makes
                                // the leg jump with the full height of the curb.
                                V ledge=live.on.Project(new V(at.x,0,Min(live.on.Hinge-.001f,at.z)),out _);
                                float lift=Max(E(.008f,.408f,step),E(.51f,.252f,at.z-live.on.Hinge)*E(0,.13f,step));
                                tread=Lerp(live.on.cabin.deck,ledge.y,lift);
                            }
                            at.y=tread+phase*phase*Lerp(foot.rise,.030f,step);
                        }
                        else at.y=Max(at.y,floor.y);
                    }
                    // Pivot about the toe when dropping the right knee. Rotating
                    // around the ankle slides the toe through the floor.
                    V rise=dir*V.up*.103f;
                    if(outbound){
                        // Roll from the heel to the toe. Rotate about the point that
                        // is touching the deck, rather than lifting the whole boot.
                        float trail=V.Dot(center-at,heading);
                        // On a descending ramp the deck already raises the heel.
                        // Keep the sole down longer before rolling through the toe.
                        float incline=E(-.066f,.19f,live.on.cabin.sill-at.z);
                        // Roll through toe-off about the *old* footprint. Using
                        // the moving ankle as the pivot straightens the knee again
                        // for a few frames just as the other heel takes the load.
                        float push=swing==k?V.Dot(center-foot.pos,heading):trail;
                        // At the raised VL-49 hinge the lead boot climbs while the
                        // trailing boot still carries weight on the cabin floor.
                        // Roll that heel a little further as the hips rise so the
                        // support knee doesn't lock just before the weight transfer.
                        float stepUp=0;
                        if(live.on.cabin==Cabin.Tarantula&&live.on.walkOut){
                            float lip=center.z-live.on.Hinge;
                            stepUp=E(.38f,.08f,lip)*E(-.49f,-.28f,lip);
                        }
                        float pitch=FootPitch(trail,push,incline,swing==k,step,stepUp);
                        // The first footprint across the riser may be well ahead of
                        // the hips. Transfer the load to the ball as the body passes
                        // over that foot, then ease out during the following swing.
                        if(live.on.cabin==Cabin.Tarantula&&live.on.walkOut){
                            float ledge=live.on.Hinge-foot.pos.z;
                            if(ledge>0&&ledge<.36f&&push>0){
                                float rollOn=E(.013f,.204f,push)*(1-E(.21f,.437f,push));
                                if(swing==k)rollOn*=1-E(.04f,.52f,step);
                                pitch+=6.75f*rollOn*E(.36f,.174f,ledge);
                            }
                        }
                        pitch*=flow;
                        Q roll=Q.Euler(pitch,0,0);
                        rise=dir*RollAnkle(roll,pitch);
                        dir*=roll;
                        if(live.on.cabin==Cabin.Ibis){
                            // Bridge the raised Ibis seam under the forefoot while
                            // the planted heel is still on the flat cabin floor.
                            float z=at.z-live.on.Hinge;
                            if(z>-.13f&&z<.291f)at.y+=.022f*E(.291f,.183f,z)*E(-.13f,.032f,z);
                        }
                    }else if(flow>0){
                        // The forefoot stays on the ground while the heel lifts. Continue
                        // the same arc through toe-off before folding the leg under the hip.
                        float back=V.Dot(center-at,heading);
                        if(back>.112f){
                            float push=flow*E(.112f,.435f,back);
                            rollAngle=55f*push;
                            Q off=Q.Euler(rollAngle,0,0);
                            V toe=V.forward*.114f;
                            rise=dir*(toe+off*(V.up*.103f-toe));
                            dir*=off;
                        }
                    }
                    if(kneeling&&k>0){
                        pose.plantedKnee=E(.045f,.75f,knee);
                        float behind=V.Dot(center-at,heading);
                        float tilt=E(.018f,.414f,behind)*E(0,.792f,knee);
                        rollAngle=57*tilt;
                        Q r=Q.Euler(rollAngle,0,0);
                        V toe=new V(0,0,.114f);
                        rise=dir*(toe+r*(V.up*.103f-toe));
                        dir*=r;
                    }
                    V boot=inv*(at+rise-center-V.up*stand);
                    float need=LegDrop(boot,k);
                    if(swing!=k){
                        bend=Max(bend,need);
                        if(fieldStep&&speed>.33f&&swing!=0){
                            // Settle slightly before toe-off, while the rear boot still
                            // takes weight. Never anticipate farther than the next plant.
                            float lead=Min(.047f,Max(dt*1.19f,(1-step)*interval))*speed;
                            if(lead>.002f&&V.Dot(boot,forward)<-.135f)
                                bend=Max(bend,Lerp(need,LegDrop(boot-forward*lead,k),.65f));
                        }
                    }else if(!outbound&&step>(fieldStep?.075f:.42f)){
                        V ankle=foot.to+foot.land*foot.heading*V.up*.103f;
                        V plant=inv*(ankle-center-V.up*stand);
                        if(fieldStep)plant-=forward*(speed*interval*Max(0f,1-step));
                        // Anticipate a downward curb. At three metres per second a
                        // full step can last only ten frames. Waiting for mid-swing
                        // compresses all of the load transfer into two frames.
                        float depth=fieldStep?InverseLerp(.023f,.165f,center.y-foot.to.y):0;
                        float onto=E(.42f-.345f*depth,.961f,step);
                        bend=Max(bend,Min(.187f,Max(0,LegDrop(plant,k)))*onto);
                    }
                    // Apply after reach and hip projection so an ankle lift
                    // cannot change support, footsteps or body motion.
                    if(protectToe&&rollAngle>20.32f&&foot.supported&&(swing!=k||foot.nextSupported))
                        boot.y+=TreadLift(swing==k&&step>.5f?foot.land:foot.roll,rise,dir,air);
                    if(k<0){pose.footL=boot;pose.rotL=inv*dir;}
                    else {pose.footR=boot;pose.rotR=inv*dir;}
                }
                bend=Min(fieldStep?.182f:localSoles?.209f:.128f,bend);
                // Preserve the loaded ankle while the trailing foot leaves the
                // incline. Limit upward hip travel until the next step takes over.
                if(localSoles){
                    if(live.hipOnRamp){
                        float release=center.y+stand-live.boardHip-dt*(.816f+live.grade*speed*.831f);
                        if(release>bend)bend=Min(.213f,release);
                    }
                    live.boardHip=center.y+stand-bend;
                    live.hipOnRamp=true;
                }
                hipRising=false;
                if(outbound){
                    // The next boot is still moving. Its future landing point
                    // must not drive a second dip during the same step.
                    float available=stand-bend;
                    float adjusted=Min(available,live.deckHeight+.294f*dt);
                    live.deckHeight=adjusted;
                    bend=stand-adjusted;
                }else if(follow){
                    // Let a released leg unload over more than one frame. Use world
                    // height so the body crosses a pavement lip without a vertical snap.
                    float release=stand+(center.y-lastHipY)-dt*(.88f+.099f*speed);
                    if(release>bend+.0001f){
                        bend=Min(.182f,release);
                        hipRising=true;
                    }
                }
                if(fieldStep)lastHipY=center.y+(stand-bend);
                if(bend>.0001f){
                    stand-=bend;pose.footL.y+=bend;pose.footR.y+=bend;
                }
                if(outbound&&swing!=0){
                    // The unconscious straight-knee snap of a rigid two-link solve
                    // occurs just before heel strike. Fold the airborne leg through
                    // the last bit of extension, without moving a supporting boot.
                    ref V ankle=ref(swing<0?ref pose.footL:ref pose.footR);
                    V socket=new V(swing<0?-.114f:.108f,.001f,.007f);
                    V reach=ankle-socket;
                    float length=reach.magnitude;
                    float over=length-(swing<0?.727f:.722f);
                    if(over>0){
                        float give=over*over/(.018f+over);
                        ankle-=reach*(give*E(0,.39f,step)*(1-E(.53f,1f,step))/length);
                    }
                }
            }
        }
        internal void CommitStep(float y,bool easing){lastHipY=y;hipRising=easing;}
        internal float WalkHeight(float speed,float crouch){
            float p=Max(0,Sin(PI*step));
            float normal=.797f+.031f*p-.014f*Min(speed,3.3f);
            return Lerp(normal,.569f+.021f*p,crouch);
        }
    }
}
