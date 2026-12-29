using UnityEngine;
using UnityEngine.Rendering;
using System;
using System.Collections.Generic;
using V=UnityEngine.Vector3;
using Obj=UnityEngine.Object;

namespace AH16N.Airborne {
    // Each production vehicle has its own closed hull, with the doors welded
    // into the same material. The cut is made once on first use. The original
    // asset, native LOD list, material, parts, physics and colliders stay intact.
    // Only a boarding vehicle temporarily uses the split draw mesh.
    internal sealed partial class HatchSkin {
        static readonly Dictionary<Mesh,HatchSkin> shared=new Dictionary<Mesh,HatchSkin>(10);
        internal Mesh body,leaf,second;
        internal V leafCenter,secondCenter;
        internal float lining,recess;
        internal readonly Mesh source;
        readonly MotorLayout bay;
        internal bool ready,failed;
        bool retired;
        float[] data;
        ushort[] indices;
        int stride;
        VertexAttributeDescriptor[] fields;
        HatchSkin(Mesh src,MotorLayout b){source=src;bay=b;}
        internal static HatchSkin Acquire(Mesh source,MotorLayout bay){
            if(shared.TryGetValue(source,out var h))return h;
            shared[source]=h=new HatchSkin(source,bay);
            h.Begin();return h;
        }
        internal static void Clear(){
            foreach(var h in shared.Values){
                h.retired=true;
                h.Release();
            }
            shared.Clear();
        }
        void Release(){
            if(body)Obj.Destroy(body);
            if(leaf)Obj.Destroy(leaf);
            if(second)Obj.Destroy(second);
            data=null;indices=null;
        }
        void Fail(string message){
            if(failed||retired)return;
            failed=true;Release();
            Debug.LogWarning("[Little Owl] Passenger door unavailable on "+bay.hull+". "+message);
        }
        void Begin(){
            try{
                if(!SystemInfo.supportsAsyncGPUReadback||source.vertexBufferCount!=1||
                    source.indexFormat!=IndexFormat.UInt16||source.subMeshCount!=1||
                    source.GetTopology(0)!=MeshTopology.Triangles||source.GetBaseVertex(0)!=0||
                    source.GetVertexAttributeOffset(VertexAttribute.Position)!=0||
                    source.GetVertexAttributeDimension(VertexAttribute.Position)!=3||
                    source.vertexCount<100||source.vertexCount>24000){Fail("Unsupported hull.");return;}
                fields=source.GetVertexAttributes();
                foreach(var f in fields)if(f.format!=VertexAttributeFormat.Float32||f.stream!=0){Fail("Changed vertex layout.");return;}
                stride=source.GetVertexBufferStride(0)/4;
                var vb=source.GetVertexBuffer(0);
                try{AsyncGPUReadback.Request(vb,r=>{
                    try{
                        if(retired||failed)return;
                        if(r.hasError||!source)Fail("Vertex readback.");
                        else{data=r.GetData<float>().ToArray();Finish();}
                    }catch(Exception e){Fail(e.Message);}finally{vb.Dispose();}
                });}catch{vb.Dispose();throw;}
                var ib=source.GetIndexBuffer();
                try{AsyncGPUReadback.Request(ib,r=>{
                    try{
                        if(retired||failed)return;
                        if(r.hasError||!source)Fail("Index readback.");
                        else{indices=r.GetData<ushort>().ToArray();Finish();}
                    }catch(Exception e){Fail(e.Message);}finally{ib.Dispose();}
                });}catch{ib.Dispose();throw;}
            }catch(Exception ex){Fail(ex.Message);}
        }
        void Finish(){
            if(indices==null||data==null||retired||failed)return;
            int start=(int)source.GetIndexStart(0),length=(int)source.GetIndexCount(0);
            if(data.Length<source.vertexCount*stride||length%3!=0||indices.Length<start+length){Fail("Hull sizing.");return;}
            var cut=new Opening(this);
            for(int j=start;j<start+length;j+=3)cut.Add(indices[j],indices[j+1],indices[j+2]);
            if(bay.SpareDoor)cut.Recess();
            if(cut.leaf.Count<3||cut.shell.Count<length/2||bay.split&&cut.second.Count<3){Fail("Door did not fit.");return;}
            cut.Dress();
            body=cut.Build(cut.shell,true,out _);
            leaf=cut.Build(cut.leaf,false,out leafCenter);
            if(bay.split)second=cut.Build(cut.second,false,out secondCenter);
            data=null;indices=null;
            ready=true;
        }
        sealed partial class Opening {
            internal readonly List<int> shell,leaf=new List<int>(128),second=new List<int>(128);
            readonly HatchSkin h;
            readonly MotorLayout b;
            readonly int stride;
            readonly V[] basis;
            // A clipped triangle in a rectangular opening has at most nine corners.
            readonly int[] a=new int[14],d=new int[14],e=new int[14];
            int count;
            float[] values;
            internal Opening(HatchSkin src){
                h=src;b=src.bay;stride=h.stride;
                count=h.source.vertexCount;
                values=new float[(count+384)*stride];
                Array.Copy(h.data,values,count*stride);
                basis=new V[count+4096];
                shell=new List<int>(h.indices.Length+600);
                for(int k=0;k<count;k++){
                    int i=k*stride;
                    basis[k]=b.Section(new V(values[i],values[i+1],values[i+2]));
                }
            }
            int Reserve(){
                if(count>=basis.Length)throw new InvalidOperationException("Excessive door complexity.");
                int n=count++;
                if(count*stride>values.Length)Array.Resize(ref values,values.Length+stride*512);
                return n;
            }
            int Cut(int x,int y,float t){
                if(t<.000005f)return x;
                if(t>.999995f)return y;
                int n=Reserve();
                basis[n]=V.LerpUnclamped(basis[x],basis[y],t);
                int dst=n*stride,l=x*stride,r=y*stride;
                for(int i=0;i<stride;i++)values[dst+i]=Mathf.LerpUnclamped(values[l+i],values[r+i],t);
                return n;
            }
            float Distance(int index,int plane){
                var v=basis[index];
                switch(plane){
                    case 0:return b.span*.5f+v.x;
                    case 1:return b.span*.5f-v.x;
                    case 2:return v.y;
                    case 3:return b.high-v.y;
                    case 4:return (b.Side?.44f:.56f)-v.z;
                    case 5:return v.z+.32f;
                    case 7:return v.z-.064f;
                    case 8:return 1.313f-v.z;
                    case 9:return v.y-.003f;
                    case 10:return .552f-v.y;
                    case 11:return v.x+.914f;
                    case 12:return .914f-v.x;
                    default:return v.x;
                }
            }
            void Faces(List<int> dst,int[] p,int n){
                if(n<3)return;
                for(int j=2;j<n;j++){
                    if(p[0]==p[j-1]||p[0]==p[j]||p[j-1]==p[j])continue;
                    dst.Add(p[0]);dst.Add(p[j-1]);dst.Add(p[j]);
                }
            }
            int Trim(int n,int plane,List<int> outboard){
                int ins=0,outs=0;
                int last=a[n-1];
                float dist=Distance(last,plane);
                for(int j=0;j<n;j++){
                    int next=a[j];
                    float dx=Distance(next,plane);
                    if((dx<0)!=(dist<0)){
                        int v=Cut(last,next,dist/(dist-dx));
                        d[ins++]=v;e[outs++]=v;
                    }
                    if(dx>=0)d[ins++]=next;else e[outs++]=next;
                    last=next;dist=dx;
                }
                Faces(outboard,e,outs);
                Array.Copy(d,a,ins);return ins;
            }
            static bool Spare(V v){
                float x=v.x+.402f,y=v.y-.649f;
                return v.z<.019f&&x*x+y*y<.592f*.592f;
            }
            static bool Can(V v)=>v.z<.019f&&v.x>.373f&&v.x<.796f&&v.y>.441f&&v.y<1.39f;
            internal void Add(int x,int y,int z){
                // LCV45 carries a full spare and tool case outside the rear door.
                // Keep these islands intact even where they overhang the seam.
                if(b.SpareDoor&&(Spare(basis[x])&&Spare(basis[y])&&Spare(basis[z])||
                    Can(basis[x])&&Can(basis[y])&&Can(basis[z]))){
                    leaf.Add(x);leaf.Add(y);leaf.Add(z);return;
                }
                for(int p=4;p<10;p++){
                    int plane=p%6;
                    if(Distance(x,plane)<0&&Distance(y,plane)<0&&Distance(z,plane)<0){
                        shell.Add(x);shell.Add(y);shell.Add(z);return;
                    }
                }
                a[0]=x;a[1]=y;a[2]=z;
                int n=3;
                for(int p=0;p<6&&n>2;p++)n=Trim(n,p,shell);
                if(n<3)return;
                // Some armored versions have a second sheet behind the door.
                // Clear it from the opening without hinging that sheet outward.
                float layer=0;for(int i=0;i<n;i++)layer+=basis[a[i]].z;
                if(layer>.134f*n)return;
                if(b.split)n=Trim(n,6,second);
                Faces(leaf,a,n);
            }
            // The LCV's load floor is part of the body mesh. Remove its
            // interior section inside the new recessed footwell, preserving
            // the exterior flanks, rear bumper, roof and hinged door.
            internal void Recess(){
                var keep=new List<int>(shell.Count+192);
                for(int j=0;j<shell.Count;j+=3){
                    int x=shell[j],y=shell[j+1],z=shell[j+2];
                    bool outside=false;
                    for(int p=7;p<=12;p++){
                        if(Distance(x,p)>=0||Distance(y,p)>=0||Distance(z,p)>=0)continue;
                        outside=true;break;
                    }
                    if(outside){keep.Add(x);keep.Add(y);keep.Add(z);continue;}
                    a[0]=x;a[1]=y;a[2]=z;
                    int n=3;
                    for(int p=7;p<=12&&n>2;p++)n=Trim(n,p,keep);
                }
                shell.Clear();shell.AddRange(keep);
            }
            internal Mesh Build(List<int> ids,bool primary,out V center){
                int n=count;center=V.zero;
                float[] raw=values;
                if(!primary){
                    var table=new int[count];n=0;
                    raw=new float[ids.Count*stride];
                    for(int i=0;i<ids.Count;i++){
                        int v=ids[i];
                        if(table[v]==0){Array.Copy(values,v*stride,raw,n*stride,stride);table[v]=++n;}
                        ids[i]=table[v]-1;
                    }
                    // A cab or back door can be four metres away from
                    // the hull's pivot. Keep the moving renderer and its
                    // culling bounds centred on the visible leaf itself.
                    V lo=V.positiveInfinity,hi=V.negativeInfinity;
                    for(int k=0;k<n*stride;k+=stride){
                        V point=new V(raw[k],raw[k+1],raw[k+2]);
                        lo=V.Min(lo,point);hi=V.Max(hi,point);
                    }
                    center=(lo+hi)*.5f;
                    for(int k=0;k<n*stride;k+=stride){
                        raw[k]-=center.x;raw[k+1]-=center.y;raw[k+2]-=center.z;
                    }
                }
                var part=new Mesh{name=primary?"Owl passenger opening":"Owl hinged door",hideFlags=HideFlags.HideAndDontSave};
                try{
                    part.SetVertexBufferParams(n,h.fields);
                    part.SetVertexBufferData(raw,0,0,n*stride,0,MeshUpdateFlags.DontRecalculateBounds);
                    part.SetIndices(ids,MeshTopology.Triangles,0,true);
                    if(primary)part.bounds=h.source.bounds;
                    else part.RecalculateBounds();
                    part.UploadMeshData(true);
                    return part;
                }catch{Obj.Destroy(part);throw;}
            }
        }
    }
}
