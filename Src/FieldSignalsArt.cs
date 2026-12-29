using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using UV=UnityEngine.Vector2;
using U=UnityEngine.Object;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal static partial class FieldSignals {
        const HideFlags Transient=HideFlags.HideAndDontSave;
        static readonly string[] labels={"","Field designator","Signal smoke","IR beacon","Light stick","","Trauma kit","","","Field terminal"};
        static readonly Mesh[,] shapes=new Mesh[10,2];
        static readonly Mesh[,] cans=new Mesh[5,2];
        static readonly Stack<Transform>[] spare=new Stack<Transform>[10];
        static Transform rack;
        static Mesh ring;
        internal static Transform Ring(Transform parent){
            if(!ring)ring=new Shape(true).Ring();
            var part=new GameObject("Smoke pull ring"){layer=parent.gameObject.layer};
            part.transform.SetParent(parent,false);
            part.AddComponent<MeshFilter>().sharedMesh=ring;
            var renderer=part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=surface;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.motionVectorGenerationMode=MotionVectorGenerationMode.Camera;
            return part.transform;
        }
        static Material surface;
        static Texture2D dye,finish;
        static bool artFailed;
        internal static GameObject Model(byte tool,Transform parent)=>Build(tool,parent,true);
        static Mesh Can(int colour,int lod){
            var mesh=cans[colour,lod];
            if(!mesh)cans[colour,lod]=mesh=new Shape(lod>0,colour).Build(Smoke);
            return mesh;
        }
        static void Band(Transform prop,int colour,int lod){
            if(prop&&prop.TryGetComponent<MeshFilter>(out var f))f.sharedMesh=Can(colour,lod);
        }
        internal static void Tint(Transform model,Person owner){
            var k=owner?.signals;
            if(k==null||!model||k.tool!=Smoke||k.tinted==model&&k.tint==k.Colour)return;
            k.tinted=model;k.tint=k.Colour;
            Band(model,k.tint,1);
        }
        static GameObject Build(byte tool,Transform parent,bool detailed){
            if(!parent||tool<1||tool==5||tool>Medic&&tool!=Handset||artFailed)return null;
            try{
                if(tool==Medic)return AirObjects.Dressing(parent).gameObject;
                if(!surface&&!Atlas())return null;
                int lod=detailed?1:0;
                var mesh=tool==Smoke?Can(1,lod):shapes[tool,lod];
                if(!mesh)mesh=shapes[tool,lod]=new Shape(detailed).Build(tool);
                var g=new GameObject(labels[tool]){layer=parent.gameObject.layer};
                g.transform.SetParent(parent,false);
                g.AddComponent<MeshFilter>().sharedMesh=mesh;
                var r=g.AddComponent<MeshRenderer>();
                r.sharedMaterial=surface;r.receiveShadows=true;
                r.shadowCastingMode=detailed?ShadowCastingMode.On:ShadowCastingMode.Off;
                r.motionVectorGenerationMode=MotionVectorGenerationMode.Camera;
                return g;
            }catch(Exception e){
                artFailed=true;
                LittleOwl.Log.LogWarning("Field equipment art unavailable: "+e.Message);
                return null;
            }
        }
        static Transform Borrow(byte tool,Transform parent){
            var pool=spare[tool];
            while(pool!=null&&pool.Count>0){
                var t=pool.Pop();if(!t)continue;
                t.SetParent(parent,false);
                t.gameObject.layer=parent.gameObject.layer;
                t.gameObject.SetActive(true);
                return t;
            }
            var item=Build(tool,parent,false);
            return item?item.transform:null;
        }
        static void Recycle(byte tool,Transform item){
            if(!item)return;
            if(!rack){
                rack=new GameObject("Ground Zero / signal kit").transform;
                rack.gameObject.SetActive(false);
            }
            item.gameObject.SetActive(false);item.SetParent(rack,false);
            (spare[tool]??(spare[tool]=new Stack<Transform>(4))).Push(item);
        }
        static void ReleaseArt(){
            if(rack)U.Destroy(rack.gameObject);rack=null;
            for(int i=1;i<5;i++)for(int j=0;j<2;j++){
                if(cans[i,j])U.Destroy(cans[i,j]);cans[i,j]=null;
            }
            for(int i=0;i<spare.Length;i++){
                spare[i]?.Clear();
                for(int j=0;j<2;j++){
                    if(shapes[i,j])U.Destroy(shapes[i,j]);
                    shapes[i,j]=null;
                }
            }
            if(ring)U.Destroy(ring);ring=null;
            if(surface)U.Destroy(surface);
            if(dye)U.Destroy(dye);if(finish)U.Destroy(finish);
            surface=null;dye=finish=null;artFailed=false;
        }

        // A shared 8 x 4 atlas. Edge grain, pressed nylon and dielectric
        // coatings share a draw with engraved instructions and rubber grips.
        const int OD=0,Gunmetal=1,Rubber=2,Tan=3,Metal=4,Steel=5,Sand=6,Lens=7,
            Amber=8,Ivory=9,Red=10,Glow=11,Black=12,Web=13,Nylon=14,Olive=15;
        const int Tile=64;
        static bool Atlas(){
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            if(!shader||!shader.isSupported)return false;
            var paint=new uint[]{
                0x62654c,0x393e39,0x232728,0xa79065,0x575a56,0x999d96,0xc1af87,0x17434c,
                0xe39c30,0xd4d5bb,0x9f3927,0x95ea5b,0x121719,0x85805c,0x525540,0x808062,
                0x62654c,0x393e39,0x232728,0x525540,0xd66b23,0x834a93,0x437d47,0xd7d6cb
            };
            const int width=Tile*8,height=Tile*4;
            var basePixels=new Color32[width*height];
            var specular=new Color32[width*height];
            var random=new System.Random(52179);
            for(int i=0;i<24;i++){
                uint shade=paint[i];
                bool glass=i==Lens||i==Black,cloth=i==Web||i==Nylon;
                byte metal=(byte)(i==Steel?213:i==Metal?167:i==Gunmetal?87:glass?62:14);
                byte gloss=(byte)(glass?238:cloth?35:i==Steel?139:i==Rubber?55:91);
                for(int y=0;y<Tile;y++)for(int x=0;x<Tile;x++){
                    int n=(i/8*Tile+y)*width+i%8*Tile+x;
                    int noise=random.Next(-6,7);
                    if(cloth)noise+=((x+y/2)%4<2?5:-5)+(y%4<2?4:-4);
                    else if(glass)noise=RoundToInt(22f*Clamp01(1-Abs(x+y*.5f-37f)*.08f));
                    else if(x%59==2&&y%7>1)noise+=7;
                    basePixels[n]=new Color32((byte)((shade>>16)+noise),(byte)(((shade>>8)&255)+noise),
                        (byte)((shade&255)+noise),255);
                    specular[n]=new Color32(metal,255,0,(byte)Clamp(gloss+noise,0,255));
                }
            }
            // Three-bit row stencils. Keep lettering inside the tile gutters
            // so bilinear filtering and the first mip levels stay clean.
            const string glyph="ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-";
            string[] bitmap={"25755","65656","34443","65556","74647","74644","34553","55755","72227","11152",
                "55655","44447","57555","57575","25552","65644","25573","65655","34216","72222","55557","55552",
                "55575","55255","55222","71247","75557","26227","61247","61216","55711","74617","34652","71122","25252","25316","00700"};
            void Stencil(int tile,string line,int bottom,int scale){
                int left=tile%8*Tile+(Tile-(line.Length*4-1)*scale)/2;
                int low=tile/8*Tile+bottom;
                for(int i=0;i<line.Length;i++){
                    int code=glyph.IndexOf(line[i]);if(code<0)continue;
                    for(int y=0;y<5*scale;y++)for(int x=0;x<3*scale;x++){
                        if(((bitmap[code][4-y/scale]-'0')&(4>>(x/scale)))==0)continue;
                        int pos=left+4*i*scale+x+(low+y)*width;
                        if(random.Next(100)>3||tile==16)basePixels[pos]=new Color32(218,210,177,255);
                    }
                }
            }
            // The glove wraps across the middle. Put the identifier above
            // the thumb and the smaller production marks below the grip.
            Stencil(16,"SG5",19,3);Stencil(16,"LOT-04",7,2);

            Stencil(18,"IR",32,4);Stencil(18,"PULSE",15,2);
            Stencil(19,"AID",24,4);
            Stencil(16,"SIGNAL",36,1);
            // A larger cut stencil for SMOKE, 8 by 12 per letter.
            byte[] mark={
                0x7e,0xff,0xc3,0xc0,0xc0,0x7e,0x7e,0x03,0x03,0xc3,0xff,0x7e,
                0xc3,0xc3,0xe7,0xe7,0xff,0xdb,0xdb,0xc3,0xc3,0xc3,0xc3,0xc3,
                0x76,0xf7,0xc3,0xc3,0xc3,0xc3,0xc3,0xc3,0xc3,0xc3,0xf7,0x76,
                0xc3,0xc3,0xc6,0xcc,0xd8,0xf0,0xf0,0xd8,0xcc,0xc6,0xc3,0xc3,
                0xff,0xff,0xc0,0xc0,0xc0,0xfc,0xfc,0xc0,0xc0,0xc0,0xff,0xff};
            // Worn enamel over zinc. Affect only the can and four colour
            // bands, keeping the shared atlas and other tools unchanged.
            for(int tile=16;tile<24;tile++){
                if(tile>16&&tile<20)continue;
                for(int y=5;y<59;y++)for(int x=5;x<59;x++){
                    int n=width*(2*Tile+y)+tile%8*Tile+x;
                    var p=basePixels[n];
                    int wear=random.Next(1000);
                    bool title=y>=45&&y<57&&x>=8&&x<56&&
                        (mark[(x-8)/10*12+56-y]&(128>>((x-8)%10)))!=0;
                    bool ink=tile==16&&(p.r>190||title||x>=10&&x<54&&
                        (y==43||y==38&&(x<17||x>46)));
                    if(ink){
                        int fade=wear<56?53:wear%17;
                        basePixels[n]=new Color32((byte)(241-fade),(byte)(229-fade),(byte)(184-fade),255);
                        specular[n]=new Color32(8,255,0,61);
                    }else if(wear<(tile==16?5:y<10||y>54?48:10)){
                        basePixels[n]=new Color32(130,129,109,255);
                        specular[n]=new Color32(169,255,0,139);
                    }else specular[n]=new Color32(21,255,0,(byte)(104+wear%36));
                }
            }
            InstrumentPaint(basePixels,specular,width);
            Texture2D Map(string label,Color32[] pixels,bool linear){
                var tex=new Texture2D(width,height,TextureFormat.RGBA32,true,linear){
                    name=label,hideFlags=Transient,filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp};
                tex.SetPixels32(pixels);tex.Apply(true,true);return tex;
            }
            dye=Map("Signal kit / paint",basePixels,false);
            finish=Map("Signal kit / finish",specular,true);
            surface=new Material(shader){name="Signal kit / instrument finish",enableInstancing=true,hideFlags=Transient};
            surface.SetTexture("_BaseMap",dye);surface.SetColor("_BaseColor",Color.white);
            surface.SetTexture("_MetallicGlossMap",finish);surface.EnableKeyword("_METALLICSPECGLOSSMAP");
            surface.SetFloat("_Smoothness",1);surface.SetFloat("_Metallic",1);
            return true;
        }

        sealed partial class Shape {
            readonly bool detail;
            readonly int band;
            readonly List<V> vertices=new List<V>(2048);
            readonly List<UV> uv=new List<UV>(2048);
            readonly List<int> triangles=new List<int>(3072);
            readonly V[] a=new V[32],b=new V[32];
            static readonly Q vertical=Q.Euler(-90,0,0),across=Q.Euler(0,90,0);
            internal Shape(bool detail,int dyeIndex=1){this.detail=detail;band=19+dyeIndex;}
            internal Mesh Build(byte tool){
                if(tool==Laser)Designator();
                else if(tool==Smoke)Grenade();
                else if(tool==Infrared)Beacon();
                else if(tool==Chem)Stick();
                else if(tool==Handset)Phone();
                else throw new ArgumentOutOfRangeException(nameof(tool));
                return Upload(labels[tool]+(detail?" / close":" / field"));
            }
            internal Mesh LensMesh(bool strobe){
                if(strobe)Round(Ivory,new V(0,50,0),11.3f,4.5f,vertical,10,16);
                else Round(Ivory,V.zero,7.93f,119,vertical,7.1f,12);
                return Upload(strobe?"IR beacon lens":"Chemical light core");
            }
            Mesh Upload(string label){
                var mesh=new Mesh{name=label,hideFlags=Transient};
                mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);
                mesh.RecalculateNormals();mesh.RecalculateBounds();mesh.UploadMeshData(true);
                return mesh;
            }
            void Vertex(V point,int tile,float x,float y){
                if(instrument)FinishVertex(point,ref tile,ref x,ref y);
                vertices.Add(point*.001f);
                uv.Add(new UV((tile%8+.083f+.834f*x)/8,(tile/8+.083f+.834f*y)/4));
            }
            void Tri(int i,int j,int k){triangles.Add(i);triangles.Add(j);triangles.Add(k);}
            void Face(V x,V y,V z,V w,int colour){
                int n=vertices.Count;
                Vertex(x,colour,0,0);Vertex(y,colour,1,0);Vertex(z,colour,1,1);Vertex(w,colour,0,1);
                Tri(n,n+1,n+2);Tri(n,n+2,n+3);
            }
            void Print(V at,V right,V up,int colour){
                if(!detail)return;
                int n=vertices.Count;
                Vertex(at-right-up,colour,0,0);Vertex(at+right-up,colour,1,0);
                Vertex(at+right+up,colour,1,1);Vertex(at-right+up,colour,0,1);
                Tri(n,n+2,n+1);Tri(n,n+3,n+2);
            }
            void Cap(V[] ring,int n,int colour,bool reverse){
                int start=vertices.Count;
                for(int i=0;i<n;i++){
                    float t=2*PI*i/n;
                    Vertex(ring[i],colour,.5f+.48f*Cos(t),.5f+.48f*Sin(t));
                }
                for(int i=2;i<n;i++){
                    if(reverse)Tri(start,start+i,start+i-1);else Tri(start,start+i-1,start+i);
                }
            }
            void Wrap(V[] x,V[] y,int n,int colour){
                int j=n-1;
                for(int i=0;i<n;j=i++)Face(x[j],x[i],y[i],y[j],colour);
            }
            // Shape dimensions are millimetres. Corners and a narrow rim
            // catch grazing sunlight even when the instrument fills the view.
            void Shell(int colour,V center,V size,float bevel=0,Q rotation=default){
                if(rotation.Equals(default(Q)))rotation=Q.identity;
                V half=size*.5f;
                float r=Min(bevel,Min(half.x,half.y)*.79f);
                int n=r>0?8:4;
                float lip=detail?Min(r*.27f,half.z*.27f):0;
                void Ring(V[] points,float z,float inset){
                    float x=half.x-inset,y=half.y-inset;
                    float c=Max(0,r-inset);
                    if(n==4){
                        points[0]=new V(x,y,z);points[1]=new V(-x,y,z);
                        points[2]=new V(-x,-y,z);points[3]=new V(x,-y,z);
                    }else{
                        points[0]=new V(x,y-c,z);points[1]=new V(x-c,y,z);
                        points[2]=new V(-x+c,y,z);points[3]=new V(-x,y-c,z);
                        points[4]=new V(-x,-y+c,z);points[5]=new V(-x+c,-y,z);
                        points[6]=new V(x-c,-y,z);points[7]=new V(x,-y+c,z);
                    }
                    for(int i=0;i<n;i++)points[i]=center+rotation*points[i];
                }
                Ring(a,-half.z,lip);Cap(a,n,colour,true);
                if(lip>0){
                    Ring(b,-half.z+lip,0);Wrap(a,b,n,colour);
                    Ring(a,half.z-lip,0);Wrap(b,a,n,colour);
                }
                Ring(b,half.z,lip);Wrap(a,b,n,colour);Cap(b,n,colour,false);
            }
            void Round(int colour,V at,float radius,float length,Q rotation=default,float tip=-1,int count=0){
                if(rotation.Equals(default(Q)))rotation=Q.identity;
                if(tip<0)tip=radius;
                int n=count!=0?count:detail?radius>12?24:radius>4?16:8:8;
                for(int i=0;i<n;i++){
                    float t=2*PI*i/n;
                    V radial=rotation*new V(Cos(t),Sin(t),0);
                    V dz=rotation*V.forward*(length*.5f);
                    a[i]=at+radial*radius-dz;b[i]=at+radial*tip+dz;
                }
                Cap(a,n,colour,true);Wrap(a,b,n,colour);Cap(b,n,colour,false);
            }
            void Rod(int colour,V start,V end,float thickness){
                V d=end-start;
                Round(colour,(start+end)*.5f,thickness,d.magnitude,Q.LookRotation(d),-1,6);
            }
            void Loop(int colour,V at,float radius,float thickness,Q orientation){
                V p=at+orientation*(V.right*radius);
                int steps=detail?18:7;
                for(int i=1;i<=steps;i++){
                    float t=2*PI*i/steps;
                    V next=at+orientation*new V(Cos(t)*radius,Sin(t)*radius,0);
                    Rod(colour,p,next,thickness);p=next;
                }
            }
        }
    }
}
