using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using K=AH16N.Airborne.FieldKey;
using B=AH16N.Airborne.FieldBits;
using static UnityEngine.Mathf;
namespace AH16N.Airborne {
    internal static partial class FieldControl {
        static FieldStandModel ghost;
        static bool previewGood,planning;
        static float nextFoot;
        static V device,up;
        static float front;
        internal static bool Planning=>planning;
        internal static bool Placeable=>previewGood;
        internal static void CancelStand(){
            if(ghost!=null){ghost.Destroy();ghost=null;}
            planning=false;nextFoot=0;
        }
        static void StandInput(){
            if(input.item!=HandItem.Laser){
                if(planning)CancelStand();
                return;
            }
            var distance=FieldStand.Distance(local);
            if(distance>=0){
                if(planning)CancelStand();
                if(FieldKeys.Down(K.Deploy)&&!input.Has(B.Aim))input.keys|=B.Deploy;
                if(!input.Has(B.Aim)||distance>FieldStand.Range||FieldStand.Since(local)<FieldStand.Span)
                    input.keys&=~(B.Fire|B.Aim);
                if(input.Has(B.Aim)){
                    input.axis=V.zero;input.keys&=~(B.Sprint|B.Left|B.Right);
                }
                return;
            }
            if(input.Has(B.Aim)||input.Has(B.Fire)||read.loading||read.joined){
                if(planning){CancelStand();input.keys&=~(B.Fire|B.Aim);latch=true;}
                return;
            }
            if(FieldKeys.Down(K.Deploy))planning=true;
            if(!planning)return;
            bool commit=!FieldKeys.Held(K.Deploy);
            if(commit||Time.unscaledTime>=nextFoot){
                nextFoot=Time.unscaledTime+.045f;front=input.yaw;
                previewGood=FieldStand.Preview(local,front,out device,out up);
            }
            if(commit){
                if(previewGood)input.keys|=B.Deploy;
                else Warn(Msg.Floor);
                CancelStand();return;
            }
            if(ghost==null)ghost=new FieldStandModel(true);
            ghost.Show(device,up,front,0,1,previewGood);
        }
    }

    internal static partial class FieldSignals {
        // Render-only index. Never sent as an inventory tool.
        internal const byte Handset=9;
        sealed partial class Shape {
            // Form the overmould in one continuous profile. Only the inner
            // lip projects past the glass, with a real cutout for the LCD.
            void Phone(){
                if(!detail){
                    Shell(OD,V.zero,new V(168,86,17),9);
                    Shell(Black,new V(0,0,-9),new V(150,72,3),6);
                    Shell(Gunmetal,new V(-55,20,9),new V(35,29,4),5);
                    return;
                }
                int first=vertices.Count;
                const int sides=24;
                void Rim(V[] points,float x,float y,float r,float z){
                    for(int i=0;i<sides;i++){
                        int q=i/6;
                        float t=(q+(i%6)/5f)*PI*.5f;
                        points[i]=new V((q==0||q==3?1:-1)*(x-r)+r*Cos(t),
                            (q<2?1:-1)*(y-r)+r*Sin(t),z);
                    }
                }
                Rim(a,73,34.5f,6,-10.1f);Cap(a,sides,Black,true);
                Rim(b,74.9f,35.9f,7,-10.1f);Wrap(a,b,sides,Rubber);
                Rim(a,75.9f,36.9f,7.5f,-10.46f);Wrap(b,a,sides,OD);
                Rim(b,77,38.3f,8.4f,-10.56f);Wrap(a,b,sides,Nylon);
                Rim(a,81,41.4f,10,-10.48f);Wrap(b,a,sides,OD);
                Rim(b,83.5f,43.1f,11,-8.8f);Wrap(a,b,sides,Nylon);
                Rim(a,84.5f,44,12,-5.8f);Wrap(b,a,sides,OD);
                Rim(b,84.5f,44,12,4.8f);Wrap(a,b,sides,Nylon);
                Rim(a,81.5f,41,10,8);Wrap(b,a,sides,Gunmetal);
                Cap(a,sides,Rubber,false);
                for(int s=-1;s<=1;s+=2){
                    for(int y=-1;y<=1;y+=2){
                        V corner=new V(77*s,35*y,-11.3f);
                        Round(Rubber,corner,2.45f,1.4f);
                        Round(Metal,corner+V.back*.55f,1.6f,1.45f);
                        Round(Black,corner+V.back*1.3f,.85f,.6f,count:6);
                    }
                    for(int j=-4;j<=4;j++)
                        Shell(Rubber,new V(84*s,j*5,-1),new V(3,2.8f,10),.8f);
                }
                Shell(Black,new V(-55,20,8),new V(35,29,4),5);
                Round(Gunmetal,new V(-60,20,10),10,3);
                Round(Lens,new V(-60,20,12),7,2);
                // Narrow bevels previously compressed a full 64 px tile
                // into one pixel. At grazing angles the mip filter could
                // pick up the red swatch directly below the rubber. A
                // single object-space projection keeps the sampling rate
                // consistent around the rim and across each corner.
                for(int i=first;i<vertices.Count;i++){
                    var p=vertices[i]*.001f;
                    var u=uv[i];
                    u.x=(Floor(u.x*8)+.5f+2.4f*p.x+1.4f*p.z)/8;
                    u.y=(Floor(u.y*4)+.5f+2.4f*p.y-1.4f*p.z)/4;
                    uv[i]=u;
                }
            }
        }
    }

