using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using M=UnityEngine.Matrix4x4;
using Q=UnityEngine.Quaternion;
using V=UnityEngine.Vector3;
using U=UnityEngine.Object;
using AH16N.Airborne;

namespace AH16N.Airborne {
    internal static partial class AirObjects {
        internal static Shader field;
        internal static void WarmGear(){
            Load();
        }
        // Join only our own equipment. No copied uniform or game art is baked into the kit.
        static void MakeEquipment(){
            if(!SystemInfo.supportsInstancing||!SystemInfo.supportsComputeShaders||SystemInfo.graphicsShaderLevel<45)return;
            var hands=new Mesh[4];
            try{
                var program=Chute.LoadFieldShader();
                if(!program||!program.isSupported)return;
                for(int k=0;k<hands.Length;k++)hands[k]=JavelinHands.FieldHand((k&1)==0,k>=2);
                foreach(string key in new[]{"Kite","Heron","Clove","Kestrel","Peregrine","Condor"}){
                    bool fed=key=="Peregrine"||key=="Condor"||key=="Kite";
                    string[] pieces={"Harness","Pack","Flap",key,key+"Mag",key=="Kite"?"TernLatch":key=="Condor"?"CondorMag":"Feed"};
                    var levels=new Mesh[3];shapes.Add("Field "+key,levels);
                    var parts=new CombineInstance[fed?8:7];
                    for(int i=0;i<levels.Length;i++){
                        int vertices=0;
                        for(int k=0;k<parts.Length;k++){
                            int glove=k-(parts.Length-2);
                            var mesh=glove<0?shapes[pieces[k]][i]:hands[(i==0?0:2)+glove];
                            parts[k]=new CombineInstance{mesh=mesh,transform=M.identity};
                            vertices+=mesh.vertexCount;
                        }
                        if(vertices>65534)throw new InvalidOperationException("Equipment too large");
                        var m=levels[i]=new Mesh{name="Carried "+key+" "+i};
                        m.CombineMeshes(parts,true,false,false);
                        if(m.vertexCount!=vertices)throw new InvalidOperationException("Missing kit piece "+key);
                        var tags=new List<Vector2>(vertices);
                        for(int k=0;k<parts.Length;k++){
                            int count=parts[k].mesh.vertexCount;
                            Vector2 tag=new Vector2(k>=parts.Length-2?8-parts.Length+k:k,0);
                            for(int j=0;j<count;j++)tags.Add(tag);
                        }
                        m.SetUVs(5,tags);
                        // Conservative bounds include the moving receiver, ejected box and raised pack flap.
                        m.bounds=new Bounds(new V(0,.18f,.19f),new V(3.45f,3.34f,3.58f));
                    }
                }
                field=program;
            }catch(Exception e){LittleOwl.Log.LogWarning("Individual kit renderers retained: "+e.Message);}
            finally{foreach(var h in hands)if(h)U.Destroy(h);}
        }
    }

    // Each formation has a single palette shared by all three levels and all six weapons.
    // Anchors retain their actual transforms for grip IK, sighting, recoil and ejection.
    internal sealed class KitPage : IDisposable {
        const int stride=8;
        static readonly int pose=Shader.PropertyToID("_OwlPose");
        static readonly int slot=Shader.PropertyToID("_OwlSlot");
        readonly MaterialPropertyBlock props=new MaterialPropertyBlock();
        readonly Material material;
        readonly ComputeBuffer matrices;
        readonly M[] values;
        int first=int.MaxValue,last=-1;

