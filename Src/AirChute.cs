using UnityEngine;
using UnityEngine.Rendering;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
namespace AH16N.Airborne {
    internal sealed partial class Chute {
        internal readonly Person passenger;
        Transform root;
        Q lastRotation;
        V drift;
        internal Chute(Person p){passenger=p;}
        static readonly int param=Shader.PropertyToID("_Deployment"),plane=Shader.PropertyToID("_Slope");
        static readonly System.Collections.Generic.Stack<ChuteShell> parked=new System.Collections.Generic.Stack<ChuteShell>(64);
        static Material cloth;
        static AssetBundle weave;
        internal static Shader ContactShader=>weave?weave.LoadAsset<Shader>("Assets/Contact.shader"):null;
        static MaterialPropertyBlock block;
        static Transform reserve;
        static readonly System.Collections.Generic.List<Chute> spent=new System.Collections.Generic.List<Chute>(64);
        GlobalPosition restPosition;
        float leftAt;
        sealed class ChuteShell{
            internal Transform obj;
            internal Transform sleeve;
            internal MeshRenderer[] lod;
        }
        ChuteShell shell;
        Vector4 incline;
        internal static Material Fabric(){
            if(cloth)return cloth;
            using(var f=AirObjects.Data("owlsilk.bundle"))
            using(var reader=new System.IO.BinaryReader(f))
                weave=AssetBundle.LoadFromMemory(reader.ReadBytes((int)f.Length));
            var shader=weave?weave.LoadAsset<Shader>("Assets/Silk.shader"):null;
            if(!shader||!shader.isSupported)throw new System.InvalidOperationException("Canopy fabric unavailable");
            block=new MaterialPropertyBlock();
            cloth=new Material(shader){enableInstancing=true,name="Olive 28 / vented"};
            return cloth;
        }
        internal static Shader LoadFieldShader(){
            Fabric();
            return weave?weave.LoadAsset<Shader>("Assets/Field.shader"):null;
        }
        internal static void ReleaseMaterial(){
            if(cloth)Object.Destroy(cloth);
            if(weave)weave.Unload(true);
            if(reserve)Object.Destroy(reserve.gameObject);
            foreach(var c in spent)if(c.root)Object.Destroy(c.root.gameObject);
            parked.Clear();spent.Clear();reserve=null;weave=null;cloth=null;block=null;
        }
        internal static void Prepare(){
            if(reserve)return;
            reserve=new GameObject("Parachute storage").transform;reserve.gameObject.SetActive(false);
            parked.Push(Create());
        }
        static ChuteShell Create(){
            var t=AirObjects.Attach("Silk",reserve);
            return new ChuteShell{obj=t,lod=t.GetComponentsInChildren<MeshRenderer>(true),sleeve=AirObjects.Attach("Sleeve",t)};
        }
        void Draw(V pivot,Q rotation,float extraction,float spread,float release,float seed){
            if(!root){
                Prepare();
                shell=parked.Count>0?parked.Pop():Create();
                root=shell.obj;
                root.SetParent(Flight.action.transform,false);
            }
            root.SetPositionAndRotation(pivot,rotation);
            var sleeve=shell.sleeve;
            bool lifting=extraction<.998f||spread<.132f;
            AirObjects.Set(sleeve,lifting);
            if(lifting){
                float emerge=Person.E(0,.269f,extraction);
                float strip=Person.E(.006f,.132f,spread);
                sleeve.localPosition=new V(0,7.26f*Lerp(.045f,1,extraction),0);
                sleeve.localRotation=Q.Euler(16*Sin(extraction*5),82*extraction,2-23*strip);
                sleeve.localScale=new V(.96f,1.1f+strip*.9f,1.02f)*((.49f+.51f*emerge)*(1-strip));
            }
            block.SetVector(param,new Vector4(extraction,spread,release,seed));
            block.SetVector(plane,incline);
            foreach(var m in shell.lod)m.SetPropertyBlock(block);
        }
        internal void Lift(V pivot,Q rotation,float extraction,float spread,float seed){
            if(extraction<=0)return;
            lastRotation=rotation;
            Draw(pivot,rotation,extraction,spread,0,seed);
        }
        internal void Gather(V at,float u,V wind){
            if(!root)return;
            if(drift.sqrMagnitude<.001f){
                var flow=Person.Flat(wind);
                drift=flow.sqrMagnitude>.18f?flow.normalized:-passenger.direction;
                if(Transport.Support(at+V.up*.63f,1.39f,out _,out var n)){
                    V v=Q.Inverse(Q.LookRotation(drift))*n;
                    incline=new Vector4(-v.x/Max(.55f,v.y),-v.z/Max(.55f,v.y),0,0);
                }
            }
            float give=Person.E(.046f,.9f,u);
            var rig=passenger.rig;
            V p=rig.kit.body.TransformPoint(new V(0,.389f,-.013f));
            p=V.Lerp(p,at+V.up*.031f,Person.E(.31f,.746f,u));
            Draw(p,Q.Slerp(lastRotation,Q.LookRotation(drift),Person.E(.26f,.93f,u)),1,1,give,passenger.seed);
        }
        // Once the risers are clear the canopy stays where it fell. Pack it
        // down after the team has moved away. Track global space across shifts.
        internal void Leave(float now){
            if(!root)return;
            leftAt=now;restPosition=root.position.ToGlobalPosition();
            spent.Add(this);
        }
        internal static void Age(float now){
            for(int i=spent.Count-1;i>=0;i--){
                var c=spent[i];
                var t=c.root;
                float life=now-c.leftAt;
                float delay=22f+c.passenger.seed*.32f;
                if(life>=delay+2.24f||!t){
                    c.Remove();spent.RemoveAt(i);continue;
                }
                V at=c.restPosition.ToLocalPosition();
                if(life>=delay){
                    float u=Person.E(0,2.24f,life-delay);
                    if(u>c.incline.w+.009f){
                        c.incline.w=u;
                        block.SetVector(param,new Vector4(1,1,1,c.passenger.seed));
                        block.SetVector(plane,c.incline);
                        foreach(var m in c.shell.lod)m.SetPropertyBlock(block);
                    }
                }
                if((at-t.position).sqrMagnitude>.000004f)t.position=at;
            }
        }
        internal void Remove(){
            if(!root)return;
            if(reserve){
                root.localScale=V.one;
                root.SetParent(reserve,false);
                parked.Push(shell);
            }else Object.Destroy(root.gameObject);
            root=null;shell=null;
        }
    }
}