    internal sealed partial class FieldArms {
        Transform phone;
        bool wasLinked;
        float packedAt=-10;
        void Terminal(Transform instrument,float age,float aim,float step,float walk,V lag){
            if(!phone){
                phone=FieldSignals.Model(FieldSignals.Handset,root).transform;
                NearOnly(phone);FitWorkingHand();
            }
            float t=Time.time;
            bool place=age<.365f;
            AirObjects.Set(instrument,false);AirObjects.Set(phone,!place);
            float reach=Smooth(.01f,.23f,age)*(1-Smooth(.23f,.55f,age));
            float fetch=Smooth(.225f,.68f,age),lift=Smooth(.43f,.97f,age);
            float settle=Sin(PI*lift);
            V center=new V(.019f,-.121f,.349f);
            center+=new V(-lag.x*.003f+.008f*walk*Sin(step),.004f*walk*Sin(2*step)-lag.y*.003f+.0012f*Sin(t*2.34f),-.005f*walk*Cos(step));
            V at=V.Lerp(new V(.135f,-.41f,.191f),center,lift)+
                new V(.047f,.035f,.031f)*settle;
            at=V.Lerp(at,new V(0,-.018f,.244f),aim);
            Q rot=Q.Euler(35-16*lift-16*aim+6*settle,14*(1-lift)-4+lag.x,22*(1-lift)-3+aim*3+1.6f*walk*Sin(step));
            phone.SetLocalPositionAndRotation(at,rot);
            // The support hand follows the rotating leg collar. The right
            // hand brings the radio up first and catches its near rim.
            V socket=new V(.01f,-.16f,.404f)+new V(-.019f,-.052f,.144f)*reach;
            V l=V.Lerp(socket+new V(-.068f,-.004f,0),new V(-.206f,-.302f,.311f),fetch);
            V r=V.Lerp(socket+new V(.065f,-.006f,0),at+rot*new V(.065f,-.003f,0),Smooth(.14f,.53f,age));
            float close=Smooth(.53f,.88f,age);
            l=V.Lerp(l,at+rot*new V(-.065f,.002f,0),close)+V.left*(.023f*Sin(PI*close));
            fingers.Phone(.19f+.53f*fetch*(1-close),close);
            triggerHand.Phone(.18f+.43f*Sin(PI*fetch),Smooth(.19f,.50f,age));
            Hand(left,armL,-1,l,Q.Slerp(Q.Euler(5,29,-14),rot,close));
            Hand(right,armR,1,r,Q.Slerp(Q.Euler(6,-23,12),rot,Smooth(.14f,.5f,age)));
        }
    }
}
