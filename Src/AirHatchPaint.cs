using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal sealed partial class HatchSkin {
        sealed partial class Opening {
            // Use the hull's own paint, including its camouflage, roughness
            // and wear. Only the narrow metal edges need new coordinates.
            // The visible outside of the door keeps the exact original UVs.
            int u0,u1,u2,normal,tangent;
            float area;
            readonly float[] depth=new float[9];
            void Swatch(int p,int q,int r,V ab,V ac){
                // Stretch each strip along the longest edge and keep
                // its UVs well inside a single painted triangle.
                float pq=ab.sqrMagnitude,pr=ac.sqrMagnitude,qr=(ab-ac).sqrMagnitude;
                if(pr>pq&&pr>=qr){u0=p;u1=r;u2=q;}
                else if(qr>pq){u0=q;u1=r;u2=p;}
                else{u0=p;u1=q;u2=r;}
            }
            // Avoid carrying a piece of a window, spare or warning chevron
            // along an entire edge. Prefer broad, level armour immediately
            // over the opening where the original door has these markings.
            void Roof(){
                float best=.09f;
                for(int i=0;i<shell.Count;i+=3){
                    int p=shell[i],q=shell[i+1],r=shell[i+2];
                    V a=basis[p];
                    if(a.y<b.high-.025f||a.y>b.high+.52f)continue;
                    V ab=basis[q]-a,ac=basis[r]-a;
                    if(Abs(ab.y)>.14f||Abs(ac.y)>.14f)continue;
                    V mid=a+(ab+ac)/3;
                    float z=mid.z-b.slope*mid.y;
                    if(z<-.07f||z>2.12f||Abs(mid.x)>1.12f)continue;
                    float score=ab.z*ac.x-ab.x*ac.z;
                    if(score<=best)continue;
                    best=score;Swatch(p,q,r,ab,ac);
                }
            }
            void Survey(List<int> panel){
                for(int i=0;i<panel.Count;i+=3){
                    int p=panel[i],q=panel[i+1],r=panel[i+2];
                    V a=basis[p],ab=basis[q]-a,ac=basis[r]-a;
                    float det=ab.x*ac.y-ab.y*ac.x;
                    if(Abs(det)<.00001f)continue;
                    V mid=a+(ab+ac)/3;
                    // Skip the scout's spare wheel, tools and the second wall.
                    if(mid.z<-.08f||mid.z>.165f)continue;
                    float score=Abs(det)*(mid.y>b.high*.63f?.4f:1);
                    if(score>area){area=score;Swatch(p,q,r,ab,ac);}
                    for(int n=0;n<depth.Length;n++){
                        float x=(n%3-1)*.38f*b.span-a.x;
                        float y=(n<3?.16f:n<6?.5f:.985f)*b.high-a.y;
                        float s=(x*ac.y-y*ac.x)/det,t=(ab.x*y-ab.y*x)/det;
                        if(s<0||t<0||s+t>1)continue;
                        float z=a.z+ab.z*s+ac.z*t;
                        if(z>=-.08f)depth[n]=Min(depth[n],z);
                    }
                }
            }
            internal void Dress(){
                h.lining=b.Side?.156f:.048f;
                for(int i=0;i<depth.Length;i++)depth[i]=float.PositiveInfinity;
                Survey(leaf);
                if(b.split)Survey(second);
                if(area==0)return;
                if(b.SpareDoor||b.Side||b.hull=="linebreaker_IFV_chassis_LOD0")Roof();
                normal=h.source.GetVertexAttributeOffset(VertexAttribute.Normal)/4;
                tangent=h.source.GetVertexAttributeOffset(VertexAttribute.Tangent)/4;
                if(normal<=0||tangent<=0||h.source.GetVertexAttributeDimension(VertexAttribute.Tangent)!=4)return;

                float outer=b.Side?.100f:0,top=float.NegativeInfinity;
                for(int i=0;i<depth.Length;i++){
                    if(depth[i]>.165f)continue;
                    outer=Max(outer,depth[i]);
                    if(i>=6)top=Max(top,depth[i]);
                }
                if(top<-.08f)top=outer;
                float rake=Sqrt(1+b.slope*b.slope);
                // Keep the pressed backing behind the native sheet even on
                // inset doors. Cap travel to protect the rear occupant.
                h.lining=Min(outer+.061f*rake,b.Side?.19f:b.SpareDoor?.111f:.133f);
                V up=new V(0,1,-b.slope);
                V into=new V(0,b.slope,1)/rake;
                // A narrow folded header sits inside the aperture. Recess
                // just the outer lip of the rubber surround behind it.
                float lip=Clamp(top+.006f,b.Side?.025f:-.008f,b.Side?.126f:.083f);
                if(b.SpareDoor)lip=Max(.065f,lip);
                h.recess=Clamp(lip+.012f-(b.Side?.024f:-.025f),0,.12f);
                Box(shell,up*(b.high-.019f)+V.forward*(lip+.021f),
                    V.right*(b.span*.499f),up*.018f,V.forward*.021f);
                float width=b.split?b.span*.5f:b.span;
                void Plate(List<int> panel,int sign){
                    V center=V.right*(sign*width*.5f)+up*(b.high*.5f)+V.forward*h.lining;
                    // The padded liner and all levers sit in front of this
                    // return. Leave a seam between opposing hinged leaves.
                    Box(panel,center-into*.026f,V.right*(width*.5f-.0018f),
                        up*(b.high*.5f-.003f),into*.027f);
                    // The sloped AFV8 skin sits forward of its pressed
                    // backing. Fold a single top edge into the backing.
                    if(b.hull=="AFV8_chassis"){
                        float front=(h.lining-top)/rake;
                        if(front>.052f)Face(panel,center+up*(b.high*.5f-.005f)-into*((front+.039f)*.5f),
                            V.right*(width*.5f-.002f),-into*((front-.039f)*.5f));
                    }
                }
                Plate(leaf,b.split?1:0);
                if(b.split)Plate(second,-1);
            }
            // Append to the two existing draws during the single hull cut.
            // The new faces inherit the renderer and its per-instance skin.
            void Box(List<int> panel,V c,V x,V y,V z){
                Face(panel,c-z,-x,y);Face(panel,c+z,x,y);
                Face(panel,c-x,z,y);Face(panel,c+x,-z,y);
                Face(panel,c-y,x,z);Face(panel,c+y,x,-z);
            }
            void Face(List<int> panel,V c,V dx,V dy){
                V n=b.inward*V.Cross(dx,dy).normalized,t=b.inward*dx.normalized;
                int first=count;
                for(int i=0;i<4;i++){
                    int j=Reserve();
                    bool right=i==1||i==2,up=i>=2;
                    float u=right?.685f:.085f,v=up?.22f:.09f;
                    int k=j*stride;
                    for(int a=3;a<stride;a++)
                        values[k+a]=(1-u-v)*values[u0*stride+a]+u*values[u1*stride+a]+v*values[u2*stride+a];
                    V p=b.From(c+(right?dx:-dx)+(up?dy:-dy));
                    values[k]=p.x;values[k+1]=p.y;values[k+2]=p.z;
                    values[k+normal]=n.x;values[k+normal+1]=n.y;values[k+normal+2]=n.z;
                    values[k+tangent]=t.x;values[k+tangent+1]=t.y;values[k+tangent+2]=t.z;
                    values[k+tangent+3]=1;
                }
                panel.Add(first);panel.Add(first+1);panel.Add(first+2);
                panel.Add(first);panel.Add(first+2);panel.Add(first+3);
            }
        }
    }
}
