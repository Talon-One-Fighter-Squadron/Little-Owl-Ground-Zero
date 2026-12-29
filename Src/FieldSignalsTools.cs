using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal static partial class FieldSignals {
        sealed partial class Shape {
            // The scout's field glasses retain the twin-barrel silhouette.
            // Revolve one strip at a time so that the pressed beads have
            // crisp shoulders but each curved surface shares its normals.
            void CanStrip(int colour,float y,float r,float end,float tip,bool print=false){
                int sides=detail?36:12;
                int tile=-1;
                for(int i=0;i<sides;i++){
                    // The camera looks slightly around the right side.
                    // Replace the front sector with the curved stencil,
                    // splitting vertices only at its two UV seams.
                    bool ink=print&&i>=12&&i<24;
                    int next=ink?16:colour;
                    for(int k=tile==next?1:0;k<=1;k++){
                        float t=((float)(i+k)/sides-.5f)*2*PI+PI/9;
                        float u=ink?(i+k-12)/12f:(float)(i+k)/sides;
                        V radial=new V(Sin(t),0,-Cos(t));
                        Vertex(radial*r+V.up*y,next,u,0);
                        Vertex(radial*tip+V.up*end,next,u,1);
                    }
                    int j=vertices.Count-2;
                    Tri(j-2,j-1,j);Tri(j,j-1,j+1);
                    tile=next;
                }
            }
            void Grenade(){
                // Rolled heel, enamel wall, dye band and crimped lid.
                Round(OD,new V(0,-60.5f,0),28.5f,1,vertical,30,detail?24:12);
                CanStrip(Olive,-60,30,-58,32);
                CanStrip(OD,-58,32,-54,32);
                CanStrip(Olive,-54,32,-53,31.5f);
                if(detail){
                    CanStrip(OD,-53,31.5f,-48,31.5f);
                    CanStrip(Gunmetal,-48,31.5f,-47,31.5f);
                    CanStrip(band,-47,31.5f,-44,31.5f);
                    CanStrip(OD,-44,31.5f,-42,31.5f);
                    CanStrip(OD,-42,31.5f,34,31.5f,true);
                }else CanStrip(OD,-53,31.5f,34,31.5f);
                CanStrip(band,34,31.5f,46,31.5f);
                CanStrip(OD,46,31.5f,49,31.5f);
                CanStrip(Gunmetal,49,31.5f,50,31.5f);
                CanStrip(Olive,50,31.5f,51,32.3f);
                CanStrip(OD,51,32.3f,54,32.3f);
                CanStrip(Olive,54,32.3f,55,31.3f);
                CanStrip(OD,55,31.3f,55,29);
                CanStrip(Gunmetal,55,29,53.8f,28);
                CanStrip(band,53.8f,28,53.8f,18);
                CanStrip(OD,53.8f,18,57,15);
                Round(Gunmetal,new V(0,63,0),14,14,vertical);
                CanStrip(Metal,57,15,58,13.8f);
                Shell(Olive,new V(0,73,0),new V(22,12,28),3);
                // Pressed lever with a folded end and rolled shoulders.
                Shell(Metal,new V(0,81,3),new V(16,4,37),1.6f);
                Shell(Metal,new V(0,67,27),new V(16,34,4),1.5f,Q.Euler(-25,0,0));
                Shell(Metal,new V(0,5,35),new V(16,98,4),1.5f,Q.Euler(-2,0,0));
                Round(Metal,new V(0,75,-8),3.1f,26,across);
                if(!detail)return;
                CanStrip(Olive,58.5f,14,59.5f,15.6f);
                CanStrip(OD,59.5f,15.6f,63,15.6f);
                CanStrip(Olive,63,15.6f,64,14);
                Round(Metal,new V(0,66,0),14.5f,2.5f,vertical,14,12);
                Shell(Gunmetal,new V(0,81.7f,3),new V(9,3.5f,29),1.6f);
                Shell(band,new V(0,83.4f,6),new V(6,.6f,11),.2f);
                Shell(Metal,new V(0,77,-15),new V(16,10,3),1);
                Round(Gunmetal,new V(0,77,-15),3,19,across);
                Shell(Gunmetal,new V(0,7,36),new V(9,81,3.6f),1.3f,Q.Euler(-2,0,0));
                for(int sign=-1;sign<=1;sign+=2){
                    float x=sign*6.9f;
                    Shell(Metal,new V(x,82,3),new V(1.8f,3,34),.8f);
                    Shell(Metal,new V(x,66,28),new V(1.8f,33,3),.8f,Q.Euler(-25,0,0));
                    Round(Steel,new V(sign*9.5f,77,-15),1.8f,1,across);
                    Round(Metal,new V(sign*12,75,-8),4.8f,2.4f,across);
                    Round(Steel,new V(sign*13.2f,75,-8),3.6f,1,across);
                    Round(Black,new V(sign*13.8f,75,-8),1.9f,.4f,across);
                    Round(Gunmetal,new V(sign*11,73,8),2.8f,1.4f,across);
                    Round(Steel,new V(sign*11.8f,73,8),1.6f,.7f,across);
                }
            }
            // Sweep a round wire without the caps and seams of short rods.
            void WireEye(V center,float radius,float gauge,Q turn,int steps){
                int n=vertices.Count;
                for(int i=0;i<steps;i++){
                    float angle=i*2*PI/steps;
                    V radial=new V(Cos(angle),Sin(angle),0);
                    for(int k=0;k<6;k++){
                        float a=k*PI/3;
                        V point=radial*(radius+gauge*Cos(a))+V.forward*(gauge*Sin(a));
                        Vertex(center+turn*point,Steel,.5f+.45f*radial.x,.5f+.45f*radial.y);
                        int j=n+6*i,next=n+6*((i+1)%steps),m=(k+1)%6;
                        Tri(j+k,next+k,j+m);Tri(j+m,next+k,next+m);
                    }
                }
            }
            internal Mesh Ring(){
                // The finger and pin animation share this center. The eye
                // is turned across the main ring so the two links interlock.
                WireEye(V.zero,12.5f,1.52f,Q.Euler(16,-9,-8),28);
                WireEye(new V(-12.3f,2,-1.4f),3.4f,.95f,vertical,12);
                Round(Steel,new V(-36,3,4),1.15f,28,across);
                Rod(Steel,new V(-22.5f,3,4),new V(-15,2,-1.4f),1.15f);
                return Upload("Smoke pull ring");
            }
            void Beacon(){
                Shell(Gunmetal,new V(0,-3,0),new V(49,82,34),8);
                Shell(Rubber,new V(0,24,0),new V(51,20,36),6);
                Shell(Black,new V(0,38,0),new V(44,18,31),7);
                Round(Black,new V(0,44,0),13.7f,11,vertical,11);
                Shell(OD,new V(0,-34,0),new V(51,25,36),5);
                Shell(Rubber,new V(0,-14,-17),new V(39,25,3),2);
                Print(new V(0,-14,-18.6f),V.right*15,V.up*11,18);
                Round(Rubber,new V(-6,10,-17),7.7f,5);
                Round(Red,new V(-6,10,-20),5.3f,2);
                if(!detail)return;
                Shell(Metal,new V(0,-4,20),new V(27,52,3),1);
                for(int i=-1;i<=1;i+=2){
                    for(int j=0;j<4;j++)Shell(Black,new V(i*24.7f,-14+j*7,0),new V(3,3,22),1);
                    Round(Steel,new V(i*14,-34,-18),2.6f,2,count:6);
                    Shell(Olive,new V(i*18,10,-20),new V(3,11,6),1);
                }
                for(int i=0;i<3;i++)Round(Metal,new V(0,39+i*3,0),14.3f,1.6f,vertical);
                Loop(Gunmetal,new V(0,-48,0),5.5f,1.8f,Q.identity);
            }
            void Stick(){
                Round(Glow,V.zero,7.6f,131,vertical,6.8f);
                Round(Olive,new V(0,-66,0),8.2f,9,vertical);
                Round(Tan,new V(0,66,0),7.7f,7,vertical,6);
                Loop(Tan,new V(0,74,0),6,1.8f,Q.identity);
                if(!detail)return;
                for(int j=0;j<4;j++)Round(OD,new V(0,-59-j*3,0),8.34f,1.54f,vertical);
                Rod(Tan,new V(5,77,0),new V(8,61,0),1.6f);
                Rod(Ivory,new V(-2,-49,-7.5f),new V(-1.9f,55,-6.8f),.38f);
            }
        }
    }
}
