using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace AH16N.Airborne {
    // One set of read-only meshes for the entire mission. The normal Unity
    // culling group handles the camera, optics, reflection and shadow passes.
    internal static partial class AirObjects {
        static readonly Dictionary<string,Mesh[]> shapes=new Dictionary<string,Mesh[]>(48);
        static readonly Dictionary<string,Transform> masters=new Dictionary<string,Transform>(48);
        static Transform store;
        internal static Material finish;
        static Texture2D color,metal;
        internal static Stream Data(string name)=>typeof(AirObjects).Assembly.GetManifestResourceStream(name)??throw new FileNotFoundException(name);
        internal static Texture2D Texture(string name,bool linear){
            using(var f=Data(name))
            using(var r=new BinaryReader(f)){
                var tex=new Texture2D(4,4,TextureFormat.RGBA32,true,linear){name=name,filterMode=FilterMode.Trilinear,anisoLevel=3};
                if(!tex.LoadImage(r.ReadBytes((int)f.Length),true))throw new InvalidDataException(name);
                return tex;
            }
        }
        static readonly VertexAttributeDescriptor[] format={
            new VertexAttributeDescriptor(VertexAttribute.Position),
            new VertexAttributeDescriptor(VertexAttribute.Normal),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,2)
        };
        static Mesh ReadLevel(BinaryReader r,string key){
            int v=r.ReadInt32(),n=r.ReadInt32();
            if(v<3||v>65534||n<3||n>500000||n%3!=0)throw new InvalidDataException(key);
            Mesh mesh=new Mesh{name=key};
            var vertices=r.ReadBytes(v*32);
            var indices=new ushort[n];
            Buffer.BlockCopy(r.ReadBytes(n*2),0,indices,0,n*2);
            mesh.SetVertexBufferParams(v,format);
            mesh.SetVertexBufferData(vertices,0,0,vertices.Length);
            mesh.SetIndices(indices,MeshTopology.Triangles,0,false);
            mesh.RecalculateBounds();
            return mesh;
        }
        // Only the controlled player needs open reflex tubes. Cache each
        // once on first use, with the same atlas and lifetime as the kits.
        internal static Transform FirstPerson(string key,Transform parent){
            if(key!="Feed"&&key!="CondorDrum"&&key!="CloveShell"&&key!="CloveArm"&&key!="Condor"&&key!="Kite"&&key!="Heron"&&key!="Case"&&key!="Clove"&&key!="Peregrine"&&key!="Kestrel")return Attach(key,parent);
            Load();
            string name=key+"Sight";
            if(!shapes.TryGetValue(name,out var level)){
                using(var f=Data(name+".bytes"))
                using(var r=new BinaryReader(f)){
                    var main=ReadLevel(r,name);
                    if(key=="Heron"){
                        // Retain the action at child zero for the bolt cycle.
                        level=new[]{main,ReadLevel(r,name+" bolt"),ReadLevel(r,name+" fore")};
                    }else level=f.Position==f.Length?new[]{main}:new[]{main,ReadLevel(r,name+" fore")};
                }
                foreach(var m in level)m.UploadMeshData(true);
                shapes.Add(name,level);
            }
            var gun=Piece(level[0],parent);
            for(int i=1;i<level.Length;i++)Piece(level[i],gun);
            return gun;
            Transform Piece(Mesh mesh,Transform anchor){
                var go=new GameObject(mesh.name){layer=anchor.gameObject.layer};
                go.transform.SetParent(anchor,false);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                var m=go.AddComponent<MeshRenderer>();
                m.sharedMaterial=finish;
                m.allowOcclusionWhenDynamic=false;
                m.motionVectorGenerationMode=MotionVectorGenerationMode.Camera;
                m.shadowCastingMode=ShadowCastingMode.Off;
                return go.transform;
            }
        }
        static void Load(){
            if(store)return;
            color=Texture("AirWeave.png",false);
            metal=Texture("AirFinish.png",true);
            var lit=Shader.Find("Universal Render Pipeline/Lit");
            finish=new Material(lit){name="Flight deck / shared finish",enableInstancing=true};
            finish.SetTexture("_BaseMap",color);finish.SetColor("_BaseColor",Color.white);
            finish.SetTexture("_MetallicGlossMap",metal);finish.EnableKeyword("_METALLICSPECGLOSSMAP");
            finish.SetFloat("_Smoothness",1);finish.SetFloat("_Metallic",1);
            foreach(string file in new[]{"AirObjects.bin","AirFoil.bin"})
            using(var f=Data(file))
            using(var r=new BinaryReader(f)){
                if(r.ReadInt32()!=0x4c4f4101)throw new InvalidDataException("Equipment version");
                int count=r.ReadInt32();
                for(int i=0;i<count;i++){
                    string key=r.ReadString();
                    var levels=new Mesh[3];
                    for(int j=0;j<3;j++){
                        Mesh mesh=levels[j]=ReadLevel(r,key+" "+j);
                        if(key=="Silk")mesh.bounds=new Bounds(new V(0,5,3.7f),new V(11,16,16));
                        // Kept readable for the brief combine step below.
                    }
                    shapes.Add(key,levels);
                }
            }
            MakeEquipment();
            foreach(var part in shapes){
                bool retain=part.Key=="CabinTunnel"||part.Key=="ScoutWell"||part.Key=="EntrySeal"||part.Key=="Seat";
                foreach(var item in part.Value)if(item)item.UploadMeshData(!retain);
            }
            store=new GameObject("Airborne / resident equipment").transform;
            store.gameObject.SetActive(false);
        }
        internal static float ScreenDetail(){
            float pixels=Mathf.Max(1,Screen.height);
            return Mathf.Clamp(QualitySettings.lodBias*757f/pixels,1f,1.4f);
        }
        static Transform Prepare(string key){
            Load();
            var set=shapes[key];var root=new GameObject(key).transform;root.SetParent(store,false);
            var group=root.gameObject.AddComponent<LODGroup>();
            var levels=new LOD[3];
            float detail=key.StartsWith("Field ",StringComparison.Ordinal)?ScreenDetail():1;
            var size=set[0].bounds.size;
            float extent=Mathf.Max(Mathf.Max(size.x,size.y),size.z);
            if(float.IsNaN(extent)||extent<=.0001f)throw new InvalidDataException("Bounds "+key+" "+size);
            extent=Mathf.Clamp(extent,.02f,5f);
            for(int i=0;i<3;i++){
                GameObject go=new GameObject(set[i].name);
                go.transform.SetParent(root,false);
                go.AddComponent<MeshFilter>().sharedMesh=set[i];
                var m=go.AddComponent<MeshRenderer>();
                m.sharedMaterial=key=="Silk"?Chute.Fabric():finish;m.allowOcclusionWhenDynamic=false;
                m.motionVectorGenerationMode=MotionVectorGenerationMode.Camera;
                m.shadowCastingMode=i==2?ShadowCastingMode.Off:ShadowCastingMode.On;
                float t=i==0?.060f*detail:i==1?.019f*detail:extent>.38f?.00024f:.0022f;
                levels[i]=new LOD(key=="Silk"?(i==0?.388f:i==1?.113f:.000095f):t*extent,new Renderer[]{m});
            }
            group.SetLODs(levels);group.RecalculateBounds();
            masters.Add(key,root);return root;
        }
        internal static Transform Attach(string key,Transform parent,V offset=default){
            if(!masters.TryGetValue(key,out var original)||!original)original=Prepare(key);
            Transform t=Object.Instantiate(original,parent,false);
            t.name=key;t.localPosition=offset;
            int layer=parent.gameObject.layer;
            if(t.gameObject.layer!=layer){
                t.gameObject.layer=layer;
                for(int i=0;i<t.childCount;i++)t.GetChild(i).gameObject.layer=layer;
            }
            return t;
        }
        internal static void Set(Transform t,bool on){
            if(t&&t.gameObject.activeSelf!=on)t.gameObject.SetActive(on);
        }
        internal static void Release(){
            ReleaseBatches();
            ReleaseDressing();
            if(store)Object.Destroy(store.gameObject);
            foreach(var set in shapes.Values)foreach(var mesh in set)if(mesh)Object.Destroy(mesh);
            shapes.Clear();masters.Clear();field=null;
            if(finish)Object.Destroy(finish);
            Chute.ReleaseMaterial();
            if(color)Object.Destroy(color);if(metal)Object.Destroy(metal);
            store=null;finish=null;color=metal=null;
        }
    }
}
