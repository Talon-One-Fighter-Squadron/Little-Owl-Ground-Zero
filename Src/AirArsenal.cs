using System.Collections.Generic;
using UnityEngine;
using HarmonyLib;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
using Object=UnityEngine.Object;

namespace AH16N.Airborne {
    // All tuning values are game WeaponInfo values. These objects never enter
    // the game's weapon list and they never change the source gun or the Owl.
    internal sealed class Arm {
        internal const string ScoutLabel="TERN-6";
        internal readonly Gun template;
        internal readonly WeaponInfo data;
        internal readonly bool belt,lob,light,fuse;
        internal readonly float gap,rest,timeOut,velocity,gravity,drag,spread,min,max;
        internal readonly int sweep,every;
        internal readonly Color color;
        internal Arm(Transform storage,Gun stock,string name,float power,float blast,float muzzle,float decay,
            float interval,int burst,float pause,float dispersion,float safe,float reach,int tracer,bool path=false,bool proximity=false,
            Dictionary<GameObject,GameObject> dust=null){
            lob=path;fuse=proximity;
            light=name=="Kite"||name=="Kestrel";
            belt=name=="Peregrine"||fuse;
            gap=interval;rest=pause;spread=dispersion;min=safe;max=reach;
            sweep=burst;every=tracer;
            color=lob?new Color(1,.74f,.275f):fuse?new Color(.98f,.84f,.45f):new Color(1,.306f,.092f);
            data=Object.Instantiate(stock.info);data.name="Airborne / "+name;
            data.weaponName=data.shortName=name=="Kite"?ScoutLabel:name;
            data.pierceDamage=power;data.blastDamage=blast;
            data.fireInterval=interval;data.dragCoef=decay;data.muzzleVelocity=muzzle;
            gravity=data.gravMult*9.81f;velocity=muzzle;drag=decay;
            timeOut=Clamp(reach/muzzle*1.44f+.28f,.84f,4.5f);
            var o=new GameObject(name);o.SetActive(false);o.transform.SetParent(storage,false);
            template=o.AddComponent<Gun>();template.info=data;template.ForceServerAuthority=true;
            var hit=stock.ImpactEffectsPrefabs;
            if(hit==null||hit.Length<5){
                hit=new GameObject[5];
                var names=new[]{"impactEffectGround","impactEffectConcrete","impactEffectArmor","impactEffectWater","selfDestructEffect"};
                for(int i=0;i<hit.Length;i++)
                    hit[i]=(GameObject)AccessTools.Field(typeof(Gun),names[i]).GetValue(stock);
            }
            if(dust!=null)hit=GroundEffects(storage,hit,dust);
            AccessTools.Property(typeof(Gun),"ImpactEffectsPrefabs").SetValue(template,hit,null);
        }
        // BulletSim pools by prefab identity. Keep one variant per source under
        // the inactive template root so no per-shot work or stock edits are needed.
        static GameObject[] GroundEffects(Transform storage,GameObject[] stock,Dictionary<GameObject,GameObject> dust){
            var hit=(GameObject[])stock.Clone();
            for(int i=0;i<2;i++){ // Native ground and concrete slots only.
                var source=stock[i];
                if(!source)continue;
                if(!dust.TryGetValue(source,out var fx)){
                    fx=Object.Instantiate(source,storage,false);
                    foreach(var particles in fx.GetComponentsInChildren<ParticleSystem>(true)){
                        var main=particles.main;
                        const float size=.72f;
                        if(main.startSize3D){
                            main.startSizeXMultiplier*=size;
                            main.startSizeYMultiplier*=size;
                            main.startSizeZMultiplier*=size;
                        }else main.startSizeMultiplier*=size;
                        main.startSpeedMultiplier*=.83f;
                        main.startLifetimeMultiplier*=.87f;
                    }
                    dust.Add(source,fx);
                }
                hit[i]=fx;
            }
            return hit;
        }
        // Lead follows the last observed velocity with some lag. Stepping the
        // game's velocity loss curve here also keeps the drum's arc visible.
        internal float TimeTo(float distance){
            float t=distance/velocity;
            float v=t*drag;
            return t*(1+v*(.5f+v*(.166667f+v*.041667f)));
        }
        internal V Aim(V offset,V speed,float fraction){
            float t=TimeTo(offset.magnitude);
            V to=offset+speed*(t*fraction);
            t=TimeTo(to.magnitude);
            to=offset+speed*(t*fraction);
            to.y+=gravity*(t+Time.fixedDeltaTime)*t*(.5f-drag*t*.163f);
            return to;
        }
    }
    internal sealed class Arsenal {
        internal readonly Arm[] arms=new Arm[8];
        internal readonly Volleys light;
        internal readonly Transform emitter;
        internal int fired;
        internal bool available;
        internal Arsenal(Transform root){
            var stock=Resources.FindObjectsOfTypeAll<Gun>();
            Gun Match(string name){
                foreach(var g in stock)if(g&&g.info&&g.info.name==name)return g;
                throw new System.InvalidOperationException("Missing installed weapon definition "+name);
            }
            var small=Match("Gun7.5mm");var medium=Match("Gun12.7mm");
            var drum=Match("Grenade_40mm");var aerial=Match("Gun20mm_CIWS");
            var box=new GameObject("Airborne / templates");
            box.SetActive(false);box.transform.SetParent(root,false);
            var r=box.transform;
            var dust=GameManager.IsHeadless?null:new Dictionary<GameObject,GameObject>(4);
            arms[(int)Job.Scout]=arms[(int)Job.Assistant]=arms[(int)Job.Loader]=
                new Arm(r,small,"Kite",70,0,815,.275f,.141f,3,.71f,3.95f,5,375,5,dust:dust);
            arms[(int)Job.Automatic]=new Arm(r,small,"Kestrel",74,0,875,.263f,.108f,5,.79f,4.32f,5,440,4,dust:dust);
            arms[(int)Job.Marksman]=new Arm(r,medium,"Heron",193,0,903,.149f,1.22f,1,0,1.33f,9,896,1,dust:dust);
            arms[(int)Job.Grenadier]=new Arm(r,drum,"Clove",205,.121f,156,.093f,.772f,2,1.13f,2.28f,26,388,1,true);
            arms[(int)Job.Gunner]=new Arm(r,medium,"Peregrine",162,0,838,.188f,.124f,7,.93f,2.48f,7,795,3,dust:dust);
            arms[(int)Job.Cannon]=new Arm(r,aerial,"Condor",222,.048f,814,.133f,.105f,3,1.37f,2.34f,21,925,1,false,true);
            emitter=new GameObject("Shot origin").transform;emitter.SetParent(root,false);
            light=new Volleys(root,stock);
            available=true;
            // BulletSim.Create normally constructs 1,000 native tracer objects
            // during the first shot. Warm the game's own pool once with the
            // other gun templates. No shot, material change or live tracer.
            if(!GameManager.IsHeadless&&Datum.origin&&GameAssets.i!=null&&GameAssets.i.tracer){
                try{BulletSim.ReleaseTracer(BulletSim.GetTracer());}
                catch(System.Exception ex){LittleOwl.Log.LogWarning("Tracer warmup: "+ex.Message);}
            }
        }
        internal Arm Get(Job j)=>arms[(int)j];
        internal void Clear(){
            for(int i=0;i<arms.Length;i++){
                var a=arms[i];
                if(a==null||i==(int)Job.Assistant||i==(int)Job.Loader)continue;
                Object.Destroy(a.data);
            }
        }
    }
    // One short pulse per discharged round. These use the Owl's existing
    // material and mesh, scaled at the lip. No particle systems on idle people.
    internal sealed class Volleys {
        const int capacity=24;
        struct Pulse {
            internal MeshRenderer mesh;
            internal Person owner;
            internal float life,seed,span;
        }
        static readonly int setting=Shader.PropertyToID("_Pulse");
        readonly MaterialPropertyBlock block=new MaterialPropertyBlock();
        readonly Pulse[] pool=new Pulse[capacity];
        readonly Transform root;
        readonly MeshRenderer source;
        int built;
        internal int shown;
        internal Volleys(Transform parent,Gun[] originals){
            root=parent;
            foreach(var g in originals){
                if(!g||!g.info||g.info.name!="LB_GAU19Info")continue;
                source=g.transform.Find("recoil/muzzle/LB_GauFlash")?.GetComponent<MeshRenderer>();
                if(source)break;
            }
            if(!source){LittleOwl.Log.LogWarning("Airborne / missing Owl flash source.");return;}
            for(int i=0;i<4;i++)Make();
        }
        void Make(){
            var o=Object.Instantiate(source,root,false);
            o.enabled=false;
            o.gameObject.SetActive(true);
            pool[built++].mesh=o;
        }
        internal void Start(Person s,Arm a){
            if(!source)return;
            var cam=CameraStateManager.i;
            if(cam&&cam.mainCamera){
                float reach=Clamp(22500/Max(1,cam.mainCamera.fieldOfView),365,1400);
                if((cam.mainCamera.transform.position-s.point).sqrMagnitude>reach*reach)return;
            }
            int k=0;
            while(k<built&&pool[k].life>0)k++;
            if(k==capacity)return;
            if(k==built)Make();
            ref var o=ref pool[k];
            o.owner=s;o.seed=s.id+s.stores.shots*12.346f;
            o.span=a.light?.021f:a.lob?.044f:a.fuse?.038f:.032f;
            o.life=o.span;
            float width=a.light?.288f:a.lob?.7f:a.fuse?.735f:.493f;
            float length=a.light?.425f:a.lob?.353f:a.fuse?.858f:.675f;
            o.mesh.transform.localScale=new V(width,width,length);
            shown++;
        }
        internal void Tick(float dt){
            for(int i=0;i<built;i++){
                ref var f=ref pool[i];
                var s=f.owner;
                if(s==null)continue;
                if(f.life<=0||s.state!=State.Field||!s.rig.Exists){
                    f.mesh.enabled=false;f.owner=null;continue;
                }
                if(s==FieldControl.local){
                    if(!FieldControl.PositionFlash(f.mesh.transform)){f.mesh.enabled=false;f.owner=null;continue;}
                }else f.mesh.transform.SetPositionAndRotation(s.FiredNose,s.rig.kit.weapon.rotation);
                float t=f.life/f.span;
                block.SetVector(setting,new Vector4(f.seed,t*t*.816f*Min(1,f.span/dt),1/(.28f+.062f*Sin(f.seed)),1.22f+.22f*Cos(f.seed)));
                f.mesh.SetPropertyBlock(block);f.mesh.enabled=true;
                f.life-=dt;
            }
        }
    }
}
