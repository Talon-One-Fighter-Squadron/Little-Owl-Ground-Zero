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
        static readonly Stack<MarkerView> views=new Stack<MarkerView>(8);
        static readonly List<MarkerView> plumes=new List<MarkerView>(4);
        // A second camera or an abrupt change of view can render between
        // weather updates. Reorient the cards without advancing simulation.
        static void FaceSmoke(ScriptableRenderContext context,Camera cam){
            if(!cam||cam.cameraType!=CameraType.Game||(cam.cullingMask&1)==0)return;
            var frame=cam.transform.rotation;
            for(int i=0;i<plumes.Count;i++)plumes[i].Face(frame);
        }
        static readonly Color[] smokeTint={
            Color.white,new Color(.96f,.305f,.055f),new Color(.51f,.22f,.64f),
            new Color(.135f,.54f,.22f),new Color(.81f,.82f,.78f)
        };
        static Texture2D haze,halo;
        static Material cloud,lamp;
        static readonly Material[] emitters=new Material[2];
        static readonly Mesh[] bulbs=new Mesh[2];
        static AudioClip hiss;
        static int hissing;
        static float rotorDue;
        static readonly List<Aircraft> downwash=new List<Aircraft>(8);
        static readonly int baseColour=Shader.PropertyToID("_BaseColor");
        static readonly int luminous=Shader.PropertyToID("_EmissionColor");
        static bool PrepareFX(){
            if(cloud&&lamp)return true;
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            if(!shader||!shader.isSupported)return false;
            // A tiled density ramp permits a whole plume and its soft tail
            // to share a single draw even without URP particle variants.
            const int size=64;
            haze=new Texture2D(size*4,size*4,TextureFormat.RGBA32,true,true){
                name="Field smoke / density",hideFlags=Transient,wrapMode=TextureWrapMode.Clamp};
            halo=new Texture2D(size,size,TextureFormat.RGBA32,true,true){
                name="Signal light / bloom",hideFlags=Transient,wrapMode=TextureWrapMode.Clamp};
            var opacity=new Color32[size*size*16];var glare=new Color32[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++){
                float u=(x-31.5f)/31.5f,v=(y-31.5f)/31.5f,d=u*u+v*v;
                float n=.52f*PerlinNoise(19+u*3,12+v*3)+.34f*PerlinNoise(7+u*7,4+v*7)+
                    .14f*PerlinNoise(22+u*18,5+v*18);
                float volume=Clamp01((1-d)*1.35f);
                float alpha=Clamp01(volume*volume*(n*1.95f-.29f)-.072f*d);
                float tint=.66f+.34f*n;
                for(int j=0;j<16;j++){
                    int offset=(j/4*size+y)*size*4+j%4*size+x;
                    opacity[offset]=new Color(tint,tint,tint,alpha*(j/15f));
                }
                float core=Clamp01(Exp(-48*d)+.47f*Exp(-6*d)-.002f);
                glare[y*size+x]=new Color(core,core,core,Clamp01(core*2));
            }
            haze.SetPixels32(opacity);haze.Apply(true,true);
            halo.SetPixels32(glare);halo.Apply(true,true);
            Material Sprite(string name,Texture2D texture,int queue){
                var m=new Material(shader){name=name,hideFlags=Transient};
                RescueWake.SetTransparent(m);
                m.SetTexture("_BaseMap",texture);
                m.SetColor("_BaseColor",Color.white);
                m.renderQueue=queue;
                return m;
            }
            cloud=Sprite("Field smoke",haze,3036);
            lamp=Sprite("Signal light",halo,3037);
            // Flare light adds to the deck instead of becoming a transparent
            // cutout against the runway. Depth is still tested by the camera.
            lamp.SetFloat("_DstBlend",(float)BlendMode.One);
            lamp.SetColor(luminous,new Color(12,21,12));lamp.EnableKeyword("_EMISSION");
            return true;
        }
        static void LightSource(MeshRenderer renderer,bool strobe){
            int n=strobe?1:0;
            if(!emitters[n]){
                var shader=Shader.Find("Universal Render Pipeline/Unlit");
                bool unlit=shader&&shader.isSupported;
                var mat=new Material(unlit?shader:lamp.shader){name=strobe?"IR emitter":"Chemical tube",hideFlags=Transient};
                // Keep a real depth-tested core for close views, even when
                // the camera points nearly edge-on to the soft particle.
                var hdr=strobe?new Color(26,48,26):new Color(.49f,5.8f,.16f);
                mat.SetColor(baseColour,hdr);
                if(!unlit){mat.SetColor(luminous,hdr);mat.EnableKeyword("_EMISSION");}
                emitters[n]=mat;bulbs[n]=new Shape(false).LensMesh(strobe);
            }
            renderer.sharedMaterial=emitters[n];
            renderer.GetComponent<MeshFilter>().sharedMesh=bulbs[n];
        }
        static AudioClip Vent(){
            if(hiss)return hiss;
            // A short filtered non-tonal loop with a soft seam. Mix through
            // Nuclear Option's own effects bus, local and close to the can.
            var wave=new float[32768];
            var random=new System.Random(773);
            float pressure=0,low=0;
            for(int i=0;i<wave.Length;i++){
                float n=(float)random.NextDouble()-.5f;
                pressure+=.66f*(n-pressure);low+=.105f*(pressure-low);
                float edge=Clamp01(Min(i,wave.Length-1-i)*.01f);
                wave[i]=(pressure-low)*edge*(.88f+.09f*Sin(.0011f*i)+.073f*Sin(.009f*i));
            }
            hiss=AudioClip.Create("Signal can / vent",wave.Length,1,22050,false);
            hiss.SetData(wave,0);return hiss;
        }
        static void ClearMarkers(){
            if(plumes.Count!=0)RenderPipelineManager.beginCameraRendering-=FaceSmoke;
            plumes.Clear();
            for(int i=0;i<markers.Count;i++)markers[i].view?.Destroy();
            while(views.Count>0)views.Pop().Destroy();
            markers.Clear();downwash.Clear();rotorDue=0;nextMarker=0;hissing=0;
            if(hiss)U.Destroy(hiss);hiss=null;
            if(haze)U.Destroy(haze);if(halo)U.Destroy(halo);
            if(cloud)U.Destroy(cloud);if(lamp)U.Destroy(lamp);
            cloud=lamp=null;haze=halo=null;
            for(int i=0;i<2;i++){
                if(bulbs[i])U.Destroy(bulbs[i]);if(emitters[i])U.Destroy(emitters[i]);
                bulbs[i]=null;emitters[i]=null;
            }
        }
        static void Render(Flight f,float now,float dt){
            var manager=CameraStateManager.i;
            var cam=manager?manager.mainCamera:null;
            var lens=cam?cam.transform:null;
            V eye=lens?lens.position:V.zero;
            Q frame=lens?lens.rotation:Q.identity;
            bool night=FieldView.Night;
            var side=cam?LocalSight(now):null;
            for(int i=markers.Count-1;i>=0;i--){
                var e=markers[i];
                float elapsed=now-e.released,age=elapsed-e.duration;
                if(elapsed<0||e.cocked)continue;
                bool expired=age>=e.Life;
                if(expired||!cam||!e.side&&AirNetwork.Authority||Hidden(side,e)){
                    e.view?.Store();e.view=null;
                    if(expired||!e.side&&AirNetwork.Authority)markers.RemoveAt(i);
                    continue;
                }
                V pos=e.Point(elapsed);
                float visible=e.tool==Smoke?4250:e.tool==Infrared&&night?1900:e.tool==Chem?360:105;
                float distance=(eye-pos).sqrMagnitude;
                if(distance>visible*visible){
                    e.view?.Store();e.view=null;continue;
                }
                if(!e.castSound){
                    e.castSound=true;
                    if(age<0&&elapsed<.22f)f.sound?.Cue(Noise.Sling,null,e.origin.ToLocalPosition(),.228f,15,(int)e.serial,true);
                }
                if(!e.sounded&&age>=0){
                    e.sounded=true;
                    if(age<.15f)f.sound?.Cue(e.tool==Chem?Noise.Shell:Noise.Touch,null,pos,e.tool==Smoke?.31f:.21f,24,(int)e.serial,true);
                }
                if(!e.lit&&age>=.32f){
                    e.lit=true;
                    if(age<.49f&&e.tool==Smoke)f.sound?.Cue(Noise.Release,null,pos,.48f,53,(int)e.serial,true);
                }
                if(e.view==null){
                    if(!PrepareFX())continue;
                    e.view=views.Count==0?new MarkerView():views.Pop();
                    e.view.Wake(e);
                }
                e.view.Draw(e,pos,eye,frame,now,dt,age,Sqrt(distance),night);
            }
            if(markers.Count==0)downwash.Clear();
        }
        static V Wash(V pos,float now){
            if(now>=rotorDue){
                rotorDue=now+.326f;downwash.Clear();
                var planes=UnitRegistry.allAircraft;
                for(int i=0;i<planes.Count;i++){
                    var a=planes[i];
                    if(!a||a.disabled||a.radarAlt>48||!a.rb||a.speed>75)continue;
                    if(a.GetAircraftParameters().verticalLanding)downwash.Add(a);
                }
            }
            V force=V.zero;
            for(int i=0;i<downwash.Count;i++){
                var a=downwash[i];if(!a||a.disabled)continue;
                V d=pos-a.transform.position;
                if(d.y>3||d.y< -49)continue;
                float height=-d.y;
                d.y=0;
                float radius=Clamp(a.maxRadius*2.25f,16,33)+height*.45f;
                float effect=(1-Person.E(.42f*radius,radius,d.magnitude))*(1-Person.E(9,48,height));
                if(effect<=0)continue;
                force+=(d.normalized*7.8f-V.up*1.45f)*(a.IsLanded()?.36f:1)*effect;
            }
            return V.ClampMagnitude(force,9);
        }
        internal sealed class MarkerView {
            const int Particles=38;
            readonly GameObject root;
            readonly Mesh batch;
            internal readonly MeshRenderer renderer;
            MeshRenderer bulb;
            readonly MaterialPropertyBlock color=new MaterialPropertyBlock();
            readonly V[] points=new V[Particles*4];
            readonly UV[] uv=new UV[Particles*4];
            readonly int[] indices=new int[Particles*6];
            internal Transform device;
            AudioSource audio;
            bool playing;
            int previous;
            byte current;
            float drawAt,weatherAt;
            V drift,breeze,wake,pressure;
            Q facing,launch;
            V handOffset;
            float blendTime;
            internal MarkerView(){
                root=new GameObject("Signal / particles"){hideFlags=HideFlags.DontSave};
                batch=new Mesh{name="Signal particles",hideFlags=Transient};
                batch.MarkDynamic();
                var normals=new V[points.Length];
                for(int i=0;i<Particles;i++){
                    int p=4*i,k=6*i;
                    indices[k]=p;indices[k+1]=p+1;indices[k+2]=p+2;
                    indices[k+3]=p;indices[k+4]=p+2;indices[k+5]=p+3;
                    for(int j=0;j<4;j++)normals[p+j]=V.up;
                }
                batch.vertices=points;batch.normals=normals;batch.uv=uv;
                batch.bounds=new Bounds(V.up*4,new V(180,44,180));
                root.AddComponent<MeshFilter>().sharedMesh=batch;
                renderer=root.AddComponent<MeshRenderer>();
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                renderer.receiveShadows=false;renderer.enabled=false;
                renderer.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            }
            internal void Wake(Marker m){
                current=m.tool;root.SetActive(true);
                // Keep the original collision arc, landing point and sounds.
                // Only blend the visible prop for the first metre of flight.
                blendTime=0;
                if(Time.time-m.released<.106f&&FieldControl.Handoff(m,out handOffset,out launch))
                    blendTime=Min(.104f,m.duration);
                else launch=Q.Euler(0,Atan2(m.velocity.x,m.velocity.z)*Rad2Deg,0);
                drawAt=weatherAt=0;
                renderer.sharedMaterial=current==Smoke?cloud:lamp;
                color.Clear();drift=breeze=wake=pressure=V.zero;
                if(current==Smoke){
                    if(plumes.Count==0)RenderPipelineManager.beginCameraRendering+=FaceSmoke;
                    plumes.Add(this);
                    Color tint=smokeTint[m.colour];tint.a=.76f;
                    color.SetColor(baseColour,tint);
                }else{
                    color.SetColor(baseColour,current==Infrared?new Color(5,10,5):new Color(.41f,1,.17f));
                    color.SetColor(luminous,current==Infrared?new Color(13,24,13):new Color(.17f,1.6f,.061f));
                    if(bulb)LightSource(bulb,current==Infrared);
                }
                renderer.SetPropertyBlock(color);
            }
            internal void Store(){
                if(current==Smoke&&plumes.Remove(this)&&plumes.Count==0)
                    RenderPipelineManager.beginCameraRendering-=FaceSmoke;
                Silence();
                if(bulb)bulb.enabled=false;
                if(device)Recycle(current,device);
                device=null;
                if(root){renderer.enabled=false;root.SetActive(false);views.Push(this);}
                else if(batch)U.Destroy(batch);
            }
            internal void Destroy(){
                if(device)U.Destroy(device.gameObject);
                if(root)U.Destroy(root);if(batch)U.Destroy(batch);
            }
            internal void Silence(){
                if(!playing)return;
                if(audio)audio.Stop();hissing=Max(0,hissing-1);playing=false;
            }
            void Sound(float age,float distance){
                if(distance>29||age<.32f||age>30||Time.timeScale<=0||AudioListener.pause){Silence();return;}
                if(!playing){
                    if(hissing>=4||!SoundManager.i)return;
                    if(!audio){
                        audio=root.AddComponent<AudioSource>();audio.loop=true;audio.playOnAwake=false;
                        audio.outputAudioMixerGroup=SoundManager.i.EffectsMixer;
                        audio.priority=181;audio.spatialBlend=1;audio.dopplerLevel=0;
                        audio.rolloffMode=AudioRolloffMode.Logarithmic;audio.minDistance=1.7f;audio.maxDistance=32;
                        audio.clip=Vent();
                    }
                    audio.Play();hissing++;playing=true;
                }
                audio.volume=.42f*Person.E(.32f,.74f,age)*(1-Person.E(24,30,age))*(1-Person.E(20,29,distance));
            }
            internal void Face(Q frame){
                // Allow four degrees of ordinary camera motion between
                // scheduled mesh uploads. Only the diagonal offsets turn.
                if(!renderer||!renderer.enabled||previous==0||Abs(Q.Dot(frame,facing))>.99939f)return;
                var turn=frame*Q.Inverse(facing);
                for(int k=0;k<previous*4;k+=4){
                    V centre=(points[k]+points[k+2])*.5f;
                    V a=turn*(points[k]-centre),b=turn*(points[k+1]-centre);
                    points[k]=centre+a;points[k+1]=centre+b;
                    points[k+2]=centre-a;points[k+3]=centre-b;
                }
                facing=frame;
                batch.SetVertices(points,0,points.Length,MeshUpdateFlags.DontRecalculateBounds);
            }
            Q Tumble(byte tool,float t){
                // Rotate about a fixed axis. The small wand turns end over
                // end faster than the squat beacon, which is tossed upright.
                float rate=tool==Smoke?423:tool==Chem?587:256;
                return launch*Q.AngleAxis(rate*t,tool==Smoke?new V(.96f,.12f,-.25f):new V(-.71f,.17f,.68f));
            }
            internal void Draw(Marker m,V point,V eye,Q frame,float now,float dt,float age,float distance,bool night){
                root.transform.position=point;
                if(distance<93){
                    if(!device){
                        device=Borrow(m.tool,root.transform);
                        if(device&&m.tool==Smoke)Band(device,m.colour,0);
                    }
                    if(device){
                        if(age<0){
                            float flight=Max(0,now-m.released);
                            V shift=flight<blendTime?handOffset*(1-SmoothStep(0,1,flight/blendTime)):V.zero;
                            device.SetLocalPositionAndRotation(shift,Tumble(m.tool,flight));
                        }
                        else{
                            var rest=m.tool==Infrared?V.up:V.right;
                            float lift=m.tool==Smoke?.033f:m.tool==Infrared?.052f:.0084f;
                            Q place=Q.AngleAxis(21*m.serial,m.normal)*Q.FromToRotation(rest,m.normal);
                            // Dampen the last rotation into contact without
                            // moving the simulated landing point or emitter.
                            if(age<.124f){
                                float settle=SmoothStep(0,1,age/.124f);
                                place=Q.Slerp(Tumble(m.tool,m.duration),place,settle);
                                lift=Lerp(.038f,lift,settle);
                            }
                            device.SetLocalPositionAndRotation(m.normal*lift,place);
                        }
                    }
                }else if(device){Recycle(m.tool,device);device=null;}
                if(m.tool==Smoke)Sound(age,distance);
                float pulse=Repeat(age,1.08f);
                bool visible=age>=0&&(m.tool==Smoke?age>=.31f:m.tool==Chem||night&&(pulse<.094f||pulse>.184f&&pulse<.257f));
                if(visible&&m.tool!=Smoke&&device){
                    if(!bulb){
                        var g=new GameObject("Signal / lamp"){hideFlags=HideFlags.DontSave};
                        g.transform.SetParent(root.transform,false);g.AddComponent<MeshFilter>();
                        bulb=g.AddComponent<MeshRenderer>();
                        bulb.shadowCastingMode=ShadowCastingMode.Off;bulb.receiveShadows=false;
                        bulb.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
                        LightSource(bulb,m.tool==Infrared);
                    }
                    bulb.transform.SetLocalPositionAndRotation(device.localPosition,device.localRotation);
                    bulb.enabled=true;
                }else if(bulb)bulb.enabled=false;
                if(!visible){renderer.enabled=false;return;}
                if(renderer.enabled&&now<drawAt)return;
                drawAt=now+(distance>1200?.122f:distance>260?.063f:.033f);
                int n=0;
                if(m.tool==Smoke){
                    // The wind can carry the top of the column well away
                    // from the can. Face every puff parallel to the screen.
                    facing=frame;
                    V right=frame*V.right,up=frame*V.up;
                    if(now>=weatherAt){
                        breeze=LevelInfo.i?LevelInfo.i.GetWind(m.end)*.56f:V.zero;
                        pressure=Wash(point,now);
                        breeze.y=Clamp(breeze.y,-1.34f,.41f);
                        breeze=V.ClampMagnitude(breeze,10);
                        if(weatherAt==0)drift=breeze;
                        weatherAt=now+.202f;
                    }
                    drift=V.Lerp(drift,breeze,.16f);
                    wake=V.Lerp(wake,pressure,.21f);
                    float elapsed=age-.31f;
                    int skip=distance>1250?3:distance>490?2:1;
                    for(int i=0;i<Particles;i+=skip){
                        float t=Repeat(elapsed-i*(7.4f/Particles),7.4f);
                        if(t>elapsed+.001f||elapsed-t>30)continue;
                        float u=Clamp01(t/7.4f),seed=i*13.13f+m.serial*2.36f;
                        float angle=.86f*t+seed;
                        float size=(.346f+3.2f*Person.E(0,3.9f,t)+u*2.51f)*(1+.139f*Sin(seed))*(1+.14f*(skip-1));
                        V wobble=new V(Sin(angle*.79f),.31f*Sin(angle*1.4f),Cos(angle))*(.071f+.31f*t);
                        // Rotor wash fans out the low part of the column.
                        // Older billows aloft keep following the crosswind.
                        V spread=wake*(Min(t,1.47f)*(1-u)*(1-u));
                        V delta=spread+drift*(t*(.42f+.55f*u))+V.up*(.105f+t*(1.44f+.21f*u))+wobble;
                        delta.y=Max(.121f,delta.y);
                        float opacity=(1-Person.E(.24f,1,u))*(1-Person.E(24,30,elapsed-t));
                        int tile=RoundToInt(15*Clamp01(opacity));
                        if(tile==0)continue;
                        float c=Cos(angle),s=Sin(angle);
                        V x=right*c+up*s,y=up*c-right*s;
                        Quad(n++,delta,x*size,y*(size*.91f),tile);
                    }
                }else{
                    V forward=(point-eye).normalized;
                    V right=V.Cross(V.up,forward).normalized;
                    if(right.sqrMagnitude<.1f)right=V.right;
                    V up=V.Cross(forward,right);
                    float width=m.tool==Infrared?Max(.096f,distance*.0052f):Max(.037f,distance*.00225f);
                    Quad(n++,m.normal*(m.tool==Infrared?.105f:.014f)-.01f*forward,right*width,up*width,-1);
                }
                if(n==0){renderer.enabled=false;return;}
                batch.SetVertices(points,0,points.Length,MeshUpdateFlags.DontRecalculateBounds);
                batch.SetUVs(0,uv);
                if(previous!=n){
                    previous=n;batch.SetTriangles(indices,0,n*6,0,false);
                }
                renderer.enabled=true;
            }
            void Quad(int n,V p,V x,V y,int tile){
                int k=n*4;
                points[k]=p-x-y;points[k+1]=p-x+y;points[k+2]=p+x+y;points[k+3]=p+x-y;
                UV bottom=tile<0?UV.zero:new UV((tile%4+.015f)*.25f,(tile/4+.015f)*.25f);
                float size=tile<0?1:.2425f;
                uv[k]=bottom;uv[k+1]=bottom+UV.up*size;uv[k+2]=bottom+UV.one*size;uv[k+3]=bottom+UV.right*size;
            }
        }
    }
}
