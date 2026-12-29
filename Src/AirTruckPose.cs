using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal sealed partial class Person {
        internal Truck van;
        internal int baySeat,bedSide;
        internal float roadRelease,roadWeight;
        V localStart,localGround,localExit;
        Q localYaw;
        Posture truckFrom;
        // Use the outside lane to pass a rider already facing the step.
        // A direct diagonal across a bumper or the next man's boots is not
        // a usable approach, even if the assigned seat is very close.
        internal float aisleUntil,routeUntil;
        // Door traffic can stop short of a shared corner, particularly when the
        // next rider approaches from the other side. Sample actual motion only
        // while boarding, so a normal wait for a free seat never starts a detour.
        float laneCheck,laneDistance;
        int laneHalt;
        internal float checkBench;
        internal int slidingTo,benchMoves;
        float slideFrom;
        const float slideDuration=1.706f;

        internal void StartSlide(int slot,float now){
            slidingTo=slot+1;
            benchMoves++;
            slideFrom=now;
            roadRelease=now+slideDuration+.048f;
        }

        internal void ResetLane(){
            checkBench=0;slidingTo=benchMoves=0;
            laneCheck=0;aisleUntil=routeUntil=0;
            laneDistance=distance;laneHalt=halts;
        }
        internal bool FreeBoardingLane(float now){
            if(now<laneCheck||!ReadyForRamp)return false;
            bool stopped=laneCheck>0&&distance-laneDistance<.137f;
            bool wall=halts-laneHalt>2;
            laneCheck=now+1.04f+.29f*Abs(Sin(seed));
            laneDistance=distance;laneHalt=halts;
            if(!stopped||Shifting(now)||!advancing||now<checkQueue||
               Flat(meeting-boots).sqrMagnitude<.155f)return false;
            // Keep the same seat and turn. Use the existing checked walk around
            // rather than moving a rider through a teammate or a hull.
            var goal=meeting.ToLocalPosition();
            if(!wall){
                // Two walkers meeting nose-to-nose can keep edging forward by
                // millimetres. No terrain halt fires. Only one should step aside.
                var forward=Flat(goal-point).normalized;
                var close=Flight.action.space.Near(boots,1.25f);
                bool stepAside=false;
                while(close.Take(out var p)){
                    if(p==this||p.state!=State.Field||p.van!=van||p.Shifting(now))continue;
                    V offset=p.boots-boots;
                    if(Abs(offset.y)>.69f)continue;
                    offset.y=0;
                    float ahead=V.Dot(offset,forward);
                    if(ahead<=.19f||ahead>1.14f||offset.sqrMagnitude-ahead*ahead>.35f)continue;
                    if(p.advancing&&p.id>id&&V.Dot(Flat(p.meeting-p.boots),offset)<-.13f)continue;
                    stepAside=true;break;
                }
                if(!stepAside)return false;
                goal=point+new V(forward.z,0,-forward.x)*2.13f;
            }
            if(!MakeSpace(goal,now))return false;
            arrange=now+.42f;
            return true;
        }
        bool AroundTruck(float now){
            bool tray=van.Tray;
            if(!tray&&van.layout.Side)return false;
            var root=van.root;
            var local=root.InverseTransformPoint(point);
            if(local.sqrMagnitude>16*16)return false;
            // Don't keep aiming for a lane pinched by a berm on one side.
            // Commit to the real queue point and let the normal obstacle search
            // take the long way round instead of resetting it at each corner.
            if(van.door!=null&&routeUntil>now)return false;
            int side=tray?Truck.SignX(bedSide):local.x<0?-1:1;
            float edge=tray?van.Edge(bedSide,0).z:van.layout.sill.z;
            float end=tray?edge-5.85f:edge-1.69f;
            float offset=local.x*side;
            float target=tray?van.Edge(bedSide,baySeat).z:end;
            float longitudinal=Abs(target-local.z);
            if(tray?longitudinal<.63f||offset>3.92f:local.z<=(van.Rail?edge-.18f:end+.36f)||offset>4.45f)return false;
            if(now<arrange||Shifting(now))return true;
            arrange=now+.172f;
            bool front=local.z>(tray?edge-2.22f:0);
            float width=tray?3.26f:3.43f;
            float lane=side*width;
            float z=target;
            if(offset>.69f&&offset<width-.53f){
                // Square the shoulders away from the hull before turning.
                z=local.z;
            }else if(offset<=.69f){
                z=front?Max(local.z,Max(5.56f,van.mount.definition.length*.5f+1.61f)):Min(local.z,end);
            }
            V stage=root.TransformPoint(new V(lane,local.y,z));
            if(Footing.Leg(point,stage,out V usable,.281f)){
                way?.Clear();meeting=usable.ToGlobalPosition();advancing=true;
                marchSpeed=longitudinal<2.3f?1.77f:2.56f;
                prefer=Flat(usable-point).normalized;clearOfEdge=0;checkQueue=0;
            }else if(van.door!=null){
                if(aisleUntil<=0)aisleUntil=now+4.75f;
                if(now>=aisleUntil){
                    routeUntil=now+16f;aisleUntil=0;arrange=now;
                    way?.Clear();return false;
                }
                Travel(stage,now,false,false,true);
            }else Travel(stage,now,false,false,true);
            return true;
        }
        internal void ApproachTruck(V foot,float now){
            if(!ReadyForRamp)return;
            float range=Flat(point-foot).sqrMagnitude;
            if(range>.061f&&AroundTruck(now))return;
            if(range>1.54f*1.54f||range>.11f&&!Footing.Leg(point,foot,out _,.279f)){
                if(now<arrange||Shifting(now))return;
                arrange=now+.277f+.061f*Abs(Sin(seed));
                Travel(foot,now,range>24*24,false,true);
                return;
            }
            way?.Clear();meeting=foot.ToGlobalPosition();advancing=true;marchSpeed=1.71f;
            prefer=van.Tray?-Truck.SignX(bedSide)*Flat(van.root.right).normalized:-van.Axis;
            if(range<.51f){checkQueue=now+.26f;clearOfEdge=0;}
            if(range>.039f||V.Dot(direction,prefer)<.964f||knee>.035f||swing>0||pace>(van.door!=null?.76f:.48f)||tuck>.25f||
                !TerrainFit.Free(foot,this,null,.71f))return;
            if(!van.Tray){
                if(van.door!=null&&!van.Enter(this))return;
                OnBoarding(foot);
                return;
            }
            int b=bedSide;
            V edge=van.Edge(b,baySeat);Q toLocal=Q.Inverse(van.Facing(b));
            localStart=toLocal*(van.root.InverseTransformPoint(rig.Root.position)-edge);
            localGround=toLocal*(van.root.InverseTransformPoint(point)-edge);
            localYaw=toLocal*Q.Inverse(van.root.rotation)*rig.Root.rotation;
            truckFrom=priorDeck;
            Capture(false);
            van.Contact(this,true);Unwatch();
            spoken=0;time=0;pace=0;advancing=false;
            state=State.Mount;
        }
        internal bool ExitClear(V foot){
            if(!Footing.Leg(foot,foot+(van.Tray?Flat(van.root.right).normalized*Truck.SignX(bedSide):van.Axis)*1.29f,out _))return false;
            return !Physics.CheckCapsule(foot+V.up*.51f,foot+V.up*1.42f,.37f,
                PhysicsLayers.StaticsMask|PhysicsLayers.CockpitAndExternalMask,QueryTriggerInteraction.Ignore);
        }
        internal void GetOff(V ground,float now){
            if(!van.Tray){
                ExitWell(ground);return;
            }
            localExit=Q.Inverse(van.Facing(bedSide))*(van.root.InverseTransformPoint(ground)-van.Edge(bedSide,baySeat));
            time=0;spoken=0;state=State.Alight;
        }
        static void Ankle(ref Posture p,int k,V sole,Q dir,V hip,Q look){
            Q inv=Q.Inverse(look);
            V at=inv*(sole+dir*V.up*.103f-hip);
            Q rot=inv*dir;
            if(k<0){p.footL=at;p.rotL=rot;}
            else {p.footR=at;p.rotR=rot;}
        }
        static void GripRail(ref Posture p,int k,float w,V at,V hip,Q face,Q grip){
            var local=Q.Inverse(face);
            if(k<0){
                p.brace=w;p.leftGoal=local*(at-hip);p.leftFacing=local*grip;
            }else{
                p.release=w;p.rightGoal=local*(at-hip);p.rightFacing=local*grip;
            }
        }
        void RoadPose(V edge,Q deck,V hip,Q yaw,ref Posture p){
            facing=deck*yaw;
            V pelvis=edge+deck*hip;
            rig.Place(pelvis,facing);rig.AirPose(ref p);
            priorDeck=p;
            boots=(pelvis-.774f*V.up).ToGlobalPosition();
            SyncBody(pelvis+facing*V.up*.198f);
        }
        static readonly V sitRail=new V(0,.127f,-.154f);
        void RideAlong(float now){
            if(!van.Tray){RideMotor(now);return;}
            int r=bedSide;
            V edge=van.root.TransformPoint(van.Edge(r,baySeat));
            Q outboard=van.Facing(r),deck=van.root.rotation*outboard;
            V load=Q.Inverse(outboard)*van.lean;
            var seated=SeatedPose(now,V.ClampMagnitude(load*.36f,2.4f));
            seated.footL=new V(-.151f,-.517f,.308f+.012f*Sin(seed));
            seated.footR=new V(.153f,-.517f,.315f-.012f*Sin(seed));
            seated.look+=7*Sin(.83f*now+id);
            if(state==State.Mount)ClimbBed(now,edge,deck,seated);
            else if(state==State.Alight)LeaveBed(now,edge,deck,seated);
            else if(slidingTo!=0)CrossBench(now,edge,deck,seated);
            else RoadPose(edge,deck,sitRail,Q.identity,ref seated);
        }
        void ClimbBed(float now,V edge,Q deck,Posture seated){
            float u=Clamp01(time/(1.878f+.079f*Sin(seed)));
            float load=E(.02f,.278f,u),lift=E(.211f,.714f,u),turn=E(.465f,.884f,u),swingIn=E(.62f,.91f,u);
            float rest=E(.743f,1,u);
            float y=Lerp(localStart.y,.182f,lift)-.075f*Sin(PI*load)-.055f*E(.80f,.962f,u);
            V hip=new V(localStart.x*(1-load)+.067f*Sin(PI*lift),
                y,Lerp(Lerp(localStart.z,.389f,E(.09f,.50f,u)),sitRail.z,swingIn));
            Q yaw=Q.Slerp(localYaw,Q.Euler(0,180,0),load)*Q.Euler(0,-180*turn,0);
            var p=new Posture{
                time=now+seed,seat=rest,trail=truckFrom.trail*(1-load),
                secure=E(.003f,.181f,u)*(1-E(.78f,.983f,u)),
                lean=Lerp(Lerp(truckFrom.lean,-6,load)+14*turn,seated.lean,rest),
                pitch=Lerp(Lerp(truckFrom.pitch,14,load)+10*Sin(PI*lift),seated.pitch,E(.626f,1,u)),
                twist=Lerp(Lerp(truckFrom.twist,-18,E(.20f,.62f,u)),seated.twist,E(.66f,.94f,u)),
                look=Lerp(Lerp(truckFrom.look,16,load)+16*Sin(PI*turn),seated.look,rest),
                nod=Lerp(Lerp(truckFrom.nod,8,load)-24*Sin(PI*lift),seated.nod,E(.56f,1,u))
            };
            // Both soles begin at their last planted positions. Weight goes
            // onto the low stirrup first and the upper rung on the second step.
            for(int k=-1;k<=1;k+=2){
                V start=localStart+localYaw*(k<0?truckFrom.footL:truckFrom.footR);
                Q startQ=localYaw*(k<0?truckFrom.rotL:truckFrom.rotR);
                V foot=start-startQ*V.up*.103f;
                float step=k<0?E(0,.264f,u):E(.199f,.537f,u);
                float clear=k<0?E(.427f,.722f,u):E(.656f,.888f,u);
                float swing=k<0?E(.476f,.802f,u):E(.629f,.909f,u);
                var target=k<0?new V(.156f,-.993f,.205f):new V(-.135f,-.50f,.189f);
                var ankle=k<0?seated.footL:seated.footR;
                var rot=k<0?seated.rotL:seated.rotR;
                V to=sitRail+ankle-rot*V.up*.103f;
                Q dir=Q.Slerp(startQ,Q.Euler(0,180-k*11,0),step);
                foot=V.Lerp(foot,target,step)+new V(k*.035f,.098f,.079f)*Sin(PI*step);
                var raised=V.Lerp(target,to,clear)+new V(-k*.089f,.033f,.222f)*Sin(PI*clear);
                if(clear>0)foot=raised;
                dir=Q.Slerp(dir,Q.Euler(0,179,0),clear)*Q.Euler(11*Sin(PI*clear),-179*swing,0);
                dir=Q.Slerp(dir,rot,rest);
                Ankle(ref p,k,foot,dir,hip,yaw);
            }
            float reachLeft=E(.052f,.216f,u)*(1-E(.403f,.58f,u));
            float reachRight=E(.12f,.293f,u)*(1-E(.416f,.592f,u));
            GripRail(ref p,-1,reachLeft,new V(.29f,.033f,.014f),hip,yaw,Q.Euler(-4,175,54));
            GripRail(ref p,1,reachRight,new V(-.252f,.033f,.014f),hip,yaw,Q.Euler(-4,187,-58));
            Once(1,u>=.186f,Noise.Cloth,.237f);
            Once(2,u>=.262f,Noise.Deck2,.311f);
            Once(3,u>=.536f,Noise.Deck1,.282f);
            Once(4,u>=.886f,Noise.Buckle0,.25f);
            RoadPose(edge,deck,hip,yaw,ref p);
            if(u>=1){state=State.Road;time=0;roadRelease=van!=null&&team.dismount?Max(roadRelease,now+.21f):now+.21f;}
        }

        // Three short weight transfers. Travel is relative to the suspension so
        // the hips stay supported and the last pose is the new seat exactly.
        void CrossBench(float now,V edge,Q deck,Posture seated){
            int k=slidingTo-1;
            float u=Clamp01((now-slideFrom)/slideDuration);
            float d=(k-baySeat)*Truck.SignX(bedSide);
            float f=Clamp01((u-.097f)/.806f)*3,beat=f-Floor(f);
            float lift=Sin(PI*beat),brace=E(0,.099f,u)*(1-E(.871f,1,u));
            float along=(Floor(f)+E(.06f,.951f,beat))*(1.48f/3);
            var hip=sitRail+new V(along*d,.053f*lift*lift,.025f*brace);
            seated.look+=21*d*brace;
            seated.twist+=7*d*brace;
            seated.lean+=d*brace*(7*Cos(PI*beat)-3)*lift;
            seated.pitch+=brace*8+4*lift*lift;
            // The trailing hand bears weight on the bed while the hips pass it.
            // Move the palm forward only during the unweighted part of the cycle.
            float stride=1.48f/3;
            float push=Floor(f-.654f);
            float hand=E(.654f,1.298f,f-push);
            float reach=(push+hand)*stride-.082f;
            float release=Sin(PI*hand);
            int side=d<0?1:-1;
            V pad=new V(reach*d,.055f+.127f*release,-.035f-.045f*release);
            float braceHand=E(.01f,.153f,u)*(1-E(.842f,.978f,u));
            seated.secure=E(0,.13f,u)*(1-E(.866f,1,u));
            GripRail(ref seated,side,braceHand,pad,hip,Q.identity,Q.Euler(70,14*side,-54*side));
            if(side<0)seated.openLeft=braceHand;else seated.openRight=braceHand;
            float swing=Sin(2*PI*beat)*brace;
            seated.footL+=new V(-.049f*swing,.055f*Max(0,-swing*d),.024f*lift*lift);
            seated.footR+=new V( .049f*swing,.055f*Max(0, swing*d),.024f*lift*lift);
            RoadPose(edge,deck,hip,Q.identity,ref seated);
            if(u>=1){baySeat=k;slidingTo=0;}
        }

        void LeaveBed(float now,V edge,Q deck,Posture seated){
            float u=Clamp01(time/(1.104f+.065f*Sin(seed)));
            float set=E(0,.264f,u),drop=E(.271f,.755f,u),run=E(.718f,1,u);
            // A push from the sill, a brief unweighted fall, then flex the
            // knees. The pelvis keeps moving while the boots take the load.
            float t=Clamp01((u-.306f)/.45f);
            float compress=E(.71f,.845f,u)*(1-E(.858f,1,u));
            V hip=V.Lerp(sitRail,new V(.006f,.108f,.012f),set);
            hip.y+=.031f*E(.178f,.309f,u)-.036f*Sin(PI*set);
            float stepOut=E(.209f,.813f,u);
            hip.z=Lerp(hip.z,localExit.z,stepOut);
            hip.x=Lerp(hip.x,localExit.x,drop);
            hip.y=Lerp(hip.y,localExit.y+.749f,t*t)-.153f*compress;
            Q yaw=Q.Euler(0,-5.3f*Sin(PI*u),0);
            var p=new Posture{
                time=now+seed,seat=1-drop,trail=run,
                secure=E(.018f,.166f,u)*(1-E(.57f,.899f,u)),
                pitch=Lerp(Lerp(seated.pitch,12,set)+9*E(.26f,.41f,u),7f,drop)+14*compress,
                nod=Lerp(Lerp(seated.nod,14,set),3,drop),
                look=Lerp(seated.look,6,set),lean=seated.lean*(1-set)-2*Sin(PI*u),
                twist=Lerp(seated.twist,6,set)-4*run
            };
            float brush=E(.003f,.154f,u)*(1-E(.229f,.424f,u));
            GripRail(ref p,-1,brush,new V(-.306f,.055f,.013f),hip,yaw,Q.Euler(70,-14,54));
            GripRail(ref p,1,brush,new V(.306f,.055f,.015f),hip,yaw,Q.Euler(70,14,-54));
            for(int k=-1;k<=1;k+=2){
                Q dir=k<0?seated.rotL:seated.rotR;
                V low=sitRail+(k<0?seated.footL:seated.footR)-dir*V.up*.103f;
                V at=localExit+new V(k*.147f,0,k*.09f);
                float uFoot=Clamp01((u-(k<0?.277f:.26f))/(k<0?.512f:.49f));
                float arc=E(.142f,.75f,u);
                V step=V.Lerp(low,at,arc);
                step.y=Lerp(low.y,at.y,uFoot*uFoot);
                step.z+=.089f*Sin(PI*arc);
                step.y+=.012f*Sin(PI*arc);
                Ankle(ref p,k,step,dir*Q.Euler(13*Sin(PI*arc),0,0),hip,yaw);
            }
            Once(1,u>.125f,Noise.Buckle1,.233f);
            Once(2,u>.313f,Noise.Deck1,.285f);
            Once(3,u>.755f,Noise.Touch,.39f);
            RoadPose(edge,deck,hip,yaw,ref p);
            if(u<1)return;
            var launch=edge+deck*localExit;
            EndRide(launch);
        }
        void EndRide(V launch){
            facing=Q.LookRotation(Flat(facing*V.forward).normalized);
            boots=launch.ToGlobalPosition();
            meeting=boots+direction*(2.7f+Abs(Sin(seed))*1.14f);
            time=0;pace=.41f;lastSpeed=pace;tuck=.211f;relax=1;
            lastFoot=1;swing=0;step=0;knee=0;ready=0;clearOfEdge=0;
            Feet(boots.AsVector3(),facing,.147f,.09f);
            way?.Clear();stepCheck=0;holdGap=seekUntil=0;
            landings++;movedClear=false;state=State.Field;
            Capture(true);Flight.action.activeGround=true;
            var wagon=van;
            wagon.Contact(this,false);van=null;
            wagon.RememberPassenger(this,launch);
            wagon.FinishIfEmpty(team,Time.time);
        }
    }
}
