using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal static partial class FieldSignals {
        // The field rig and the first-person hands share the same sockets.
        internal static readonly V DesignatorLeft=new V(-.091f,-.003f,.003f);
        internal static readonly V DesignatorRight=new V(.091f,-.003f,.003f);
        sealed partial class Shape {
            // A split clamshell around the optical bench. The hand wells
            // narrow at the middle and flare at the ends of the grip.
            void Housing(){
                void Section(V[] row,float z,float x,float h){
                    row[0]=new V(x,19,z);
                    row[1]=new V(x-6,30,z);
                    row[2]=new V(x-19,h-1,z);
                    row[3]=new V(x-28,h,z);
                    row[4]=new V(28-x,h,z);
                    row[5]=new V(19-x,h-1,z);
                    row[6]=new V(6-x,30,z);
                    row[7]=new V(-x,19,z);
                    row[8]=new V(-x,-23,z);
                    row[9]=new V(16-x,-37,z);
                    row[10]=new V(x-16,-37,z);
                    row[11]=new V(x,-23,z);
                }
                Section(a,-58,83,35);Cap(a,12,Tan,true);
                void Span(float z,float width,float top,int tone){
                    Section(b,z,width,top);
                    Wrap(a,b,12,tone);
                    for(int i=0;i<12;i++)a[i]=b[i];
                }
                Span(-52,90,40,Tan);
                Span(-39,90,40,Tan);
                Span(-33,82,40,Tan);
                Span(36,82,40,Tan);
                Span(49,93,40,Tan);
                Span(65,93,40,Tan);
                Span(69,91,37,Olive);
                Cap(a,12,Tan,false);
                Shell(Gunmetal,new V(0,-38,4),new V(126,7,105),5);
                Shell(Tan,new V(0,-42,6),new V(116,9,101),5);
                if(detail){
                    // Battery tray on the underside, visible in the lowered carry.
                    Shell(Olive,new V(0,-46.6f,3),new V(99,81,2),7,vertical);
                    Shell(Rubber,new V(0,-47.7f,3),new V(94,76,1.6f),6,vertical);
                    Shell(Tan,new V(0,-48.8f,3),new V(91,73,2.1f),5,vertical);
                    for(int s=-1;s<=1;s+=2){
                        Shell(Tan,new V(s*27,-50.6f,4),new V(4,43,2.2f),1.3f,vertical);
                        for(int k=-1;k<=1;k+=2){
                            Round(Gunmetal,new V(s*38,-50,3+k*29),3.2f,1.5f,vertical,count:10);
                            Round(Black,new V(s*38,-50.8f,3+k*29),1.7f,1,vertical,count:6);
                        }
                    }
                    Shell(Gunmetal,new V(0,-50,-26),new V(23,12,3),2,vertical);
                    for(int j=0;j<3;j++)Shell(Metal,new V(0,-52,-29+j*3),new V(15,1.1f,1.2f),.3f,vertical);
                    Round(Olive,new V(0,-50,7),12,2.9f,vertical,count:18);
                    Round(Alloy,new V(0,-51.7f,7),7,1.8f,vertical,count:16);
                    Round(Rubber,new V(0,-52.6f,7),4,1,vertical,count:14);
                }
                // Face plate, lens bezel seals and a rubber impact strip.
                Shell(Rubber,new V(0,0,71),new V(184,76,6),16);
                Shell(Tan,new V(0,0,75),new V(181,73,6),15);
                Objective(-51,0,31,Black);
                Objective(48,2,29,Lens);
                Objective(-1,13,14,Lens);
                Objective(-1,-15,11,Black);
                if(detail){
                    for(int side=-1;side<=1;side+=2){
                        Fastener(78*side,22,78,1);
                        Fastener(78*side,-22,78,1);
                        Fastener(23*side,28,78,1);
                        Fastener(23*side,-28,78,1);
                    }
                }
            }
            // Shared exterior: keep the shoulder pads, flared eyeguard and
            // objective spacing but omit the fine recesses and switch caps.
            void FieldLocator(){
                Shell(Tan,new V(0,0,7),new V(179,80,132),19);
                Shell(Gunmetal,new V(0,0,74),new V(180,76,7),16);
                Shell(Gunmetal,new V(0,42,26),new V(53,39,5),9,vertical);
                for(int s=-1;s<=1;s+=2){
                    GripPad(s);
                    Round(Rubber,new V(50*s,0,82),31,17,tip:27,count:12);
                    Round(Lens,new V(50*s,0,91),22,2,count:12);
                    Round(Black,new V(31*s,3,-66),23,19,count:10);
                    Round(Lens,new V(31*s,3,-76),14,2,count:10);
                    Round(Black,new V(0,14*s,79),12,8);
                }
                FaceSeal();
            }
            void Designator(){
                instrument=true;
                if(!detail){FieldLocator();return;}
                Housing();
                // Independent optical wells under one flexible light seal.
                Shell(Gunmetal,new V(0,1,-59),new V(134,62,8),18);
                for(int s=-1;s<=1;s+=2){
                    int x=s*31;
                    Bezel(new V(x,4,-62),-1,22,28,Lens,true);
                    GripPad(s);
                    if(detail){
                        Fastener(s*71,17,-58,-1);
                        Fastener(s*71,-20,-58,-1);
                    }
                }
                FaceSeal();
                Console();
            }

            void FaceSeal(){
                // The outer lip curves back at the temples. A deep central
                // bridge underneath allows the brow to sit against the hood.
                int count=detail?32:16;
                void Ring(V[] row,float w,float h,float depth,float wing){
                    for(int i=0;i<count;i++){
                        float t=i*(2*PI/count),x=-Cos(t),y=Sin(t);
                        x=Sign(x)*Pow(Abs(x),.69f);
                        y=Sign(y)*Pow(Abs(y),.66f);
                        float nose=y<0?SmoothStep(0,1,1-x*x*4.5f):0;
                        row[i]=new V(w*x,3+h*y+19*nose,-depth-wing*x*x+6*nose);
                    }
                }
                Ring(a,63,30,59,0);
                void Next(float w,float h,float depth,float wing,int tone){
                    Ring(b,w,h,depth,wing);
                    // Continuous normals along each moulded lip, with a
                    // hard break only at the change of rubber compound.
                    int start=vertices.Count;
                    for(int i=0;i<count;i++){
                        float u=.5f+.47f*Cos(PI*2*i/count);
                        Vertex(a[i],tone,u,0);Vertex(b[i],tone,u,1);
                        int x=start+i*2,y=start+((i+1)%count)*2;
                        Tri(x,y,y+1);Tri(x,y+1,x+1);
                        a[i]=b[i];
                    }
                }
                if(detail){
                    Next(67,33,65,0,Gunmetal);
                    Next(66,32,69,0,Black);
                    Next(62,30,73,1,Rubber);
                    Next(64,31,77,2,Gunmetal);
                }
                Next(73,37,86,10,Rubber);
                Next(76,40,92,15,Rubber);
                if(detail){
                    Next(76,40,94,15,Gunmetal);
                    Next(74,39,96,15,Rubber);
                }
                Next(70,35,94,15,Rubber);
                Next(65,31,85,7,Black);
                Next(57,26,63,0,Black);
            }
            void GripPad(int side){
                var middle=new V(83*side,-2,2);
                Shell(Rubber,middle,new V(28,79,64),12,vertical);
                if(!detail)return;
                // Scalloped elastomer wraps over each outer shoulder.
                Shell(Gunmetal,new V(84*side,29,3),new V(25,79,10),7,vertical);
                Shell(Rubber,new V(84*side,32,3),new V(23,74,8),7,vertical);
                for(int i=0;i<9;i++){
                    float arc=1-Abs(i-4)*.14f;
                    Shell(Gunmetal,new V((84+arc)*side,36,6.7f*i-24),new V(16*arc,2,2),0,vertical);
                }
                for(int i=0;i<5;i++)
                    Shell(Gunmetal,new V(97*side,-23+10*i,1),new V(2.6f,3,49),0);
                Shell(Tan,new V(85*side,5,-46),new V(17,21,13),5);
                Loop(Metal,new V(90*side,4,-55),8,1.7f,across);
            }
            void Console(){
                // Flush top cover. The range key is guarded, and the zoom
                // keys have raised bars that can be felt with gloves.
                Shell(Rubber,new V(0,40,2),new V(113,116,3),14,vertical);
                Shell(Tan,new V(0,41,2),new V(110,113,4),13,vertical);
                Shell(Olive,new V(0,43,27),new V(53,36,3),5,vertical);
                Shell(Rubber,new V(0,44.5f,27),new V(50,33,2),4,vertical);
                Shell(Olive,new V(0,43,-28),new V(38,39,3),6,vertical);
                Shell(Gunmetal,new V(0,44,-28),new V(36,36,3),5,vertical);
                for(int s=-1;s<=1;s+=2){
                    for(int j=0;j<2;j++){
                        float x=(38-j*2)*s,z=-4-j*25;
                        Round(Gunmetal,new V(x,44,z),11,5,vertical,10,16);
                        Round(s==1&&j==0?Red:Rubber,new V(x,47,z),8.6f,4,vertical,8,14);
                        if(!detail)continue;
                        if(s==-1){
                            Shell(Ivory,new V(x,49,z),new V(9,1,1.6f));
                            if(j==0)Shell(Ivory,new V(x,49,z),new V(1.6f,1,9));
                        }else if(j==0){
                            Shell(Rubber,new V(x,49,z),new V(8,1.4f,1.1f));
                            for(int b=-1;b<=1;b+=2)Shell(Tan,new V(x+11*b,46,z),new V(3,15,10),1,vertical);
                        }else{
                            for(int r=-1;r<=1;r++)
                                Shell(Metal,new V(x,49,z+r*3),new V(8,1,1.1f));
                        }
                    }
                    if(detail){
                        for(int j=-1;j<=1;j+=2){
                            Round(Metal,new V(45*s,43,1+44*j),3.2f,1.4f,vertical,count:10);
                            Round(Black,new V(45*s,43.8f,1+44*j),1.9f,1,vertical,count:6);
                        }
                        Shell(Olive,new V(s*63,39,0),new V(4,84,4),1.5f,vertical);
                    }
                }
                if(!detail)return;
                for(int i=0;i<4;i++)
                    Shell(Rubber,new V(0,45.6f,-19-i*6),new V(23,2.6f,1.4f),.6f,vertical);
            }
            void Fastener(float x,float y,float z,int side){
                Round(Gunmetal,new V(x,y,z),3.1f,2.3f,count:7);
                Round(Steel,new V(x,y,z+side),2.2f,1.2f,count:6);
                Round(Black,new V(x,y,z+1.6f*side),1.3f,.4f,count:6);
            }
            // Annuli, including the inner wall, share the same angular
            // samples. Positive depth runs away from the housing on either
            // face. Flipping X with Z keeps the winding and lighting intact.
            void Bezel(V center,int direction,float radius,int count,int glass,bool eye){
                float r=radius;
                void Edge(V[] row,float size,float z){
                    for(int i=0;i<count;i++){
                        float t=2*PI*i/count;
                        row[i]=center+new V(direction*Cos(t)*size*r,Sin(t)*size*r,direction*z);
                    }
                }
                void Band(int paint,float size,float z){
                    Edge(b,size,z);Wrap(a,b,count,paint);
                    for(int i=0;i<count;i++)a[i]=b[i];
                }
                Edge(a,.93f,-2);
                if(eye){
                    if(detail){
                        Band(Gunmetal,1,4);Band(Metal,1,7);
                        Band(Rubber,.91f,10);Band(Rubber,.89f,16);
                    }
                    Band(Rubber,1,22);
                    if(detail){Band(Rubber,1,25);Band(Rubber,.92f,27);}
                    Band(Rubber,.73f,26);
                    Band(Black,.66f,17);
                    if(detail)Band(Metal,.59f,17);
                }else{
                    float rim=r*.57f;
                    if(detail){
                        Band(Tan,1,rim*.15f);Band(Tan,.98f,rim*.43f);
                        Band(Olive,.94f,rim*.49f);
                        Band(Sand,.94f,rim*.58f);
                        Band(Gunmetal,.90f,rim*.64f);
                    }
                    Band(Rubber,.90f,rim*.94f);
                    Band(Rubber,.84f,rim);
                    Band(Black,.76f,rim);
                    Band(Black,.73f,rim*.60f);
                    if(detail)Band(glass==Black?Amber:Metal,.69f,rim*.60f);
                }
                // The centre is slightly convex. Project the same coating
                // across the lens instead of repeating it around each facet.
                int first=vertices.Count;
                float depth=eye?17:r*.342f;
                Vertex(center+new V(0,0,direction*(depth+r*.041f)),glass,.5f,.5f);
                for(int i=0;i<count;i++){
                    float t=2*PI*i/count;
                    Vertex(a[i],glass,.5f+.48f*Cos(t),.5f+.48f*Sin(t));
                    Tri(first,first+1+i,first+1+(i+1)%count);
                }
            }
            void Objective(int x,int y,int r,int glass){
                int n=r>20?20:12;
                Bezel(new V(x,y,77),1,r,n,glass,false);
                if(!detail||r<20)return;
                for(int i=0;i<4;i++){
                    float a=i*PI*.5f;
                    Round(Gunmetal,new V(x+.96f*r*Cos(a),y+.96f*r*Sin(a),82),2.4f,5,count:6);
                }
            }
        }
    }
}
