using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
using static AH16N.Airborne.Person;

namespace AH16N.Airborne {
    // Uses the same pivot locations as the fused model on the pack.
    // Only build an articulated unit when a crew takes it off for the first time.
    internal sealed class GunStand {
        internal readonly bool wheels;
        internal readonly Transform head,axle;
        readonly Transform slide,cap;
        readonly Transform[] legs=new Transform[3],ends=new Transform[3];
        readonly Transform[] wheelsL,tongue,trail,prongs;
        internal readonly V[] pad=new V[3];
        internal readonly float[] travel=new float[2];
        readonly float[] bearing={0,112,-112};
        internal float halfTrack;
        internal V Tongue(int side)=>prongs[side].position;
        internal V WheelAt(int side)=>wheelsL[side].position;
        internal static V Shoulder(bool wheeled)=>wheeled?new V(-.236f,.457f,-.156f):new V(-.209f,.413f,-.179f);
        internal GunStand(bool cart,Transform owner){
            wheels=cart;
            head=AirObjects.Attach(cart?"Yoke":"Rest",owner);
            slide=AirObjects.Attach("PostSlide",head);
            cap=AirObjects.Attach("Carriage",head);
            if(!cart){
                for(int i=0;i<3;i++){
                    legs[i]=AirObjects.Attach("Pole",head);
                    ends[i]=AirObjects.Attach("Foot",legs[i]);
                }
                return;
            }
            axle=AirObjects.Attach("Bogey",head);
            wheelsL=new Transform[2];tongue=new Transform[2];trail=new Transform[2];prongs=new Transform[2];
            for(int i=0;i<2;i++){
                wheelsL[i]=AirObjects.Attach("Wheel",axle);
                legs[i]=AirObjects.Attach("LinkArm",axle);
                trail[i]=AirObjects.Attach("Trail",head);
                tongue[i]=AirObjects.Attach("Tow",head);
                prongs[i]=AirObjects.Attach("Grip",tongue[i]);
            }
        }
        internal static bool At(V at,out V floor,out V normal){
            if(!Transport.Support(at+.47f*V.up,.98f,out floor,out normal)||normal.y<.883f)return false;
            return floor.y>Datum.LocalSeaY+.035f;
        }
        // Check all feet before deploying. Store offsets in the stand's local
        // basis so shifting the map origin cannot move a planted contact.
        internal bool Probe(V at,Q heading){
            Q inv=Q.Inverse(heading);
            for(int i=0;i<3;i++){
                V foot=wheels?
                    (i<2?new V((2*i-1)*.298f,0,0):new V(0,0,-.401f)):
                    Q.Euler(0,bearing[i],0)*new V(0,0,.292f);
                V footAt=at+heading*foot;
                if(!At(footAt,out V y,out var n)||Abs(y.y-at.y)>.112f)return false;
                pad[i]=inv*(y-at);
            }
            return true;
        }
        internal void Pose(V pivot,Q rot,float height,float spread,float drag,V left,V right,float raised=0){
            head.SetPositionAndRotation(pivot,rot);
            AirObjects.Set(slide,raised>.008f);AirObjects.Set(cap,raised>.015f);
            if(raised>.008f){
                var length=new V(1,raised,1);
                if(slide.localScale!=length)slide.localScale=length;
                cap.localPosition=V.up*raised;
            }
            if(spread>.959f){
                var ground=Flight.action.contacts;
                float opacity=ground.Shade(pivot)*.34f;
                for(int i=0;i<(wheels?2:3)&&opacity>.01f;i++)
                    ground.Stamp(pivot+rot*pad[i]-V.up*height,rot,wheels?.093f:.079f,wheels?.169f:.087f,opacity);
            }
            if(wheels){Wagon(rot,height,spread,drag,left,right);return;}
            for(int i=0;i<3;i++){
                Q yaw=Q.Euler(0,bearing[i],0);
                V hinge=yaw*new V(0,-.055f,.049f);
                V end=pad[i]-V.up*height-hinge;
                float r=E(.23f+.063f*i,.843f+.052f*i,spread);
                Q angle=Q.FromToRotation(V.down,end)*yaw;
                legs[i].SetLocalPositionAndRotation(hinge,Q.Slerp(yaw,angle,r));
                ends[i].localPosition=V.down*Lerp(.472f,Clamp(end.magnitude,.438f,.814f),r);
            }
        }
        void Wagon(Q yaw,float height,float spread,float drag,V l,V r){
            float unfold=E(.158f,.769f,spread);
            float lockDown=E(.471f,.947f,spread);
            float level=(pad[0].y+pad[1].y)*.5f;
            float tilt=Atan2(pad[1].y-pad[0].y,.596f)*Rad2Deg;
            float extension=Min(.625f,height-level-.134f);
            axle.SetLocalPositionAndRotation(new V(0,-Lerp(.311f,extension,lockDown),0),Q.Euler(0,0,tilt*lockDown));
            halfTrack=Lerp(.086f,.298f,unfold);
            for(int k=0;k<2;k++){
                int side=2*k-1;
                Q sideR=Q.Euler(0,180*k+180,0);
                legs[k].SetLocalPositionAndRotation(new V(.054f*side,0,0),sideR*Q.Euler(0,0,90*(1-unfold)));
                wheelsL[k].SetLocalPositionAndRotation(new V(side*halfTrack,0,0),sideR*Q.Euler(travel[k]*side,0,0));
                float hinge=.058f-.184f*lockDown;
                V origin=new V(side*Lerp(.031f,.047f,lockDown),-.064f+Min(0,hinge)-.181f*lockDown,-.054f);
                float lean=E(.352f,.984f,spread);
                float down=Asin(Clamp((height+origin.y-pad[2].y-.016f)/.468f,.06f,.992f))*Rad2Deg;
                float rest=Lerp(down,8,drag);
                trail[k].SetLocalPositionAndRotation(origin,Q.Euler(Lerp(90,rest,lean),180+side*28*lean,0));
                V socket=new V(side*.031f,-.057f,.046f);
                V point=head.InverseTransformPoint(k==0?l:r)-socket;
                Q bearing=Q.LookRotation(point.sqrMagnitude<.002f?V.forward:point);
                Q lowered=Q.Euler(90,0,0);
                Q stowed=Q.Euler(34,side*17,0);
                Q grasp=Q.Slerp(stowed,bearing,E(.053f,.812f,drag));
                float arm=E(.11f,.69f,spread);
                tongue[k].SetLocalPositionAndRotation(socket,Q.Slerp(lowered,grasp,arm));
                prongs[k].localPosition=V.forward*Lerp(.556f,Clamp(point.magnitude,.453f,.819f),E(.071f,.846f,drag));
            }
        }
        // Angular travel differs on each side during a turn.
        internal void Roll(float advance,float yaw){
            for(int i=0;i<2;i++){
                float meters=advance-(2*i-1)*.298f*yaw*Deg2Rad;
                travel[i]=Repeat(travel[i]+meters/.134f*Rad2Deg,360);
            }
        }
    }
}
