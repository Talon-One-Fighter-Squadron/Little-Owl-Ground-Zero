using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
using UV=UnityEngine.Vector2;

namespace AH16N.Airborne {
    internal static partial class AirObjects {
        static Texture2D dressingWeave,dressingRelief;
        static Material dressingCloth,dressingClose,padCloth;
        static Texture2D padWeave;
        static Mesh folded;
        // A single local mesh, only drawn while the dressing is in hand.
        internal static Transform FoldedPad(Transform root){
            if(!folded){
                folded=new AidPouch().Fold();
                padWeave=new Texture2D(64,64,TextureFormat.RGBA32,true){name="Folded cotton"};
                var weave=new Color32[64*64];
                for(int i=0;i<weave.Length;i++){
                    int x=i%64,y=i/64;
                    int v=121+((x&1)+(y&1))*8-((x^y)&2)*5;
                    bool stitch=(x==9||x==12)&&y%4!=0;
                    weave[i]=stitch?new Color32(76,99,98,255):new Color32((byte)v,(byte)(v-4),(byte)(v-15),255);
                }
                padWeave.SetPixels32(weave);padWeave.Apply(true,true);
                padCloth=new Material(DressingMaterial()){name="Field / woven dressing"};
                padCloth.SetTexture("_BaseMap",padWeave);
            }
            var pad=new GameObject("Folded dressing"){layer=root.gameObject.layer};
            pad.SetActive(false);pad.transform.SetParent(root,false);
            pad.AddComponent<MeshFilter>().sharedMesh=folded;
            pad.AddComponent<MeshRenderer>().sharedMaterial=padCloth;
            return pad.transform;
        }
        internal static void ReleaseDressing(){
            if(dressingClose)Object.Destroy(dressingClose);
            if(dressingRelief)Object.Destroy(dressingRelief);
            dressingClose=null;dressingRelief=null;
            if(dressingCloth)Object.Destroy(dressingCloth);
            if(dressingWeave)Object.Destroy(dressingWeave);
            dressingCloth=null;dressingWeave=null;
            if(folded)Object.Destroy(folded);
            if(padCloth)Object.Destroy(padCloth);
            if(padWeave)Object.Destroy(padWeave);
            folded=null;padCloth=null;padWeave=null;
        }
        static Material DressingMaterial(){
            if(dressingCloth)return dressingCloth;
            dressingWeave=Texture("AidWeave.png",false);
            dressingWeave.wrapMode=TextureWrapMode.Clamp;
            dressingCloth=new Material(finish.shader){name="Field / ripstop aid pouch",enableInstancing=true};
            dressingCloth.SetTexture("_BaseMap",dressingWeave);
            dressingCloth.SetColor("_BaseColor",Color.white);
            dressingCloth.SetFloat("_Smoothness",.14f);
            dressingCloth.SetFloat("_Metallic",0);
            return dressingCloth;
        }