        internal KitPage(int size){
            values=new M[size*stride];
            matrices=new ComputeBuffer(values.Length,64,ComputeBufferType.Structured);
            material=new Material(AirObjects.field){name="Field equipment",hideFlags=HideFlags.HideAndDontSave,enableInstancing=true};
            material.SetTexture("_BaseMap",AirObjects.finish.GetTexture("_BaseMap"));
            material.SetTexture("_MetallicGlossMap",AirObjects.finish.GetTexture("_MetallicGlossMap"));
            material.SetBuffer(pose,matrices);
            material.renderQueue=(int)RenderQueue.Geometry+4;
        }
        internal Transform Fit(Transform owner,string key,int index){
            var set=AirObjects.Attach("Field "+key,owner);
            props.SetFloat(slot,index);
            for(int i=0;i<set.childCount;i++){
                var m=set.GetChild(i).GetComponent<MeshRenderer>();
                m.sharedMaterial=material;m.SetPropertyBlock(props);
            }
            return set;
        }
        internal void Put(int index,Gear kit,in M chest,in M rifle){
            int i=index*stride;
            values[i]=chest;
            if(kit.bagChanged){
                values[i+1]=chest*kit.bag;
                values[i+2]=chest*kit.lid;
            }else{
                values[i+1]=chest;
                values[i+2]=Gear.AtOffset(chest,Gear.Flaptop);
            }
            if(kit.separateWeapon){
                values[i+3]=values[i+4]=values[i+5]=default;
            }else{
                values[i+3]=rifle;
                values[i+4]=kit.lostMag?default:kit.moved?kit.BoxMatrix(rifle):Gear.AtOffset(rifle,kit.feed);
                if(kit.heavy)values[i+5]=rifle*(kit.moved?kit.CoverMatrix():kit.shut);
                else if(kit.tern)values[i+5]=Gear.AtOffset(rifle,kit.latchAt);
            }
            values[i+6]=kit.handLeft;values[i+7]=kit.handRight;
            if(i<first)first=i;
            if(i+stride>last)last=i+stride;
        }
        internal void Upload(){
            if(last<=first)return;
            matrices.SetData(values,first,first,last-first);
            first=int.MaxValue;last=-1;
        }
        public void Dispose(){
            if(material)U.Destroy(material);
            matrices.Release();
        }
    }

    internal sealed partial class Gear {
        readonly KitPage page;
        readonly int pageIndex;
        internal static readonly V Flaptop=new V(0,.201f,-.267f);
        internal M bag=M.identity,lid=M.Translate(Flaptop),shut;
        internal bool bagChanged;
        // The rigid kit shares the full basis of its anchor. Avoid general
        // matrix products for the folded bag, closed flap and seated magazine.
        internal static M AtOffset(M m,V p){
            var t=m.MultiplyPoint3x4(p);
            m.m03=t.x;m.m13=t.y;m.m23=t.z;
            return m;
        }
        internal static M Rigid(V p,Q q){
            var r=M.Rotate(q);
            r.m03=p.x;r.m13=p.y;r.m23=p.z;
            return r;
        }
        internal bool lostMag,separateWeapon;
        // A carried mesh belongs to the original role and its renderer is
        // attached to that person's skeleton. A recoverable weapon needs
        // its own visible parts before the first change of owner. Preserve
        // the actual anchors, the open feed and the magazine in transit.
        internal void DetachWeapon(){
            if(page==null||separateWeapon)return;
            AirObjects.Attach(key,weapon);
            AirObjects.Attach(key+"Mag",mag);
            if(cover)AirObjects.Attach(SecondKey,cover);
            if(tern)latch=AirObjects.Attach("TernLatch",weapon,latchAt);
            separateWeapon=true;
            // Suppress the baked-in gun even if the owner falls outside
            // every camera or never receives another normal pose update.
            Present(body.localPosition,body.localRotation,weapon.localPosition,weapon.localRotation);
        }
        internal M handLeft,handRight;
        internal bool Grouped=>page!=null;
        internal void GripPose(bool support,V pt,Q q,float scale){
            M m=scale==1?Rigid(pt,q):scale>.001f?M.TRS(pt,q,V.one*scale):default;
            if(support)handLeft=m;else handRight=m;
        }
        Transform Item(string name,Transform parent,V local=default){
            if(page==null)return AirObjects.Attach(name,parent,local);
            var anchor=new GameObject(name){layer=parent.gameObject.layer}.transform;
            anchor.SetParent(parent,false);anchor.localPosition=local;
            return anchor;
        }
        internal M BoxMatrix(M rifle)=>mag.gameObject.activeSelf?rifle*M.TRS(mag.localPosition,mag.localRotation,V.one):default;
        internal M CoverMatrix()=>M.TRS(cover.localPosition,cover.localRotation,V.one);
        internal void Present(V xyz,Q torso,V at,Q rotation){
            if(page==null)return;
            M body=Rigid(xyz,torso);
            M rifle=Rigid(at,rotation);
            page.Put(pageIndex,this,in body,in rifle);
        }
    }
}

namespace AH16N {
    internal sealed partial class Rider {
        KitPage Equipment(){
            if(formation==null)return null;
            AirObjects.WarmGear();
            if(!AirObjects.field)return null;
            return formation.FieldPage();
        }
    }
}
