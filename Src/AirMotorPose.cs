using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal sealed partial class Person {
        bool localSoles;
        float walkSpan,walkDuration,walkDrop,grade,boardHip;
        bool hipOnRamp;
        V hatchStart,hatchArrival;
        Q hatchTurn;
        internal void OnBoarding(V feet){
            var tr=van.root;
            Q local=van.Rail?Q.Euler(0,180,0):van.layout.inward;
            var anchor=van.Rail?van.TailSeat(baySeat):van.layout.sill;
            var inv=Q.Inverse(tr.rotation*local);
            var world=tr.TransformPoint(anchor);
            localStart=inv*(rig.Root.position-world);
            localGround=inv*(feet-world);
            localYaw=inv*rig.Root.rotation;
            truckFrom=priorDeck;
            Capture(false);van.Contact(this,true);Unwatch();
            spoken=0;time=0;pace=0;advancing=false;
            state=State.Mount;
            if(!van.Rail)BeginAisle(inv*(point-world));
        }
        internal void ExitWell(V ground){
            var tr=van.root;
            if(van.Rail)localExit=Q.Euler(0,180,0)*(tr.InverseTransformPoint(ground)-van.TailSeat(baySeat));
            else localExit=van.layout.To(tr.InverseTransformPoint(ground));
            time=0;spoken=0;state=State.Alight;
            if(!van.Rail)BeginAisle(localExit);
        }
        V HatchFloor(V at,out Q slant){
            var door=van.door;
            float d=van.layout.reach;
            slant=Q.identity;
            float lip=van.layout.Platform;
            if(at.z>=-lip)at.y=0;
            else if(at.z< -d)at.y=Lerp(-door.rise,walkDrop,InverseLerp(-d,-d-.411f,at.z));
            else{
                slant=Q.Euler(-Atan2(door.rise,d-lip)*Rad2Deg,0,0);
                at.y=door.rise*((at.z+lip)/(d-lip))+.003f;
            }
            return at;
        }
        void BeginAisle(V start){
            var dock=van.door;
            var fit=van.layout;
            hatchTurn=dock.SitYaw(baySeat);
            hatchArrival=dock.Chair(baySeat)+hatchTurn*V.forward*(fit.Side?.056f:.419f);
            hatchArrival.y=0;
            hatchStart=start;
            walkDrop=start.y;
            walkSpan=Max(1,hatchArrival.z-hatchStart.z);
            grade=dock.rise/Max(.64f,fit.reach-fit.Platform);
            // Moving along a slope covers less horizontal ground per step.
            // Match foot cadence to the actual travel along that surface.
            walkDuration=(walkSpan+fit.reach*(Sqrt(1+grade*grade)-1))/(1.726f+.072f*Sin(seed))+.202f+.246f*E(.374f,.69f,grade);
            hipOnRamp=false;
            localSoles=true;knee=0;swing=0;lastSpeed=0;
            if(state==State.Mount)SetBoots(localStart,localYaw,truckFrom);
            else{
                var pose=SeatedPose(Time.time,V.zero);
                SetBoots(dock.Chair(baySeat),hatchTurn,pose);
            }
            localSoles=false;
        }
        void RideMotor(float now){
            var tr=van.root;
            if(van.Rail){
                Q back=Q.Euler(0,180,0);
                V edge=tr.TransformPoint(van.TailSeat(baySeat));
                var seated=SeatedPose(now,-van.lean*.24f);
                seated.footL=new V(-.152f,-.517f,.312f);
                seated.footR=new V(.151f,-.517f,.299f);
                // Lean clear of the pack on the hull. Turn the eyes and neck
                // outward in staggered glances while the body rides the seat.
                float phase=now*(.73f+.062f*Sin(seed))+seed;
                float glance=E(.16f,.91f,Sin(phase));
                float side=baySeat*2<van.layout.count?1:-1;
                seated.pitch+=14+1.25f*Sin(phase*.83f);
                seated.nod+=-7.2f+2.4f*Sin(phase*1.32f)-2*glance;
                seated.look=Lerp(seated.look,side*(29+4*Sin(seed)),.81f*glance);
                if(state==State.Mount)StepRail(now,edge,tr.rotation*back,seated);
                else if(state==State.Alight)LeaveBed(now,edge,tr.rotation*back,seated);
                else RoadPose(edge,tr.rotation*back,sitRail,Q.identity,ref seated);
                return;
            }
            var dock=van.door;
            var layout=van.layout;
            Q chairs=dock.SitYaw(baySeat);
            Q frame=tr.rotation*layout.inward;
            V threshold=tr.TransformPoint(layout.sill);
            V hip=dock.Chair(baySeat);
            V sway=Q.Inverse(layout.inward*chairs)*van.lean;
            var rest=SeatedPose(now,V.ClampMagnitude(sway*.36f,1.88f));
            rest.footL.y=rest.footR.y=.103f-hip.y;
            if(state==State.Road){
                if(rig.tubeStyle>=0)rig.CabinRack(layout,baySeat,hip,chairs,0,true);
                RoadPose(threshold,frame,hip,chairs,ref rest);
                return;
            }
            bool climb=state==State.Mount;
            float duration=walkDuration+.446f;
            float at=climb?time:duration-time;
            float u=Clamp01(at/walkDuration);
            const float ramp=.104f;
            // Constant central stride, integrated ease at both endpoints.
            float z=u<ramp?u*u/(2*ramp):u>1-ramp?1-ramp-(1-u)*(1-u)/(2*ramp):u-ramp*.5f;
            z/=1-ramp;
            float speed=Min(1,Min(u,1-u)/ramp)*walkSpan/(walkDuration*(1-ramp));
            float sit=E(walkDuration-.237f,duration,at);
            float support=E(walkDuration-.498f,duration-.152f,at);
            float depth=Lerp(hatchStart.z,hatchArrival.z,z);
            // Side doors are narrower than a rear loading bay. Pivot from the
            // inside edge of the seat so the helmet clears the forward jamb.
            float pivotStart=layout.Side?Max(-.118f,hatchArrival.z-.716f):hatchArrival.z-.772f;
            float turn=E(pivotStart,hatchArrival.z+.014f,depth);
            // The cramped cabs keep the passenger folded until the turn
            // into the chair finishes. The APC roof rises beyond its sill.
            float bow=E(-1.212f,-.31f,depth)*(layout.Side||layout.SpareDoor?1:1-E(.14f,.672f,depth));
            float stepOn=E(0,.314f,at);
            float crouch=E(-layout.reach-.15f,-.41f,depth);
            float incline=E(.328f,.64f,grade);
            float plant=E(-layout.reach-.559f,-layout.reach+.283f,depth);
            crouch=Lerp(crouch,Max(crouch,plant*.81f),incline);
            float load=E(0,.240f,at);
            var travel=climb?V.forward:V.back;
            var axis=climb?Q.Slerp(localYaw,Q.identity,load):Q.Euler(0,180,0);
            // The LCV's last pair sits almost level with the jamb. Let the
            // shoulders turn toward the opening while the feet come under
            // the seat, before the near hand takes any weight on the rail.
            bool corner=layout.SpareDoor&&!climb&&hatchArrival.z<.59f;
            float enterTurn=corner?turn*Lerp(.37f,1,E(.086f,.864f,sit)):turn;
            Q face=Q.Slerp(axis,chairs,enterTurn);
            // Shift weight toward the cushion before bringing the leading
            // shoulder around a cab jamb. Keep both feet using the same curve.
            float tuckSide=layout.Side?E(-.235f,.247f,depth)*(1-sit):0;
            float along=Lerp(hatchStart.x,0,E(0,.443f,at))+hatchArrival.x*turn;
            // A soldier leaving a narrow cab has to clear the forward jamb
            // with the helmet before transferring weight onto the step.
            float slip=climb?0:tuckSide*InverseLerp(1.071f,.926f,layout.span);
            V pos=HatchFloor(new V(along-.121f*tuckSide-.048f*slip,0,depth),out _);
            float breathing=Sin(now*3.38f+seed);
            float h=WalkHeight(speed,crouch)-bow*Clamp(1.493f-layout.high,.013f,.127f)-.024f*tuckSide-.018f*slip;
            var pose=new Posture{
                time=now+seed,seat=sit,trail=(1-load)*(climb?truckFrom.trail:1),
                secure=load*(1-sit),lean=Lerp(2.87f*breathing*load,rest.lean,sit),
                pitch=Lerp(6+16*crouch+bow*23f+9*Sin(PI*support)-4.2f*tuckSide-3.8f*slip,rest.pitch,sit),
                nod=Lerp(4.4f+breathing+13*bow,rest.nod,sit),
                look=Lerp(6*breathing+(layout.Side?1:Sign(hatchArrival.x))*Sin(PI*turn)*(climb?-17:24),rest.look,sit),
                twist=Lerp(4*breathing,rest.twist,sit)
            };
            if(climb){
                pose.pitch=Lerp(truckFrom.pitch,pose.pitch,load);
                pose.nod=Lerp(truckFrom.nod,pose.nod,load);
                pose.twist=Lerp(truckFrom.twist,pose.twist,load);
                pose.look=Lerp(truckFrom.look,pose.look,load);
            }
            var dt=Time.deltaTime;
            localSoles=true;
            WalkFeet(ref pose,pos,face,travel,dt,speed,ref h);
            localSoles=false;
            V pelvis=pos+V.up*h;
            V shifted=V.Lerp(pelvis,hip,sit);
            if(climb)shifted=V.Lerp(localStart,shifted,stepOn);
            for(int k=-1;k<=1;k+=2){
                V foot=pelvis+face*(k<0?pose.footL:pose.footR);
                Q heel=face*(k<0?pose.rotL:pose.rotR);
                V to=hip+chairs*(k<0?rest.footL:rest.footR);
                Q goal=chairs*(k<0?rest.rotL:rest.rotR);
                float sole=E(k<0?.02f:.411f,k<0?.648f:1f,sit);
                V atBoot=V.Lerp(foot,to,sole)+V.up*(.049f*Sin(PI*sole));
                Q ang=Q.Slerp(heel,goal,sole);
                if(k<0){pose.footL=Q.Inverse(face)*(atBoot-shifted);pose.rotL=Q.Inverse(face)*ang;}
                else{pose.footR=Q.Inverse(face)*(atBoot-shifted);pose.rotR=Q.Inverse(face)*ang;}
            }
            int s=layout.Side?1:hatchArrival.x<0?-1:1;
            float jaw=(climb?.461f:.501f)*layout.high;
            V handle=new V(s*.405f*layout.span,jaw,(layout.Side?.197f:.148f)-jaw*layout.slope);
            float alongRail=depth-handle.z;
            float brace=climb?E(-.783f,-.402f,alongRail)*(1-E(-.254f,.124f,alongRail)):
                E(-.177f,.134f,alongRail)*(1-E(.353f,.674f,alongRail));
            // The aft passenger can reach the bar from the seat. Wait for the
            // elbow to clear the bench before transferring weight to the rail.
            brace*=1-E(.179f,.735f,sit);
            pose.narrow=E(-.88f,-.24f,alongRail)*(1-E(.275f,.83f,alongRail))*
                InverseLerp(1.335f,.915f,layout.span);
            if(brace>0){
                int k=climb?s:-s;
                Q palm=climb?Q.Euler(-9,42*s,76*s):Q.Euler(3,180-42*s,-76*s);
                Q inv=Q.Inverse(face);
                V arm=Rider.ArmOrigin(k,Q.Euler(pose.pitch,pose.twist,pose.lean));
                V wrist=rig.AirWrist(k,inv*(handle-shifted),inv*palm);
                float slack=1-E(.519f,.673f,(wrist-arm).magnitude);
                GripRail(ref pose,k,brace*slack,handle,shifted,face,palm);
            }
            Once(1,time>.142f,climb?Noise.Cloth:Noise.Buckle1,.244f);
            Once(2,z>(climb?.346f:-1)&&z<(climb?1:.642f),Noise.Deck2,.24f);
            Once(4,time>=duration-.167f,climb?Noise.Buckle0:Noise.Touch,.30f);
            if(rig.tubeStyle>=0)rig.CabinRack(layout,baySeat,shifted,face,pos.y,false);
            RoadPose(threshold,frame,shifted,face,ref pose);
            if(time<duration)return;
            if(climb){state=State.Road;time=0;roadRelease=now+.33f;}
            else EndRide(threshold+frame*hatchStart);
        }
        void StepRail(float now,V edge,Q deck,Posture seated){
            float u=Clamp01(time/(1.337f+.061f*Sin(seed)));
            float lockOn=E(.01f,.245f,u),rise=E(.318f,.713f,u),rot=E(.418f,.897f,u);
            float settle=E(.714f,1,u),back=E(.414f,.888f,u);
            // Transfer weight onto the rail before pushing off. Arrivals are
            // staggered and need not be centred on the pad at first contact.
            V loaded=new V(0,Min(-.075f,localGround.y+.642f),.537f);
            V hip=V.Lerp(V.Lerp(localStart,loaded,lockOn),new V(0,.253f,.357f),rise);
            hip=V.Lerp(hip,sitRail,back);
            hip.y-=.044f*Sin(PI*lockOn)+.047f*Sin(PI*settle);
            Q face=Q.Slerp(localYaw,Q.Euler(0,180,0),lockOn)*Q.Euler(0,-180*rot,0);
            var p=new Posture{
                time=now+seed,seat=settle,secure=lockOn*(1-settle),trail=truckFrom.trail*(1-lockOn),
                pitch=Lerp(Lerp(truckFrom.pitch,35,lockOn)-13*rise,seated.pitch,settle),
                look=Lerp(Lerp(truckFrom.look,-19,lockOn),seated.look,back),
                twist=Lerp(truckFrom.twist,-5-12*rise,lockOn)*(1-settle)+seated.twist*settle,
                lean=Lerp(Lerp(truckFrom.lean,7,lockOn),seated.lean,settle),nod=Lerp(13,seated.nod,settle)
            };
            for(int k=-1;k<=1;k+=2){
                V foot=localStart+localYaw*(k<0?truckFrom.footL:truckFrom.footR);
                Q dir=localYaw*(k<0?truckFrom.rotL:truckFrom.rotR);
                V to=sitRail+(k<0?seated.footL:seated.footR);
                Q goal=k<0?seated.rotL:seated.rotR;
                float lift=k<0?E(.039f,.389f,u):E(.327f,.81f,u);
                float pivot=k<0?E(.51f,.875f,u):E(.371f,.814f,u);
                V tread=k<0?new V(.063f,-.38f,.197f):to;
                V at=V.Lerp(foot,tread,lift)+V.up*(.097f*Sin(PI*lift));
                if(k<0)at=V.Lerp(at,to,pivot)+new V(-.051f,.087f,.138f)*Sin(PI*pivot);
                else at+=new V(.146f,.03f,.043f)*Sin(PI*pivot);
                Q ang=Q.Slerp(dir,goal,pivot);
                Ankle(ref p,k,at-ang*V.up*.103f,ang,hip,face);
            }
            GripRail(ref p,-1,E(.043f,.253f,u)*(1-E(.382f,.533f,u)),new V(.307f,.057f,0),hip,face,Q.Euler(-4,178,54));
            GripRail(ref p,1,E(.124f,.286f,u)*(1-E(.428f,.577f,u)),new V(-.307f,.057f,0),hip,face,Q.Euler(-4,173,-59));
            Once(1,u>.27f,Noise.Cloth,.218f);
            Once(2,u>.37f,Noise.Deck2,.27f);
            Once(4,u>.776f,Noise.Deck1,.241f);
            RoadPose(edge,deck,hip,face,ref p);
            if(u>=1){state=State.Road;time=0;roadRelease=now+.29f;}
        }
    }
}
