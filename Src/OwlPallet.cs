using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using U=UnityEngine.Object;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    // A visual only. The real aircraft is created at Root, never under the carrier.
    internal sealed partial class OwlPallet {
        internal const float Height=1.48f; // Floor to native aircraft origin.
        internal Transform Root {get;private set;}
        internal Transform Eye {get;private set;}

        const float WheelRadius=.086f,Runner=.924f;
        // Index the head so there are three hinge pins on each side.
        // Each span is a single rigid assembly. The leading pair folds
        // over the middle pair, the trailing pair parks closest to the boom.
        const float IndexYaw=11f;
        static readonly float[] folded={-175,-178,178,175,168,-168};
        static readonly int[] tier={1,0,0,1,2,2};
        readonly Transform[] hinges=new Transform[6],axles=new Transform[2],clamps=new Transform[2];
        readonly List<U> built=new List<U>();
        internal readonly MeshRenderer[] faces=new MeshRenderer[5];
        MeshRenderer shell,panel;
        Transform head,tail,bed;
        readonly MeshRenderer[] spans=new MeshRenderer[30];
        RotorVisual.Deployment sweep;
        Aircraft template;
        Q mastRest,tailRest;
        float lastDeploy=-1,lastTravel,lastDrop=-1;

        OwlPallet(){}
        internal static OwlPallet Create(Transform parent,bool cockpit=false){
            if(Encyclopedia.Lookup==null||!Encyclopedia.Lookup.TryGetValue(LittleOwl.Key,out var def)||
                !def||!def.unitPrefab)return null;
            var owl=new OwlPallet();
            try{
                owl.Root=Node(parent,"AH-16N transport cradle",V.zero);
                owl.Root.gameObject.SetActive(false);
                owl.Airframe(def.unitPrefab.transform);
                var carrier=parent.GetComponent<Aircraft>();
                if(carrier&&carrier.NetworkHQ&&def is AircraftDefinition model)
                    owl.AttachStores(model,carrier.NetworkHQ);
                owl.Cradle();
                owl.Cockpit(cockpit);
                owl.Pose(0);
                owl.Root.gameObject.SetActive(true);
                return owl;
            }catch(System.Exception e){
                owl.Dispose();
                LittleOwl.Log?.LogWarning("Little Owl cargo visual unavailable. "+e.Message);
                return null;
            }
        }
        internal void Dispose(){
            if(bridge)bridge.Release();
            sweep?.Release();sweep=null;
            if(Root){Root.gameObject.SetActive(false);U.Destroy(Root.gameObject);}
            Root=Eye=null;
            foreach(var item in built)if(item)U.Destroy(item);
            built.Clear();
        }
        OwlExitVisual bridge;
        internal void Bridge(Aircraft carrier,Aircraft owl,float grade){
            bridge=Root.gameObject.AddComponent<OwlExitVisual>();
            bridge.Begin(this,carrier,owl,new V(0,-3.6f-grade*10.4f,-10.4f));
        }
        internal void Flying(float dt){
            head.localRotation*=Q.AngleAxis(-3420f*dt,V.up);
            tail.localRotation*=Q.AngleAxis(6.18f*3420f*dt,V.forward);
            sweep?.Spin(head,570f*Time.timeScale);
        }
        static Transform Node(Transform parent,string name,V position){
            var tr=new GameObject(name){layer=14}.transform;
            tr.SetParent(parent,false);
            tr.localPosition=position;
            return tr;
        }
        static MeshRenderer Draw(Transform tr,Mesh mesh){
            tr.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var draw=tr.gameObject.AddComponent<MeshRenderer>();
            draw.allowOcclusionWhenDynamic=false;
            return draw;
        }
        static MeshRenderer Copy(Transform parent,V position,MeshRenderer source,Mesh mesh){
            var tr=Node(parent,mesh.name,position);
            var draw=Draw(tr,mesh);
            draw.sharedMaterials=source.sharedMaterials;
            draw.shadowCastingMode=source.shadowCastingMode;
            draw.receiveShadows=source.receiveShadows;
            draw.renderingLayerMask=source.renderingLayerMask;
            return draw;
        }
        // Only the aircraft's actual near meshes. Omit alternate LODs, damage art,
        // pilot rigs, light effects and all simulation and input components.
        static readonly HashSet<string> parts=new HashSet<string>((
            "Cabin Nose PilotPanel Keel Cowl Mast Engine Boom Saddle Fin Heel Tailplane1 Tailplane-1 "+
            "CanopyL CanopyR BowL BowR PostL PostR CoverL CoverR SkidL SkidR StrutsL StrutsR "+
            "PylonL PylonR ShoeL ShoeR TailDrive Gimbal OpticalBall Head TailRotor MissionRack "+
            "ShutterL ShutterR Radome CyclicL CyclicR CollectiveL CollectiveR PedalLA PedalLB "+
            "PedalRA PedalRB Pointer0 Pointer1 Pointer2 Pointer3 Pointer4 Pointer5 "+
            "PFD Tactical PowerPage HoverPage RadioLED").Split(' '));
        void Airframe(Transform source){
            var sections=new MeshRenderer[5];
            var seen=new HashSet<string>();
            var inverse=Q.Inverse(source.rotation);
            var scale=source.lossyScale;
            foreach(var src in source.GetComponentsInChildren<MeshRenderer>(true)){
                if(!src.TryGetComponent<MeshFilter>(out var filter)||!filter.sharedMesh)continue;
                var mesh=filter.sharedMesh;
                string name=mesh.name;
                if(!name.StartsWith("LB_",System.StringComparison.Ordinal))continue;
                string part=name.Substring(3);
                if(part.Length==8&&part.StartsWith("Segment",System.StringComparison.Ordinal)){
                    int i=part[7]-'1';
                    if(i>=0&&i<5)sections[i]=src;
                    continue;
                }
                if(!parts.Contains(part)||!seen.Add(part))continue;
                var t=src.transform;
                var draw=Copy(Root,source.InverseTransformPoint(t.position),src,mesh);
                var tr=draw.transform;
                tr.localRotation=inverse*t.rotation;
                V s=t.lossyScale;
                tr.localScale=new V(s.x/scale.x,s.y/scale.y,s.z/scale.z);
                switch(part){
                    case "PFD":faces[0]=draw;break;
                    case "Tactical":faces[1]=draw;break;
                    case "PowerPage":faces[2]=draw;break;
                    case "HoverPage":faces[3]=draw;break;
                    case "RadioLED":faces[4]=draw;break;
                    case "Head":head=tr;mastRest=tr.localRotation;break;
                    case "TailRotor":tail=tr;tailRest=tr.localRotation;break;
                    case "Nose":shell=draw;break;
                    case "PilotPanel":panel=draw;break;
                }
            }
            if(!head||!tail||!panel||!shell||!seen.Contains("Cabin")||!seen.Contains("SkidL")||!seen.Contains("SkidR"))
                throw new System.InvalidOperationException("Incomplete AH-16N airframe");
            // Match the six hinge offsets and the five consecutive spans in LBFlight.
            for(int i=0;i<6;i++){
                var yaw=Q.Euler(0,Home(i),0);
                var h=hinges[i]=Node(head,"Blade "+(i+1),yaw*V.forward*.356f);
                for(int j=0;j<5;j++){
                    var section=sections[j];
                    if(!section)throw new System.InvalidOperationException("Missing rotor span "+(j+1));
                    spans[i*5+j]=Copy(h,V.forward*(j*(3.794f/5)),section,section.GetComponent<MeshFilter>().sharedMesh);
                }
            }
            var aircraft=template=source.GetComponent<Aircraft>();
            var point=aircraft.cockpitViewPoint;
            V seat=source.InverseTransformPoint(point.position);
            seat+=inverse*point.parent.up*(.01f*(LittleOwl.EyeOffset?.Value??0));
            Eye=Node(Root,"Transport pilot view",seat);
            Eye.localRotation=inverse*aircraft.cockpit.transform.rotation;
        }
        // Carry only the visible shells at their actual mount transforms.
        // Never instantiate a weapon, a collider, the ammo or a second pilot.
        void AttachStores(AircraftDefinition model,FactionHQ side){
            var kit=OwlArrival.Stores(model,side);
            if(kit==null)return;
            var source=model.unitPrefab.transform;
            var sets=source.GetComponent<Aircraft>().weaponManager.hardpointSets;
            for(int i=0;i<kit.mounts.Count;i++){
                var item=kit.mounts[i].WeaponMount;
                if(!item||!item.prefab||sets[i].hardpoints==null)continue;
                var mount=item.prefab.transform;
                var cases=mount.GetComponentsInChildren<MeshRenderer>(true);
                foreach(var point in sets[i].hardpoints){
                    if(!point.transform)continue;
                    var socket=Node(Root,"Carried store",source.InverseTransformPoint(point.transform.position));
                    socket.localRotation=Q.Inverse(source.rotation)*point.transform.rotation;
                    // The inactive M261 prefab builds its visible pod only at Awake.
                    // Give the stowed aircraft the same shell without a live rack.
                    if(item.jsonKey==Hydra.Key){
                        var pod=HydraRack.Visual(socket);
                        if(pod)PodArt.Ammo(pod,PodArt.Capacity);
                        continue;
                    }
                    foreach(var r in cases){
                        if(!r.enabled||!r.gameObject.activeSelf||!r.TryGetComponent<MeshFilter>(out var mf)||
                           !mf.sharedMesh||mf.sharedMesh.bounds.size.sqrMagnitude<.025f)continue;
                        var lod=r.GetComponentInParent<LODGroup>();
                        if(lod&&lod.lodCount>0&&System.Array.IndexOf(lod.GetLODs()[0].renderers,r)<0)continue;
                        var tr=r.transform;
                        V pos=mount.localPosition+mount.localRotation*V.Scale(mount.localScale,mount.InverseTransformPoint(tr.position));
                        var clone=Copy(socket,pos,r,mf.sharedMesh).transform;
                        clone.localRotation=mount.localRotation*Q.Inverse(mount.rotation)*tr.rotation;
                        clone.localScale=tr.lossyScale;
                    }
                }
            }
        }
        internal void Cockpit(bool inside){
            if(!Root)return;
            shell.enabled=!inside;
            panel.enabled=inside;
        }
        static float Home(int i)=>-101-60*i;
        // The caller owns world motion. All phases are absolute so a late observer
        // can appear in the middle of a launch without replaying it from the bay.
        internal void Pose(float deploy,float travel=0f,float drop=0f){
            if(!Root)return;
            deploy=Clamp01(deploy);
            drop=Clamp01(drop);
            if(deploy!=lastDeploy){
                lastDeploy=deploy;
                for(int i=0;i<6;i++){
                    int level=tier[i];
                    float start=level==2?0:level==1?.105f:.245f;
                    float stop=level==2?.53f:level==1?.496f:.466f;
                    float open=SmoothStep(0,1,InverseLerp(start,stop,deploy));
                    float seat=1-SmoothStep(0,1,InverseLerp(.32f,.535f,deploy));
                    var hinge=hinges[i];
                    V root=hinge.localPosition;
                    root.y=(level-1)*.054f*seat;
                    hinge.localPosition=root;
                    hinge.localRotation=Q.Euler(0,LerpAngle(folded[i]-IndexYaw,Home(i),open),0);
                }
                // Three and a half turns from rest to the hot airborne
                // shaft speed. Only start driving after the last pin seats.
                float rpm=InverseLerp(.54f,1,deploy);
                float angle=-(1260f+IndexYaw)*rpm*rpm*rpm*(2-rpm);
                head.localRotation=mastRest*Q.AngleAxis(IndexYaw+angle,V.up);
                tail.localRotation=tailRest*Q.AngleAxis(-6.18f*angle,V.forward);
                if(deploy>0&&sweep==null){
                    sweep=new RotorVisual.Deployment();
                    sweep.Prepare(template,spans,tail.GetComponent<MeshRenderer>(),hinges);
                }
                sweep?.Spin(head,570f*SmoothStep(0,1,rpm)*Time.timeScale);
            }
            if(drop!=lastDrop){
                lastDrop=drop;
                bed.gameObject.SetActive(drop<1);
                float open=SmoothStep(0,1,drop/.20f);
                for(int i=0;i<2;i++)
                    clamps[i].localRotation=Q.AngleAxis((i==0?1:-1)*94*open,V.forward);
                float fall=InverseLerp(.19f,1,drop);
                bed.localPosition=new V(0,-10*fall*fall,-5*fall*fall);
                bed.localRotation=Q.Euler(-29*fall*fall,0,7*fall*fall);
            }
            if(travel!=lastTravel&&drop<1){
                lastTravel=travel;
                var roll=Q.AngleAxis(-travel*Rad2Deg/WheelRadius,V.right);
                axles[0].localRotation=axles[1].localRotation=roll;
            }
        }

        // One palette and five moving or stationary draws for the whole cradle.
        const int Rubber=0,Rail=1,Steel=2,Amber=3;
        T Own<T>(T asset) where T:U {
            built.Add(asset);
            asset.hideFlags=HideFlags.HideAndDontSave;
            return asset;
        }
        void Cradle(){
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            if(!shader)throw new System.InvalidOperationException("Missing hardware shader");
            var atlas=Own(new Texture2D(4,1,TextureFormat.RGBA32,false){
                name="Cradle finishes",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp});
            atlas.SetPixels32(new Color32[]{new Color32(32,35,36,255),new Color32(83,92,83,255),
                new Color32(146,150,145,255),new Color32(225,158,47,255)});
            atlas.Apply(false,true);
            var paint=Own(new Material(shader){name="Owl skid cradle"});
            paint.SetTexture("_BaseMap",atlas);
            paint.SetFloat("_Metallic",.36f);
            paint.SetFloat("_Smoothness",.32f);

            bed=Node(Root,"Roller frame",V.zero);
            var frame=new Shape();
            var wheels=new Shape();
            const float rear=-.54f,front=1.18f;
            float y=WheelRadius-Height;
            for(int i=0;i<2;i++){
                int side=i==0?-1:1;
                float x=side*Runner;
                // Shallow channel with a replaceable wear pad and inset side web.
                frame.Box(Rail,new V(x,-1.336f,.35f),.154f,.104f,2.78f);
                frame.Box(Rail,new V(x,-1.289f,.35f),.226f,.022f,2.84f);
                frame.Box(Steel,new V(x,-1.393f,.35f),.202f,.014f,2.78f);
                frame.Box(Rubber,new V(x,-1.268f,.45f),.149f,.022f,2.36f);
                for(int end=-1;end<=1;end+=2){
                    frame.Box(Amber,new V(x,-1.336f,.35f+1.397f*end),.191f,.086f,.017f);
                    frame.Box(Rubber,new V(x,-1.336f,.35f+1.407f*end),.101f,.061f,.012f);
                }
                float z=i==0?rear:front;
                frame.Box(Rail,new V(0,-1.329f,z),1.76f,.083f,.112f);
                frame.Box(Steel,new V(0,-1.285f,z),1.695f,.012f,.081f);
                frame.Box(Rail,new V(0,-1.343f,.32f),.084f,.066f,2.37f,side*43);
                // Both locks on a skid share the same outboard hinge axis. They
                // swing away before the cradle can move relative to the aircraft.
                var locks=new Shape();
                for(int k=0;k<2;k++){
                    float p=k==0?-.268f:.698f;
                    frame.Box(Steel,new V(x+.097f*side,-1.297f,p),.052f,.072f,.153f);
                    locks.Box(Rail,new V(0,.073f,p),.036f,.187f,.089f);
                    locks.Box(Amber,new V(-side*.065f,.160f,p),.169f,.034f,.095f);
                    locks.Box(Rubber,new V(-side*.104f,.137f,p),.083f,.017f,.083f);
                    locks.Drum(Steel,new V(0,.124f,p),.014f,.049f);
                }
                clamps[i]=Node(bed,"Skid latches",new V(x+side*.106f,-1.286f,0));
                Draw(clamps[i],locks.Bake(Own(new Mesh{name="Over-centre clamps"}))).sharedMaterial=paint;

                // Axles run across the aircraft. The bright hub index gives a
                // visible cue that the pallet is rolling down the ramp.
                V hub=V.right*(side*1.11f);
                wheels.Drum(Rubber,hub,WheelRadius,.128f);
                wheels.Drum(Steel,hub,.053f,.135f);
                wheels.Drum(Rail,hub,.031f,.145f);
                wheels.Box(Amber,hub+new V(.069f*side,.037f,0),.01f,.025f,.014f);
            }
            Draw(bed,frame.Bake(Own(new Mesh{name="Runner channels"}))).sharedMaterial=paint;
            wheels.Drum(Steel,V.zero,.021f,2.18f);
            var wheelset=wheels.Bake(Own(new Mesh{name="Roller pair"}));
            for(int i=0;i<2;i++){
                axles[i]=Node(bed,"Roller axle",new V(0,y,i==0?rear:front));
                Draw(axles[i],wheelset).sharedMaterial=paint;
            }
        }

        // Build only at creation. Each rigid assembly has its own vertices, with
        // hard edges on the channels and circular end caps on the rollers.
        sealed class Shape {
            readonly List<V> points=new List<V>();
            readonly List<Vector2> uv=new List<Vector2>();
            readonly List<int> triangles=new List<int>();
            void Face(int tone,V a,V b,V c,V d,bool quad=true){
                int n=points.Count;
                points.Add(a);points.Add(b);points.Add(c);
                triangles.Add(n);triangles.Add(n+1);triangles.Add(n+2);
                if(quad){
                    points.Add(d);
                    triangles.Add(n);triangles.Add(n+2);triangles.Add(n+3);
                }
                var colour=new Vector2((tone+.5f)*.25f,.5f);
                while(uv.Count<points.Count)uv.Add(colour);
            }
            void Plate(int tone,V c,V u,V v)=>Face(tone,c-u-v,c+u-v,c+u+v,c-u+v);
            internal void Box(int tone,V c,float w,float h,float length,float yaw=0){
                var q=Q.Euler(0,yaw,0);
                V x=q*V.right*(w*.5f),y=V.up*(h*.5f),z=q*V.forward*(length*.5f);
                Plate(tone,c+x,y,z);Plate(tone,c-x,z,y);
                Plate(tone,c+y,z,x);Plate(tone,c-y,x,z);
                Plate(tone,c+z,x,y);Plate(tone,c-z,y,x);
            }
            internal void Drum(int tone,V c,float radius,float width){
                V x=V.right*(width*.5f),a=c+V.up*radius;
                for(int i=1;i<=16;i++){
                    float angle=i*PI/8;
                    V b=c+new V(0,Cos(angle),Sin(angle))*radius;
                    Face(tone,a-x,b-x,b+x,a+x);
                    Face(tone,c+x,a+x,b+x,V.zero,false);
                    Face(tone,c-x,b-x,a-x,V.zero,false);
                    a=b;
                }
            }
            internal Mesh Bake(Mesh mesh){
                mesh.SetVertices(points);mesh.SetUVs(0,uv);
                mesh.SetTriangles(triangles,0);
                mesh.RecalculateNormals();
                mesh.UploadMeshData(true);
                return mesh;
            }
        }
    }
}
