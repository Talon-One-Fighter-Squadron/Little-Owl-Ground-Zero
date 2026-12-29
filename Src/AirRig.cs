using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using M=UnityEngine.Matrix4x4;
using static UnityEngine.Mathf;
using AH16N.Airborne;
namespace AH16N {
    internal struct Posture {
        internal float time,pitch,twist,lean,look,nod,seat,stride,motion,release,brace,secure,straps,narrow;
        internal bool cabinSeat;
        internal V rightGoal,leftGoal;
        internal float openLeft,openRight,trail,shoulder,plantedKnee,guard,lift,flat;
        internal V fromHelper;
        internal float line,handheld,observe,slingOut,onCord;
        internal Q eyeFrame,restBore;
        internal float seating,kickBack;
        internal float waist,advance,casualty;
        internal V inHand,cheek,shift;
        internal Q aim;
        internal Stores exchange;
        internal Rider.Move launch;
        internal Q rightFacing,leftFacing;
        internal V footL,footR;
        internal Q rotL,rotR;
    }
    // Express the new movements on the original uniform palette, including
    // native skin, optic, neck seam and boots. No launcher role by seat index.
    internal sealed partial class Rider {
        internal Gear kit;
        internal V leftTarget,rightTarget;
        static readonly Q wristA=Q.Euler(-65,0,10),wristB=Q.Euler(-65,0,-10);
        float curlLeft=-1,curlRight=-1;
        bool seatBelt=true;
        struct LegCache {
            V at;Q angle;float kneel;
            internal bool Changed(V p,Q r,float k){
                if(at.Equals(p)&&angle.Equals(r)&&kneel==k)return false;
                at=p;angle=r;kneel=k;
                return true;
            }
        }
        LegCache airLeft,airRight;
        internal void AirFit(Job role){
            if(tubeKit)tubeKit.gameObject.SetActive(false);
            kit=new Gear(Root,role,Equipment(),poseSlot);
            if(seal)AirObjects.Batch(seal,woven);
            if(!native)bones[3].localScale=V.one*.001f;
        }
        internal static V VaultShoulder(Q torso)=>Dir(1)+torso*(Dir(4)-Dir(1));
        internal V AirBone(int i)=>poseP[i];
        internal static V ArmOrigin(int side,Q torso)=>Dir(1)+torso*(Dir(side<0?4:10)-Dir(1));
        internal V AirWrist(int i,V grip,Q r)=>grip+r*new V(.032f*i,-.010f,-.061f);
        void AirHand(int a,V upper,V hand,Q rot,V pole,float curl=1,bool batch=false){
            bool left=a==4;
            int h=a+2;
            Transform glove=batch?null:left?kit.left:kit.right;
            V wrist=AirWrist(left?-1:1,hand,rot);
            if(left)leftTarget=wrist;else rightTarget=wrist;
            // Let the clavicle follow the wrist, then solve the physical arm.
            V reach=wrist-upper;
            float available=batch||native?lengths[a]+lengths[a+1]-.0015f:.568f;
            float d=reach.magnitude;
            if(d>available)upper+=reach*(Min(d-available,.052f)/d);
            Q end=rot*(left?wristA:wristB);
            if(curl>=1&&kit.Grouped&&fallen==null&&!ReferenceEquals(native,null))
                FieldChain(a,upper,wrist,pole,end,true);
            else Chain(a,upper,wrist,pole,end);
            if(curl<1){
                V fingers=rot*V.forward;
                Bone(h,poseP[h],Q.Slerp(poseR[h],Q.FromToRotation(V.down,fingers),1-curl));
            }
            if(!kit.Grouped&&(!glove||!native)){AirObjects.Set(glove,false);return;}
            ref float old=ref(left?ref curlLeft:ref curlRight);
            if(kit.Grouped){
                kit.GripPose(left,hand+(poseP[h]-wrist),rot,curl>.001f?Lerp(.3f,1,curl):0);
            }else if(curl!=old){
                old=curl;
                AirObjects.Set(glove,curl>.001f);
                if(curl>.001f)glove.localScale=V.one*Lerp(.3f,1,curl);
            }
            if(curl<=.001f)return;
            if(!kit.Grouped)glove.SetLocalPositionAndRotation(hand+(poseP[h]-wrist),rot);
            float depth=1-.84f*curl;
            joints[h]=M.TRS(poseP[h],poseR[h],new V(1-.54f*curl,depth,1-.54f*curl))*inverse[h];
        }
        internal void AirPose(ref Posture p,PosePass work=null){
            CabinExposure();
            if(AirNetwork.Host&&AirNetwork.Guests!=0)broadcast=p;
            waitForSight=unpresented=false;
            arms.full=false;
            PoseCore(ref p,work,false);
        }
        void PoseCore(ref Posture p,PosePass work,bool calculate,bool anchors=false){
            Q torso=calculate?arms.torso:Q.Euler(p.pitch,p.twist,p.lean);
            V pelvis=Dir(1);
            if(p.advance>0){
                // The uniform was bound seated. Let the pelvis carry the belt
                // over the planted hip and oppose the shoulder swing. Maintain
                // the collar, pack, rifle and both hands as one upper frame.
                Q belt=Q.Euler(6f*p.advance,-p.waist,0);
                V lower=V.forward*(.019f*p.advance);
                if(!anchors)Bone(0,lower,belt);
                pelvis=lower+belt*pelvis;
            }else if(!anchors)Bone(0,V.zero,Q.identity);
            if(!anchors)Bone(1,pelvis,torso);
            V Up(int i)=>pelvis+torso*(Dir(i)-Dir(1));
            Q skull=p.line==1?p.eyeFrame:torso*Q.Euler(p.nod,p.look,.8f*Sin(p.time*.66f));
            if(p.line>0&&p.line!=1)skull=Q.Slerp(skull,p.eyeFrame,p.line);
            V neck=Up(2)+torso*(new V(0,-.018f,.006f)+p.cheek);
            // Locate the butt on the upper edge of the right vest strap first.
            // The optic determines where the cheek must settle, never the reverse.
            float stock=p.seating*p.handheld;
            V stockGrip=default;
            if(stock>0){
                bool right=kit.sight.x==0;
                // The mask pivots on the spine. No weapon, optic or target can
                // translate the skull away from its collar.
                float incline=Person.E(.04f,.84f,(p.restBore*V.forward).y);
                V pivot=pelvis+torso*new V(.019f,.444f-.009f*incline,.023f+.009f*incline);
                neck=V.Lerp(neck,pivot,stock*Person.E(.23f,1f,p.line));
                V eyeAt=pivot+p.eyeFrame*(right?StockEye:ViewSocket);
                V pad=new V(0,kit.job==Job.Marksman?.0325f:kit.job==Job.Grenadier?.022f:.029f,
                    kit.heavy?-.196f:kit.tern?-.221f:kit.job==Job.Marksman?-.217f:kit.job==Job.Grenadier?-.208f:-.229f);
                V pocket=pelvis+torso*new V(.108f,.442f,.113f);
                V shift=Q.Inverse(p.restBore)*(eyeAt-pocket)+pad-kit.sight;
                // Keep the sight axis lined up during holds. An axial gap is
                // intentional. Keep the stock out of the vest on steep looks.
                V side=new V(shift.x,shift.y,0);
                V slide=side-V.ClampMagnitude(side,.009f);
                slide.z=shift.z-Clamp(shift.z,-.023f,.036f);
                pocket+=p.restBore*slide;
                stockGrip=pocket-p.aim*pad-p.restBore*V.forward*p.kickBack;
            }
            if(anchors){
                poseP[2]=neck;poseR[2]=skull;
            }else Bone(2,neck,skull);
            if(!anchors&&(calculate||seal)){
                V baseCloth=pelvis+torso*new V(0,.375f,.034f);
                V topCloth=neck+skull*new V(0,.068f,.006f);
                V axis=topCloth-baseCloth;
                Q frame=Q.FromToRotation(torso*V.up,axis)*torso;
                float length=Clamp((axis.magnitude+.047f)/.269f,.702f,1.045f);
                var collar=V.Lerp(baseCloth,topCloth,.482f);
                if(calculate){
                    clothPoint=collar;clothFrame=frame;clothDepth=length;
                }else{
                    seal.localScale=new V(.984f,length,.971f);
                    seal.SetLocalPositionAndRotation(collar,frame);
                }
            }
            if(!calculate&&!anchors){
                kit.body.SetLocalPositionAndRotation(pelvis,torso);
                if(p.observe>0||toolOffBelt)Spyglass(ref p,pelvis,torso,skull);
                if(seatBelt!=(p.seat>.81f))AirObjects.Set(kit.belt,seatBelt=p.seat>.81f);
                if(p.seat>.81f){
                    float loose=1-InverseLerp(.81f,.95f,p.seat);
                    kit.belt.SetLocalPositionAndRotation(new V(0,-loose*.078f,-.066f*loose),Q.Euler(-15*loose,0,0));
                }
            }
            if(!anchors){
                if(calculate||native)TinyProp(ref joints[3],pelvis,torso);
                else Bone(3,pelvis,torso);
            }
            V gun=default;Q rot=default;
            // At full aim the relaxed, ready and guard contributions are zero.
            // Keep their blend exactly as before for the transitions.
            if(stock==1&&p.shoulder==1){
                gun=stockGrip;rot=p.aim;
            }else{
                if(p.trail<1){
                    float carry=1-p.seat;
                    gun=pelvis+torso*new V(.09f,.121f+.024f*carry+.014f*p.stride, .305f-.036f*carry);
                    rot=torso*Q.AngleAxis(-Lerp(kit.slant,Min(74,kit.slant+16),carry)+2*p.stride,V.forward)*Q.Euler(0,-88+8*carry,0);
                }
                if(p.trail>.0001f){
                    float load=kit.heavy?.93f:kit.job==Job.Marksman?.7f:.39f;
                    float roll=-7-9*load+p.stride*1.7f;
                    float dip=22+7*load-p.motion*4+1.9f*Sin(p.time*1.88f)+p.stride*2;
                    // A pair of shoulder bows needs clearance on both sides.
                    // Carry by the two spades rather than across the chest.
                    bool twin=kit.job==Job.Cannon;
                    var relaxed=torso*(twin?Q.Euler(dip-15.5f,-7+p.stride*2,-2+p.stride):
                        Q.Euler(dip,-44-load*7+p.stride*3+4*Sin(.7f*p.time),roll));
                    V pivot=pelvis+torso*(twin?new V(.08f,.225f+.012f*p.stride,.418f):
                        new V(.103f,.196f+.031f*load+.016f*p.stride,.226f+.027f*load));
                    if(p.trail>=1){gun=pivot;rot=relaxed;}
                    else{
                        gun=V.Lerp(gun,pivot,p.trail)+torso*V.forward*(.043f*Sin(p.trail*PI));
                        rot=Q.Slerp(rot,relaxed,p.trail);
                    }
                }
                if(p.guard>.0001f){
                    // Keep the butt in the shoulder pocket as the support hand
                    // swings the front of the weapon up. Derive both hands from
                    // this same transform at the end of the pose.
                    float raise=p.lift,arc=Sin(PI*raise);
                    Q tucked=torso*Q.Euler(40.5f,-26,-12);
                    Q lifted=Q.Euler(7f+p.stride*1.5f,-5,-4);
                    Q atGuard=Q.Slerp(tucked,lifted,raise);
                    V down=pelvis+torso*new V(.102f,.237f,.231f);
                    V high=new V(.106f,.342f+.008f*p.stride,.214f);
                    V handAt=V.Lerp(down,high,raise)+new V(.021f,.008f,.048f)*arc;
                    gun=V.Lerp(gun,handAt,p.guard);
                    rot=Q.Slerp(rot,atGuard,p.guard);
                }
                if(p.shoulder>.0001f){
                    var seat=p.inHand;
                    if(p.handheld>0){
                        V onGlass=poseP[2]+skull*(kit.sight.x==0?StockEye:ViewSocket)-p.aim*kit.sight;
                        seat=V.Lerp(seat,V.Lerp(onGlass,stockGrip,stock),p.handheld);
                    }
                    gun=V.Lerp(gun,seat,p.shoulder);
                    rot=Q.Slerp(rot,p.aim,p.shoulder);
                }
            }
            if(p.flat>0){
                // Keep the fore-end out of the ground during the transfer.
                float guide=p.flat*(1-p.line);
                gun=V.Lerp(gun,new V(.096f,.165f,.646f),guide);
                rot=Q.Slerp(rot,Q.Euler(2,-8,3),guide);
                gun.y=Max(gun.y,.096f*p.flat);
            }
            if(p.secure>.0001f){
                float angle=Lerp(kit.slant>45?27:16,9,p.onCord);
                Q fixedR=torso*Q.AngleAxis(angle,V.forward)*Q.Euler(0,-88.5f,0);
                V fixedP=pelvis+torso*new V(kit.slant>45?.182f:.126f,.207f,kit.heavy?.247f:.226f);
                if(p.onCord>0)fixedP+=torso*new V(-.046f,-.057f,-.016f)*p.onCord;
                var arc=Sin(PI*p.secure);
                gun=V.Lerp(gun,fixedP,p.secure)+torso*new V(.036f,.021f,.061f)*arc;
                rot=Q.Slerp(rot,fixedR,p.secure)*Q.Euler(0,arc*21f,0);
            }
            if(p.casualty>0){
                // Roll the magazine outward and lay the rifle on the lap.
                // This is a visual change only. Keep the actual kit and sling.
                gun=V.Lerp(gun,new V(.124f,.243f,.352f),p.casualty);
                rot=Q.Slerp(rot,Q.Euler(-4,-82,68),p.casualty);
            }
            // As the replacement takes a support weapon, first roll their
            // personal rifle up, then swing the sling outside the shoulder to
            // the free side of the pack. The final anchor travels with it.
            if(p.slingOut>0){
                float start=Airborne.Person.E(0,.496f,p.slingOut);
                float end=Airborne.Person.E(.446f,1,p.slingOut);
                V guide=V.Lerp(new V(.373f,.08f,.294f),Airborne.LostKit.SlungPoint,end);
                guide.x+=.102f*Sin(PI*end);
                Q lift=Q.Slerp(Q.Euler(-86,-119,5),Airborne.LostKit.SlungAngle,end);
                gun=V.Lerp(gun,pelvis+torso*guide,start);
                rot=Q.Slerp(rot,torso*lift,start);
            }
            if(calculate){
                arms.stock=stock;arms.gun=gun;arms.rot=rot;
                SolveLimbs(ref p,torso,stock,gun,rot,true);
                return;
            }
            if(anchors){kit.weapon.SetLocalPositionAndRotation(gun,rot);return;}
            if(tubeStyle>=0)StowAirborne(in p,ref gun,ref rot);
            kit.weapon.SetLocalPositionAndRotation(gun,rot);
            kit.Secure(Max(p.secure*(1-Airborne.Person.E(0,.26f,p.slingOut)),Blend(p.launch.draw/.445f)),pelvis,torso,gun,rot);
            if(p.exchange!=null)kit.ReloadPose(ref p,gun,rot,torso,pelvis);
            else if(kit.moved)kit.LockMag();
            if(work!=null&&fallen==null&&(p.launch.draw<=0||skipDraw)&&kit.Grouped&&formation!=null&&
               pendingUniform==null&&!ReferenceEquals(native,null)){
                arms.pose=p;arms.torso=torso;arms.gun=gun;arms.rot=rot;arms.stock=stock;
                if(skipDraw){unpresented=heldLimbs=true;return;}
                work.Enqueue(this);
                return;
            }
            SolveLimbs(ref p,torso,stock,gun,rot,false);
            kit.Present(pelvis,torso,gun,rot);
            Render();
        }
        void SolveLimbs(ref Posture p,Q torso,float stock,V gun,Q rot,bool batch){
            V pelvis=p.advance>0?poseP[1]:Dir(1);
            V Up(int i)=>pelvis+torso*(Dir(i)-Dir(1));
            for(int j=0;j<2;j++){
                int k=j*2-1,l=j*6+7,a=l-3;
                V goal=j==0?p.footL:p.footR;
                var pole=new V(k*.14f,.1f,1f);
                if(j==1&&p.plantedKnee>0)pole=V.Lerp(pole,new V(.007f,-.651f,.323f),p.plantedKnee);
                // Stationary feet use their exact previous solve. Any changed contact refreshes immediately.
                ref var leg=ref(j==0?ref airLeft:ref airRight);
                Q boot=j==0?p.rotL:p.rotR;
                if(p.flat>0)pole=V.Lerp(pole,new V(k*.47f,-.87f,.143f),p.flat);
                if(p.casualty>0)pole=V.Lerp(pole,new V(k*.55f,.84f,.18f),p.casualty);
                if(leg.Changed(goal,boot,p.plantedKnee+p.flat)||fallen!=null)Chain(l,Dir(l),goal,pole,boot);
                V hand=j==0?gun+rot*kit.grip:gun;
                float w=k<0?p.brace:p.release;
                Q facing=k<0&&kit.job==Job.Marksman?rot*Gear.HeronPalm:rot;
                if(k>0&&kit.vertical){
                    hand+=rot*Gear.TriggerGrip;
                    facing=rot*Gear.TriggerAngle;
                }else if(k>0&&kit.job==Job.Marksman){
                    hand+=rot*Gear.HeronGrip;
                    facing=rot*Gear.HeronAngle;
                }
                if(p.straps>0){
                    // Release first with the support hand. Pass outside the
                    // receiver before closing around the shoulder webbing.
                    float yank=k<0?Airborne.Person.E(0,.82f,p.straps):Airborne.Person.E(.19f,1,p.straps);
                    V strap=pelvis+torso*new V(k*.123f,k<0?.338f:.363f,.166f);
                    V loop=torso*new V(k*.121f,.019f,.19f)*Sin(yank*PI);
                    hand=V.Lerp(hand,strap,yank)+loop;
                    facing=Q.Slerp(facing,torso*Q.Euler(-14,-k*145,k*9),yank);
                }
                if(w>0){
                    hand=V.Lerp(hand,k<0?p.leftGoal:p.rightGoal,w);
                    // Let go of the sling before it rotates past the shoulder. A
                    // direct blend across opposite grips can flip wrist axes.
                    float rotationWeight=p.slingOut>0&&k<0?Airborne.Person.E(0,.455f,w):w;
                    facing=Q.Slerp(facing,k<0?p.leftFacing:p.rightFacing,rotationWeight);
                }
                float open=k<0?p.openLeft:p.openRight;
                V elbow=V.Lerp(new V(k*.53f,-1,-.29f),new V(k*.93f,-.715f,-.32f),open);
                if(p.onCord>0)elbow=V.Lerp(elbow,new V(k*.925f,-.41f,.03f),p.onCord*w);
                if(p.flat>0)elbow=V.Lerp(elbow,new V(k*.46f,-1,-.11f),p.flat);
                if(p.narrow>0)elbow=V.Lerp(elbow,new V(-k*.053f,-1,-.351f),p.narrow);
                if(p.launch.draw>0)ExchangeHand(in p,a,k,Up(a),hand,facing,elbow,1-open);
                else {
                    V shoulder=Up(a);
                    if(p.line>.0001f&&k>0)
                        shoulder+=torso*new V(-.016f-.009f*stock,.047f+.018f*stock,.028f+.011f*stock)*(p.line*(1-open));
                    AirHand(a,shoulder,hand,facing,elbow,1-open,batch);
                }
            }
        }
    }
}