        static Material NearDressingMaterial(){
            if(dressingClose)return dressingClose;
            var cloth=DressingMaterial();
            if(!cloth.HasProperty("_BumpMap"))return cloth;
            dressingRelief=Texture("AidRelief.png",true);
            dressingRelief.wrapMode=TextureWrapMode.Clamp;
            dressingClose=new Material(cloth){name="Field / woven nylon close"};
            dressingClose.SetTexture("_BumpMap",dressingRelief);
            dressingClose.SetFloat("_BumpScale",.51f);
            dressingClose.SetFloat("_Smoothness",.098f);
            dressingClose.EnableKeyword("_NORMALMAP");
            return dressingClose;
        }
        // One draw at each distance. Dimensions below are millimetres in the
        // hand sockets' coordinate system, with the badge facing the camera (-Z).
        sealed class AidPouch {
            const int Print=0,Badge=1,Binding=2,Zip=3,Steel=4,Web=5,Edge=6,Shadow=7;
            readonly List<V> points=new List<V>(1024);
            readonly List<UV> uv=new List<UV>(1024);
            readonly List<int> faces=new List<int>(1536);
            int Vertex(int fabric,V p,float u=0,float v=0){
                UV st;
                if(fabric==Print){
                    // Project out over each padded edge so the print continues
                    // across the bevel without a seam around the front panel.
                    float side=1+(36-Mathf.Abs(p.z))*.0045f;
                    st=new UV(200+p.x*1.51f*side,256+p.y*1.51f*side);
                }else if(fabric==Badge)st=new UV(456+p.x*1.65f,64+(p.y-10)*1.65f);
                else st=new UV(456+u,64*fabric+32+v);
                uv.Add(st/512);points.Add(p*.001f);return points.Count-1;
            }
            void Triangle(int a,int b,int c){faces.Add(a);faces.Add(b);faces.Add(c);}
            void Quad(int fabric,V a,V b,V c,V d){
                float span=Mathf.Min(44,(b-a).magnitude*1.35f);
                int k=Vertex(fabric,a,-span,-21);
                Vertex(fabric,b,span,-21);Vertex(fabric,c,span,21);Vertex(fabric,d,-span,21);
                Triangle(k,k+1,k+2);Triangle(k,k+2,k+3);
            }
            // Rounded, counter-clockwise cross sections, front to back.
            static V[] Ring(int steps,float w,float h,float r,float z,float y=0){
                var a=new V[4*(steps+1)];
                for(int k=0;k<4;k++)for(int j=0;j<=steps;j++){
                    float t=(k+(float)j/steps)*Mathf.PI*.5f;
                    float x0=k==0||k==3?w-r:r-w;
                    float y0=k<2?h-r:r-h;
                    a[k*(steps+1)+j]=new V(x0+r*Mathf.Cos(t),y+y0+r*Mathf.Sin(t),z);
                }
                return a;
            }
            void Band(int fabric,V[] a,V[] b){
                for(int i=0;i<a.Length;i++){
                    int j=(i+1)%a.Length;
                    Quad(fabric,a[i],a[j],b[j],b[i]);
                }
            }
            void Cap(int fabric,V[] ring,V center,bool back=false){
                int k=Vertex(fabric,center);
                foreach(var v in ring)Vertex(fabric,v);
                for(int i=0;i<ring.Length;i++){
                    int a=k+1+i,b=k+1+(i+1)%ring.Length;
                    if(back)Triangle(k,a,b);else Triangle(k,b,a);
                }
            }
            // Sewn tape segments and the rectangular sections of a zip slider.
            void Strip(int fabric,V a,V b,float width,float thickness,V across){
                V w=across*(width*.5f),h=V.Cross(b-a,across).normalized*(thickness*.5f);
                Quad(fabric,a-w+h,b-w+h,b+w+h,a+w+h);
                Quad(fabric,a+w-h,b+w-h,b-w-h,a-w-h);
                Quad(fabric,a-w-h,b-w-h,b-w+h,a-w+h);
                Quad(fabric,a+w+h,b+w+h,b+w-h,a+w-h);
                Quad(fabric,a-w-h,a-w+h,a+w+h,a+w-h);
                Quad(fabric,b+w-h,b+w+h,b-w+h,b-w-h);
            }
            internal Mesh Fold(){
                // Stagger the folded edges and round off the stacked layers.
                for(int i=-1;i<=1;i++){
                    float z=i*6;
                    var lo=Ring(3,37,29,6,z-2.95f,i);
                    var mid=Ring(3,39,31,8,z,i);
                    var hi=Ring(3,37,29,6,z+2.95f,i);
                    if(i==-1)Cap(Web,lo,new V(0,i,z-2.95f));
                    Band(Web,lo,mid);Band(Web,mid,hi);
                    if(i==1)Cap(Web,hi,new V(0,i,z+2.95f),true);
                }
                for(int i=0;i<points.Count;i++){
                    var p=points[i];
                    uv[i]=new UV(.5f+p.x*12,.5f+p.y*15);
                    p.z+=2.7f*p.x*p.x+1.2f*p.x*p.y;
                    points[i]=p;
                }
                var cloth=new Mesh{name="Folded dressing"};
                cloth.SetVertices(points);cloth.SetUVs(0,uv);cloth.SetTriangles(faces,0);
                cloth.RecalculateNormals();cloth.RecalculateBounds();cloth.UploadMeshData(true);
                return cloth;
            }
            internal Mesh Sew(int level){
                int n=level==0?5:level==1?2:1;
                var front=Ring(n,85,102,19,-36);
                var back=Ring(n,88,105,21,35);
                Cap(Print,front,new V(0,0,-36));
                Cap(Print,back,new V(0,0,35),true);
                var a=front;
                void To(int fabric,float w,float h,float r,float z){
                    var b=Ring(n,w,h,r,z);Band(fabric,a,b);a=b;
                }
                if(level<2){
                    To(Print,97,115,29,-32);
                    if(level==0){
                        To(Edge,99,117,30,-31);
                        To(Binding,100,118,31,-29);
                    }
                    To(Print,106,125,36,-17);
                    To(Print,107,126,37,-9);
                    To(Binding,106,125,36,-3);
                    To(Zip,106,125,36,3);
                    To(Binding,107,126,37,9);
                    To(Print,105,124,35,22);
                }else{
                    To(Print,107,126,37,-9);
                    To(Binding,107,126,37,9);
                }
                Band(Print,a,back);
                var badge=Ring(n,28,30,8,-39,10);
                Band(Shadow,badge,Ring(n,29,31,9,-35,10));
                Cap(Badge,badge,new V(0,10,-39));
                if(level<2){
                    // Two runs of channel webbing sewn around the front bevel.
                    // The close mesh has bar tacks and short returns. No extra
                    // renderers, bones or materials on other players' kits.
                    for(int k=-1;k<=1;k+=2){
                        float y=9+k*52;
                        var start=new V(-84,y,-37.4f);
                        var end=new V(84,y,-37.4f);
                        Strip(Web,start,end,21,3.6f,V.up);
                        if(level!=0)continue;
                        for(int j=-1;j<=1;j+=2){
                            Strip(Web,j<0?start:end,new V(j*99,y,-30),21,3.3f,V.up);
                            for(int b=0;b<2;b++){
                                var seam=new V(j*(35+43*b),y,-39.3f);
                                Strip(Binding,seam-V.up*10,seam+V.up*10,2.5f,1.1f,V.right);
                            }
                        }
                    }
                    V l=new V(-49,122,14),r=new V(49,122,14);
                    V u=new V(-34,136,14),v=new V(34,136,14);
                    Strip(Web,l,u,17,4,V.forward);
                    Strip(Web,u,v,17,4,V.forward);
                    Strip(Web,v,r,17,4,V.forward);
                    Strip(Steel,new V(49,127,0),new V(66,127,0),11,6,V.forward);
                    Strip(Web,new V(57,130,0),new V(57,126,-23),13,3,V.right);
                    Strip(Web,new V(57,126,-23),new V(57,107,-37),13,3,V.right);
                    Strip(Web,new V(57,107,-37),new V(57,80,-39),13,3,V.right);
                    if(level==0){
                        Strip(Binding,new V(57,90,-39),new V(57,81,-40),16,5,V.right);
                        for(int s=-1;s<=1;s+=2){
                            Strip(Steel,new V(57+s*7,129,1),new V(57+s*7,132,-12),2,3,V.right);
                            Strip(Edge,new V(57+s*4,104,-39),new V(57+s*4,93,-40),1,1,V.right);
                        }
                        Strip(Steel,new V(49,132,-12),new V(65,132,-12),3,3,V.forward);
                    }
                }
                var mesh=new Mesh{name="Dressing roll "+level};
                mesh.SetVertices(points);mesh.SetUVs(0,uv);mesh.SetTriangles(faces,0);
                mesh.RecalculateNormals();if(level==0)mesh.RecalculateTangents();
                mesh.RecalculateBounds();mesh.UploadMeshData(true);
                return mesh;
            }
        }
    }
}
