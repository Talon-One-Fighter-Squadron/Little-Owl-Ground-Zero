using System.Collections.Generic;
using UnityEngine;
using U=UnityEngine.Object;
using V=UnityEngine.Vector3;
using UV=UnityEngine.Vector2;
using static UnityEngine.Mathf;

namespace AH16N {
    // The stock crew mesh has no finger chains. These closed-grip poses
    // stay registered to the handles while the arm IK follows each cuff.
    internal static class JavelinHands {
        static Mesh right,left,rightLow,leftLow;
        static Material fabric;
        static Texture2D swatches;
        internal static Mesh FieldHand(bool support,bool low){
            var mesh=new Pose(support,low).Build(false);
            var uv=mesh.uv;
            for(int i=0;i<uv.Length;i++)
                uv[i]=new UV((640f+uv[i].x*256f)/1024f,(1568f+uv[i].y*64f)/2048f);
            mesh.uv=uv;
            return mesh;
        }
        // One local support hand. Use an ordinary mesh like the other glove.
        // Precompute the arcs and their normals once. During an active gesture
        // only, interpolate between neighboring poses without any allocations.
        internal sealed class WindowHand {
            const int steps=4;
            readonly V[][] points=new V[steps+1][],normals=new V[steps+1][];
            readonly V[] p,n;
            readonly Mesh mesh;
            readonly V[] verticalPoints,verticalNormals,pouchPoints,pouchNormals;
            float last,lastSupport;
            bool lastPouch,lastPhone;
            readonly bool isLeft;
            V[] phonePoints,phoneNormals,opticPoints,opticNormals;
            bool onOptic;
            internal WindowHand(MeshFilter filter,bool foregrip=false,bool left=true){
                isLeft=left;
                Bounds bounds=default;
                for(int i=0;i<=steps;i++){
                    var sample=new Pose(left,false,i/(float)steps).Build(false);
                    points[i]=sample.vertices;normals[i]=sample.normals;
                    if(i==0){mesh=sample;filter.sharedMesh=mesh;bounds=mesh.bounds;}
                    else{bounds.Encapsulate(sample.bounds);U.Destroy(sample);}
                }
                if(foregrip){
                    // Cached contact poses for the local vertical grip and IFAK.
                    // The open hand, magazine and launcher retain their own curl.
                    var contact=new Pose(true,false,0,true).Build(false);
                    verticalPoints=contact.vertices;verticalNormals=contact.normals;
                    bounds.Encapsulate(contact.bounds);U.Destroy(contact);
                    contact=new Pose(true,false,pouchGrip:true).Build(false);
                    pouchPoints=contact.vertices;pouchNormals=contact.normals;
                    bounds.Encapsulate(contact.bounds);U.Destroy(contact);
                }
                mesh.name=!left?"Field firing hand":foregrip?"Field support hand":"Ibis support hand";mesh.MarkDynamic();mesh.bounds=bounds;
                p=new V[mesh.vertexCount];n=new V[p.Length];
            }
            internal void Flex(float weight)=>Flex(weight,0);
            internal void Flex(float weight,float support)=>Flex(weight,support,false);
            internal void Pouch(float hold)=>Flex(0,hold,true);
            internal void Optic(){
                if(onOptic)return;
                if(opticPoints==null){
                    var pose=new Pose(isLeft,false,opticGrip:true).Build(false);
                    opticPoints=pose.vertices;opticNormals=pose.normals;
                    var bounds=mesh.bounds;bounds.Encapsulate(pose.bounds);mesh.bounds=bounds;
                    U.Destroy(pose);
                }
                onOptic=true;
                mesh.SetVertices(opticPoints);mesh.SetNormals(opticNormals);
            }
            internal void Phone(float open,float contact){
                if(phonePoints==null){
                    var pose=new Pose(isLeft,false,phoneGrip:true).Build(false);
                    phonePoints=pose.vertices;phoneNormals=pose.normals;
                    var bounds=mesh.bounds;bounds.Encapsulate(pose.bounds);mesh.bounds=bounds;
                    U.Destroy(pose);
                }
                Flex(open,contact,false,true);
            }
            void Flex(float weight,float support,bool pouch,bool handset=false){
                weight=Clamp01(weight);
                support=!handset&&verticalPoints==null?0:Clamp01(support);
                if(!onOptic&&handset==lastPhone&&pouch==lastPouch&&support==lastSupport&&(weight==last||weight>0&&weight<1&&Abs(last-weight)<.001f))return;
                onOptic=false;last=weight;lastSupport=support;lastPouch=pouch;lastPhone=handset;
                var grip=handset?phonePoints:pouch?pouchPoints:verticalPoints;
                var surface=handset?phoneNormals:pouch?pouchNormals:verticalNormals;
                if(support==1){
                    mesh.SetVertices(grip);mesh.SetNormals(surface);return;
                }
                float u=weight*steps;
                int k=Min(steps-1,(int)u);
                var a=points[k];var b=points[k+1];var c=normals[k];var d=normals[k+1];
                u-=k;
                for(int i=0;i<p.Length;i++){
                    p[i]=V.LerpUnclamped(a[i],b[i],u);
                    n[i]=V.LerpUnclamped(c[i],d[i],u);
                    if(support>0){
                        p[i]=V.LerpUnclamped(p[i],grip[i],support);
                        n[i]=V.LerpUnclamped(n[i],surface[i],support);
                    }
                }
                mesh.SetVertices(p);mesh.SetNormals(n);
            }
            internal void Release(){if(mesh)U.Destroy(mesh);}
        }
        static V Grip(bool support)=>support?JavelinArt.SupportHand:JavelinArt.FiringHand;
        internal static V Wrist(bool support)=>Grip(support)+new V(support?-.032f:.032f,-.010f,-.061f);
        internal static Transform Create(Transform tube,bool support){
            if(!tube)return null;
            if(!fabric){
                var shader=Shader.Find("Universal Render Pipeline/Lit");
                if(!shader)return null;
                MakeFabric(shader);
                right=new Pose(false,false).Build(); left=new Pose(true,false).Build();
                rightLow=new Pose(false,true).Build(); leftLow=new Pose(true,true).Build();
            }
            var go=new GameObject(support?"Support grip":"Firing grip"){layer=tube.gameObject.layer};
            go.transform.SetParent(tube,false);
            var group=go.AddComponent<LODGroup>();
            LOD Level(Mesh mesh,float size){
                var part=new GameObject(mesh.name){layer=go.layer};
                part.transform.SetParent(go.transform,false);
                part.transform.localPosition=Grip(support);
                part.AddComponent<MeshFilter>().sharedMesh=mesh;
                var draw=part.AddComponent<MeshRenderer>();
                draw.sharedMaterial=fabric;
                draw.allowOcclusionWhenDynamic=false;
                return new LOD(size,new Renderer[]{draw});
            }
            group.SetLODs(new[]{Level(support?left:right,.016f),Level(support?leftLow:rightLow,.0004f)});
            group.RecalculateBounds();
            return go.transform;
        }
        internal static void Release(){
            if(right)U.Destroy(right);
            if(left)U.Destroy(left);
            if(rightLow)U.Destroy(rightLow);
            if(leftLow)U.Destroy(leftLow);
            if(fabric)U.Destroy(fabric);
            if(swatches)U.Destroy(swatches);
            right=left=rightLow=leftLow=null;
            fabric=null;swatches=null;
        }
        enum Cloth { Hide,Binding,Pad,Seam }
        static void MakeFabric(Shader shader){
            // Worn charcoal leather, dark stretch panels, woven knuckle pads.
            int[] rgb={0x34342e,0x252624,0x383a37,0x40413b};
            var pixels=new Color32[256*64];
            uint seed=19217;
            for(int i=0;i<pixels.Length;i++){
                int x=i%256,y=i/256,k=x/64,col=rgb[k];
                seed=unchecked(seed*1664525u+1013904223u);
                int grain=(int)(seed>>28)-8;
                if(k==2)grain+=((x+y*2)&3)*7-10;
                pixels[i]=new Color32((byte)((col>>16)+grain),(byte)(((col>>8)&255)+grain),
                    (byte)((col&255)+grain),255);
            }
            swatches=new Texture2D(256,64,TextureFormat.RGBA32,true,false){
                name="Owl gloves",hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Trilinear,
                wrapMode=TextureWrapMode.Clamp,anisoLevel=2};
            swatches.SetPixels32(pixels);swatches.Apply(true,true);
            fabric=new Material(shader){name="Owl glove leather",hideFlags=HideFlags.HideAndDontSave};
            fabric.SetTexture("_BaseMap",swatches);
            fabric.SetColor("_BaseColor",Color.white);
            fabric.SetFloat("_Metallic",0);
            fabric.SetFloat("_Smoothness",.22f);
        }
        readonly struct Ring {
            internal readonly V p;
            internal readonly float width,height;
            internal Ring(float x,float y,float z,float w,float h=0){
                p=new V(x,y,z);width=w;height=h>0?h:w;
            }
        }
        sealed class Pose {
            readonly List<V> points=new List<V>(960);
            readonly List<UV> uv=new List<UV>(960);
            readonly List<int> indices=new List<int>(5400);
            readonly bool left,low,vertical,pouch,handset,optic;
            readonly float opening;
            internal Pose(bool support,bool distant,float open=0,bool verticalGrip=false,bool pouchGrip=false,bool phoneGrip=false,bool opticGrip=false){
                left=support;low=distant;opening=open;vertical=verticalGrip;pouch=pouchGrip;handset=phoneGrip;optic=opticGrip;
            }
            // Unroll each link along an arc with constant link length. The
            // index leads and the little finger stays slightly more curled.
            void Extend(Ring[] path,int digit){
                bool thumb=digit==4;
                float u=Clamp01(opening*(thumb?1.18f:1.09f-digit*.063f));
                var prev=path[0].p;
                for(int i=1;i<path.Length;i++){
                    var r=path[i];
                    V d=r.p-prev;prev=r.p;
                    float target=thumb?(-67+Min(i,6)*8):(-2.5f-digit*1.8f-Max(0,i-3)*2.3f);
                    float angle=LerpAngle(Atan2(d.x,d.z)*Rad2Deg,target,u)*Deg2Rad;
                    float length=Sqrt(d.x*d.x+d.z*d.z);
                    V p=path[i-1].p+new V(Sin(angle)*length,d.y,Cos(angle)*length);
                    p.y+=u*(thumb?1.45f:(1.35f-digit)*.39f);
                    path[i]=new Ring(p.x,p.y,p.z,r.width,r.height);
                }
            }
            void Face(int a,int b,int c){
                indices.Add(a);indices.Add(left?c:b);indices.Add(left?b:c);
            }
            // A continuous section sweeps from the back of each knuckle
            // around the handle. Shared ring vertices keep the folds soft.
            void Sweep(Cloth k,int n,params Ring[] path){
                int first=points.Count;
                for(int i=0;i<path.Length;i++){
                    Ring ring=path[i];
                    V t=path[Min(i+1,path.Length-1)].p-path[Max(i-1,0)].p;
                    V normal=new V(t.z,0,-t.x).normalized;
                    int start=points.Count;
                    for(int j=0;j<n;j++){
                        float a=2*PI*j/n;
                        V p=ring.p+normal*(Cos(a)*ring.width)+V.up*(Sin(a)*ring.height);
                        points.Add(new V(left?-p.x:p.x,p.y,p.z)*.001f);
                        uv.Add(new UV(((int)k*64+6+52*i/(path.Length-1f))/256f,(32+25*Sin(a))/64f));
                        if(i==0)continue;
                        int b=start+j,c=start+(j+1)%n;
                        Face(b-n,c-n,c);Face(b-n,c,b);
                    }
                }
                int last=points.Count-n;
                for(int j=1;j<n-1;j++){
                    Face(first,first+j+1,first+j);Face(last,last+j,last+j+1);
                }
            }
            void Palm(){
                int n=low?8:14;
                Sweep(Cloth.Hide,n,
                    new Ring(32,-10,-78,24,29),new Ring(32,-10,-61,26,32),
                    new Ring(30,-9,-44,26,39),new Ring(31,-6,-30,22,44),
                    new Ring(vertical?32:35,-5,-16,15,45),new Ring(vertical?32:37,-5,0,14,44),
                    new Ring(vertical?31:37,-5,10,12,39),new Ring(vertical?30:36,-6,15,8,31));
                if(low)return;
                Sweep(Cloth.Binding,12,
                    new Ring(32,-10,-84,24,30),new Ring(32,-10,-82,28,34),
                    new Ring(32,-10,-65,28,35),new Ring(32,-10,-62,26,32));
                Sweep(Cloth.Seam,12,new Ring(32,-10,-68,28.6f,35.4f),new Ring(32,-10,-66,28.6f,35.4f));
                Sweep(Cloth.Binding,10,new Ring(52,-8,-58,4,16),new Ring(52,-7,-49,6,28),
                    new Ring(49,-6,-30,6,34),new Ring(vertical?44:48,-6,-13,5,32),new Ring(vertical?42:47,-6,-6,4,23));
                Sweep(Cloth.Pad,12,new Ring(55,-7,-53,3,16),new Ring(54,-6,-48,5,25),
                    new Ring(52,-6,-30,5,30),new Ring(vertical?46:50,-6,-16,4,27),new Ring(vertical?44:49,-6,-10,3,18));
            }
            void Articulate(int digit,int n,params Ring[] path){
                if(opening>0)Extend(path,digit);
                Sweep(Cloth.Hide,n,path);
            }
            // Glove-space sections in mm. The pad of each finger touches
            // the waisted front of the grip. The last two close lower and
            // more tightly, clear of the thumb and upper clamp.
            void Wrap(int digit){
                float y=28-digit*20.6f;
                float w=digit==3?9:10.2f;
                float z=digit==0?29.7f:digit==1?32.4f:digit==2?32.1f:30;
                float end=digit==3?22:digit==0?26:27;
                float drop=digit==0?1.8f:digit==3?4.6f:3;
                Articulate(digit,9,
                    new Ring(34,y,-10,11),new Ring(34,y,1,12,11),
                    new Ring(32,y,10,11,w),new Ring(28,y,z-12,10.5f,w),
                    new Ring(22,y-1,z-5,10.5f,w),new Ring(14,y-1,z-1,10,w),
                    new Ring(5,y-2,z,10,w-.3f),new Ring(-6,y-2,z,10,w),
                    new Ring(-16,y-drop,z-2,10,w),new Ring(-23,y-drop,z-8,9.5f,w-.5f),
                    new Ring(-end,y-drop,z-17,9,w-1),new Ring(-end,y-drop,z-22,6,6),
                    new Ring(-end,y-drop,z-24,3));
                Sweep(Cloth.Binding,8,new Ring(44,y,-5,3,6),new Ring(44,y,1,5,9),
                    new Ring(41,y,10,5,9),new Ring(38,y,15,3,6));
                Sweep(Cloth.Pad,8,new Ring(47,y,-3,2,5),new Ring(47,y,2,3,7),
                    new Ring(44,y,9,3,7),new Ring(41,y,14,2,4));
            }
            void Finger(int digit){
                if(vertical){Wrap(digit);return;}
                float y=27-digit*21;
                float w=digit==3?9.1f:10.4f;
                float rise=digit==0?11:digit==1?2:0;
                float z=32-y*.105f+rise;
                float end=digit==3?19:digit==0?25:31;
                if(low){
                    Sweep(Cloth.Hide,5,new Ring(36,y,0,11),new Ring(32,y,z-11,11),
                        new Ring(18,y,z,w),new Ring(-17,y,z,w),new Ring(-end,y,z-13,8));
                    return;
                }
                // Both palms support the shoulders of the rangefinder.
                // Index pads land on the near row of keys. The longer
                // middle finger reaches the guarded range and zoom keys.
                if(optic){
                    float pad=digit==0?42:digit==1?(left?44:43):digit==2?27:12;
                    float top=digit<2?44:digit==2?48:49;
                    float shift=digit==0?15:digit==1?13:digit==2?8:5;
                    Articulate(digit,9,
                        new Ring(36,y,-8,10),new Ring(37,y,3,12,11),
                        new Ring(36,y,11,12,10.8f),new Ring(34,y+1,19,11,w),
                        new Ring(30,y+3,top-14,11,w),new Ring(24,y+shift*.4f,top-6,11,w),
                        new Ring(15,y+shift*.6f,top-2,10.5f,w),new Ring(4,y+shift*.8f,top+2,10.5f,w),
                        new Ring(-pad*.26f,y+shift*.9f,top+3,10,w),new Ring(-pad*.61f,y+shift,top+2,10,w-.4f),
                        new Ring(-pad+4,y+shift,top,9,w-1),new Ring(-pad,y+shift,top-1,6.5f,6),
                        new Ring(-pad-3,y+shift,top-2,3));
                }
                // Side grip. Curl around the 17 mm case, then flatten the
                // fingertips against its back. Both palms mirror this path.
                else if(handset){
                    float reach=digit==3?21:digit==0?32:39;
                    y=26-digit*17.4f;
                    w=digit==3?8.3f:9.2f;
                    Articulate(digit,9,
                        new Ring(36,y,-8,10),new Ring(37,y,1,12,11),
                        new Ring(35,y,8,11,w),new Ring(31,y,15,11,w),
                        new Ring(24,y,20,10,w),new Ring(16,y,22,10,w),
                        new Ring(7,y,22,10,w),new Ring(-3,y,21,10,w),
                        new Ring(-reach*.4f,y-1,20,9.5f,w),new Ring(-reach*.72f,y-1,19,9,w-.5f),
                        new Ring(-reach,y-2,18,8,w-1),new Ring(-reach-4,y-2,18,6,6),
                        new Ring(-reach-6,y-2,18,3));
                }
                // Mirrored about the grip 94 mm left of the pouch centre.
                // Bend around the 107 mm side, flatten the pads on the +35 mm
                // back and stagger their reach. Keep the shared knuckle mesh.
                else if(pouch){
                    float tip=digit==3?18:digit==0?25:digit==1?32:29;
                    float lean=4-digit*2;
                    Articulate(digit,9,
                        new Ring(36,y,-8,10),new Ring(37,y,3,12,11),
                        new Ring(36,y,11,12,10.8f),new Ring(32,y,20,11,w),
                        new Ring(27,y,29,11,w),new Ring(20,y,36,11,w),
                        new Ring(12,y,42,10,w),new Ring(3,y+lean*.3f,46,10.6f,w),
                        new Ring(-tip*.32f,y+lean*.6f,46,10,w),new Ring(-tip*.65f,y+lean*.8f,45,9.5f,w-.5f),
                        new Ring(-tip,y+lean,44.5f,9,w-1),new Ring(-tip-4,y+lean,44,6,6),
                        new Ring(-tip-6,y+lean,44,3));
                }else Articulate(digit,9,
                    new Ring(36,y,-8,10),new Ring(37,y,3,12,11),
                    new Ring(36,y,11,12,10.8f),new Ring(33,y+1,z-14,10.7f,w),
                    new Ring(29,y+1,z-6,11,w),new Ring(21,y,z-1,11,w),
                    new Ring(11,y,z,10,w-.4f),new Ring(-2,y,z,10.8f,w),
                    new Ring(-14,y,z-1,10,w),new Ring(-end*.86f,y,z-7,9.5f,w-.5f),
                    new Ring(-end,y-1,z-13,9,w-1),new Ring(-end,y-1,z-17,6,6),
                    new Ring(-end,y-1,z-19,3));
                Sweep(Cloth.Binding,8,new Ring(46,y,-2,3,6),new Ring(46,y,5,5,9),
                    new Ring(45,y,12,5,9),new Ring(42,y,18,3,6));
                Sweep(Cloth.Pad,8,new Ring(49,y,0,2,5),new Ring(49,y,6,3,7),
                    new Ring(48,y,11,3,7),new Ring(45,y,16,2,4));
            }
            internal Mesh Build(bool freeze=true){
                Palm();
                for(int i=0;i<4;i++)Finger(i);
                // Thumb indexes forward on the near side of the handguard.
                // Match the topology of the opposed thumb during the exchange.
                if(optic)Articulate(4,10,
                    new Ring(32,-7,-45,16,21),new Ring(23,-1,-50,17,20),
                    new Ring(12,4,-54,16,17),new Ring(-1,10,-57,14,15),
                    new Ring(-13,14,-59,13,13),new Ring(-24,16,-60,12,12),
                    new Ring(-31,16,-59,10,11),new Ring(-36,16,-58,8,8),
                    new Ring(-39,16,-58,4));
                else if(handset)Articulate(4,10,
                    new Ring(31,-11,-48,16,22),new Ring(22,-10,-40,16,20),
                    new Ring(16,-9,-33,14,16),new Ring(8,-6,-27,13,14),
                    new Ring(3,-3,-24,12,13),new Ring(-3,-1,-23,11,12),
                    new Ring(-9,1,-21,10,10),new Ring(-13,2,-20,8,8),
                    new Ring(-16,3,-19,4));
                else if(pouch)Articulate(4,10,
                    new Ring(33,-2,-48,17,23),new Ring(20,7,-50,18,21),
                    new Ring(6,17,-53,16,18),new Ring(-8,26,-53,14,15),
                    new Ring(-20,33,-52,13,13),new Ring(-30,38,-52,12,12),
                    new Ring(-40,42,-51,11,11),new Ring(-46,43,-50,8,8),
                    new Ring(-49,43,-50,4));
                else if(vertical)Articulate(4,10,new Ring(31,6,-51,17,22),
                    new Ring(35,22,-40,18,21),new Ring(39,38,-30,16,18),
                    new Ring(44,51,-18,14,15),new Ring(46,61,-7,12,12),
                    new Ring(45,68,6,12,13),new Ring(42,73,18,11,11),
                    new Ring(39,74,25,8,8),new Ring(35,73,29,4));
                else Articulate(4,low?5:10,new Ring(27,-3,-48,16,24),
                    new Ring(12,6,-42,17,20),new Ring(-4,10,-37,16,17),
                    new Ring(-21,13,-32,13,14),new Ring(-31,15,-21,13,13),
                    new Ring(-34,16,-6,11,12),new Ring(-34,15,3,10),
                    new Ring(-33,14,8,6),new Ring(-33,14,10,3));
                var mesh=new Mesh{name=low?"Glove profile":"Glove detail",hideFlags=HideFlags.HideAndDontSave};
                mesh.SetVertices(points);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0);
                mesh.RecalculateNormals();mesh.RecalculateBounds();if(freeze)mesh.UploadMeshData(true);
                return mesh;
            }
        }
    }
}
