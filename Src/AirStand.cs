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
        readonly Transform[] wheelsL,tongue,trail,prongs,axleLinks;
        readonly Transform trolley;
        internal readonly V[] pad=new V[3];
        internal readonly float[] travel=new float[2];
        readonly float[] bearing={0,112,-112};
        internal float halfTrack;
        bool tucked;
        internal void GunView(Person p){
            // The local sight carries the top pivot. Keep the real tripod
            // below it in world space, including the three planted feet.
            bool hide=FieldControl.CartView(p);
            if(tucked==hide)return;
            tucked=hide;
            // Stand renderers are the three LOD children. Leave the legs
            // alone and restore every LOD on leaving the gunner's view.
            if(!wheels)for(int i=0;i<3;i++)
                head.GetChild(i).GetComponent<MeshRenderer>().forceRenderingOff=hide;
        }
        internal V Tongue(int side)=>prongs[side].position;
        internal V WheelAt(int side)=>wheelsL[side].position;
        internal static V Shoulder(bool wheeled)=>wheeled?new V(-.254f,.457f,-.247f):new V(-.209f,.413f,-.179f);
        internal GunStand(bool cart,Transform owner){
            wheels=cart;
            head=AirObjects.Attach("Rest",owner);
            slide=AirObjects.Attach("PostSlide",head);
            cap=AirObjects.Attach("Carriage",head);
            for(int i=0;i<3;i++){
                legs[i]=AirObjects.Attach("Pole",head);
                ends[i]=AirObjects.Attach("Foot",legs[i]);
            }
            if(!cart)return;
            // Only display the undercarriage when the team hitches up to tow.
            trolley=new GameObject("Transport").transform;
            trolley.gameObject.layer=head.gameObject.layer;
            trolley.SetParent(head,false);
            AirObjects.Set(trolley,false);
            axleLinks=new Transform[2];
            axle=AirObjects.Attach("Bogey",trolley);
            var strut=AirObjects.Attach("PostSlide",axle);
            strut.localScale=new V(1,.39f,1);
            wheelsL=new Transform[2];tongue=new Transform[2];trail=new Transform[2];prongs=new Transform[2];
            for(int i=0;i<2;i++){
                wheelsL[i]=AirObjects.Attach("Wheel",axle);
                axleLinks[i]=AirObjects.Attach("LinkArm",axle);
                trail[i]=AirObjects.Attach("Trail",trolley);
                tongue[i]=AirObjects.Attach("Tow",trolley);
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
                V foot=Q.Euler(0,bearing[i],0)*new V(0,0,wheels?.405f:.292f);
                V footAt=at+heading*foot;
                if(!At(footAt,out V y,out var n)||Abs(y.y-at.y)>.112f)return false;
                pad[i]=inv*(y-at);
            }
            return true;
        }
        internal void Pose(V pivot,Q rot,float height,float spread,float drag,V left,V right,float raised=0){
            head.SetPositionAndRotation(pivot,rot);
            AirObjects.Set(slide,!tucked&&raised>.008f);AirObjects.Set(cap,!tucked&&raised>.015f);
            if(raised>.008f){
                var length=new V(1,raised,1);
                if(slide.localScale!=length)slide.localScale=length;
                cap.localPosition=V.up*raised;
            }
            if(spread>.959f){
                var ground=Flight.action.contacts;
                float opacity=ground.Shade(pivot)*.34f;
                for(int i=0;i<3&&drag<.1f&&opacity>.01f;i++)
                    ground.Stamp(pivot+rot*pad[i]-V.up*height,rot,wheels?.093f:.079f,wheels?.169f:.087f,opacity);
            }
            if(wheels){
                float hitch=E(.04f,.34f,drag);
                AirObjects.Set(trolley,hitch>.002f);
                if(hitch>.002f){
                    trolley.localScale=V.one*hitch;
                    Wagon(rot,height,spread*hitch,drag,left,right);
                }
                spread*=1-E(.13f,.42f,drag);
            }
            for(int i=0;i<3;i++){
                Q yaw=Q.Euler(0,bearing[i],0);
                V hinge=yaw*new V(0,-.055f,.049f);
                V end=pad[i]-V.up*height-hinge;
                float r=E(.23f+.063f*i,.843f+.052f*i,spread);
                Q angle=Q.FromToRotation(V.down,end)*yaw;
                legs[i].SetLocalPositionAndRotation(hinge,Q.Slerp(yaw,angle,r));
                float extension=Lerp(.472f,Clamp(end.magnitude,.438f,.907f),r);
                ends[i].localPosition=V.down*extension;
                ends[i].localScale=new V(1,Max(1,(extension-.395f)/.39f),1);
            }
        }
        void Wagon(Q yaw,float height,float spread,float drag,V l,V r){
            float unfold=E(.158f,.769f,spread);
            float lockDown=E(.471f,.947f,spread);
            float level=(pad[1].y+pad[2].y)*.5f;
            float tilt=Atan2(pad[1].y-pad[2].y,.751f)*Rad2Deg;
            float extension=Min(.625f,height-level-.134f);
            axle.SetLocalPositionAndRotation(new V(0,-Lerp(.311f,extension,lockDown),0),Q.Euler(0,0,tilt*lockDown));
            halfTrack=Lerp(.086f,.298f,unfold);
            for(int k=0;k<2;k++){
                int side=2*k-1;
                Q sideR=Q.Euler(0,180*k+180,0);
                // Keep the sliding end at the wheel hub throughout the stroke.
                axleLinks[k].SetLocalPositionAndRotation(new V(.054f*side,0,0),sideR);
                axleLinks[k].localScale=new V((halfTrack-.054f)/.244f,1,1);
                wheelsL[k].SetLocalPositionAndRotation(new V(side*halfTrack,0,0),sideR*Q.Euler(travel[k]*side,0,0));
                float hinge=.058f-.184f*lockDown;
                V origin=new V(side*Lerp(.031f,.018f,lockDown),-.064f+Min(0,hinge)-.181f*lockDown,Lerp(-.054f,-.014f,lockDown));
                float lean=E(.352f,.984f,spread);
                float grade=level+side*.166f*(pad[1].y-pad[2].y)/.751f;
                float down=Asin(Clamp((height+origin.y-grade-.030f)/.468f,.06f,.992f))*Rad2Deg;
                float rest=Lerp(down,8,drag);
                trail[k].SetLocalPositionAndRotation(origin,Q.Euler(Lerp(90,rest,lean),180-side*28*lean,0));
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
