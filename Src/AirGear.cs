using UnityEngine;
using V=UnityEngine.Vector3;
using M=UnityEngine.Matrix4x4;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal sealed partial class Gear {
        internal Job job;
        internal readonly Transform body,left,right,pack,belt,tool,strapA,strapB;
        internal Transform weapon,mag,cover,stand,carried;
        internal readonly Transform flap;
        internal V grip,feed,muzzle;
        // From the grip to the eye behind the actual optic, including space
        // for the optic housing, eye protection and helmet.
        internal V sight;
        internal bool heavy;
        internal bool tern=>job==Job.Scout||job==Job.Assistant||job==Job.Loader;
        internal bool section=>job==Job.Automatic||job==Job.Grenadier;
        internal bool vertical=>tern||section;
        internal bool rvg=>vertical||job==Job.Gunner;
        // The grip and the sliding carriage share a curve in the view and
        // world rigs. The spring carries the handle forward after release.
        internal static readonly V TriggerGrip=new V(.004f,.024f,-.012f);
        internal static readonly Q TriggerAngle=Q.Euler(21,0,0);
        internal static readonly V HeronGrip=new V(.002f,.015f,-.009f);
        internal static readonly Q HeronPalm=Q.Euler(24,90,87);
        internal static readonly Q HeronAngle=Q.Euler(14,0,0);
        internal static readonly V LatchRest=new V(.030f,.124f,.142f);
        internal static float Stroke(float t)=>Person.E(.853f,.900f,t)-Person.E(.904f,.946f,t);
        internal static V Carriage(float stroke)=>LatchRest-V.forward*(.088f*stroke);
        internal static V HandleGrip(float stroke)=>Carriage(stroke)+new V(.030f,-.004f,.002f);
        internal V latchAt=LatchRest;
        Transform latch;
        internal float slant;
        internal string key;
        // Solver copy. Retain only the grouped material tag and the grip.
        internal Gear(Gear src){
            page=src.page;grip=src.grip;job=src.job;heavy=src.heavy;slant=src.slant;sight=src.sight;
        }
        internal Gear(Transform root,Job job,KitPage page,int index){
            this.page=page;pageIndex=index;
            this.job=job;
            body=Item("Harness",root);
            belt=AirObjects.Attach("Belt",root);
            pack=Item("Pack",body);
            flap=Item("Flap",pack,Flaptop);
            if(job==Job.Assistant||job==Job.Loader)
                stand=AirObjects.Attach("Folded",body,GunStand.Shoulder(job==Job.Loader));
            if(job==Job.Scout)tool=AirObjects.Attach("Glasses",body,new V(-.17f,.013f,.115f));
            switch(job){
                case Job.Marksman:key="Heron"; grip=new V(0,.109f,.246f);feed=new V(0,-.008f,.103f);muzzle=new V(0,.107f,.774f);slant=58;break;
                case Job.Grenadier:key="Clove";grip=new V(0,.013f,.300f);feed=DrumHome;muzzle=new V(0,.107f,.446f);slant=29;break;
                case Job.Gunner:
                    heavy=true;key="Peregrine";grip=new V(0,0,.334f);
                    feed=new V(-.104f,.016f,.155f);muzzle=new V(0,.107f,.800f);slant=55;break;
                case Job.Cannon:
                    heavy=true;key="Condor";grip=new V(-.160f,0,0);
                    feed=PortDrum;muzzle=new V(-.080f,.107f,.835f);slant=55;break;
                case Job.Automatic:key="Kestrel";grip=new V(0,.029f,.258f);feed=new V(0,-.009f,.105f);muzzle=new V(0,.107f,.608f);slant=43;break;
                default:key="Kite";grip=new V(-.005f,.038f,.215f);feed=new V(0,-.009f,.101f);muzzle=new V(0,.107f,.473f);slant=32;break;
            }
            sight=job==Job.Cannon?new V(-.080f,.242f,-.205f):heavy?new V(0,.212f,-.114f):
                job==Job.Marksman?new V(0,.195f,-.165f):
                job==Job.Grenadier?new V(0,.20342f,-.123f):
                job==Job.Automatic?new V(0,.18442f,-.147f):new V(0,.202f,-.147f);
            weapon=Item(key,root);
            if(tern&&page==null)latch=AirObjects.Attach("TernLatch",weapon,LatchRest);
            strapA=AirObjects.Attach("Strap",root);strapB=AirObjects.Attach("Strap",root);
            AirObjects.Set(strapA,false);AirObjects.Set(strapB,false);
            mag=Item(key+"Mag",weapon,feed);
            if(heavy)cover=Item(SecondKey,weapon,SecondHome);
            if(page!=null){
                if(heavy)shut=CoverMatrix();
                carried=page.Fit(root,key,index);
            }
            if(page==null){left=Glove(root,true);right=Glove(root,false);}
        }
        internal static void Link(Transform t,V from,V to,V face){
            V d=to-from;
            t.SetLocalPositionAndRotation(from,Q.LookRotation(d,face));
            t.localScale=new V(1,1,d.magnitude);
        }
        bool securing;
        internal void Secure(float u,V baseP,Q baseR,V gun,Q rot){
            bool clipped=u>.46f;
            if(clipped!=securing){
                securing=clipped;
                AirObjects.Set(strapA,clipped);AirObjects.Set(strapB,clipped);
            }
            if(!clipped)return;
            V outward=baseR*V.forward;
            V eye=baseP+baseR*new V(.114f,.249f,.178f);
            V socket=gun+rot*new V(.028f,.069f,-.102f);
            Link(strapA,eye,V.Lerp(eye,socket,Person.E(.46f,.72f,u)*.994f+.006f),outward);
            eye=baseP+baseR*new V(-.178f,.065f,.124f);
            socket=gun+rot*new V(.034f,.067f,grip.z+.067f);
            Link(strapB,eye,V.Lerp(eye,socket,Person.E(.49f,.83f,u)*.994f+.006f),outward);
        }
        // The carrier bag stays on the webbing and loses its bulk as the
        // deployment sleeve peels out. Return it to shape during re-kit.
        internal void PackState(float emptied,float unlatched){
            pack.localScale=new V(1,1-.145f*emptied,1-.595f*emptied);
            pack.localPosition=new V(0,.027f,-.087f)*emptied;
            flap.localRotation=Q.Euler(-111*unlatched,0,0);
            if(page!=null){
                bagChanged=emptied!=0||unlatched!=0;
                bag=M.TRS(pack.localPosition,Q.identity,pack.localScale);
                lid=bag*M.TRS(flap.localPosition,flap.localRotation,V.one);
            }
        }
        internal static Transform Glove(Transform root,bool left){
            var t=JavelinHands.Create(root,left);
            if(t){
                for(int j=0;j<t.childCount;j++)t.GetChild(j).localPosition=V.zero;
                t.GetComponent<LODGroup>().RecalculateBounds();
            }
            return t;
        }
    }
}
