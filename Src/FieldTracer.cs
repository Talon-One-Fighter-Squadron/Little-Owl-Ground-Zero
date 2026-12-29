using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using U=UnityEngine.Object;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal static partial class FieldControl {
        // Called only for a confirmed round from this player's current soldier.
        internal static void SeeRound(BulletSim sim,V origin){
            if(view!=null&&FieldView.Active&&sim&&ReferenceEquals(local?.simulation,sim))
                view.WatchRound(sim,view.MuzzleOffset(origin));
        }
    }

    // Looking straight down a very thin stock tracer makes it almost invisible.
    // Add a warm, depth-tested point on the travelling round for this eye only.
    // Do not change Bullet.tracer: its presence also affects native ricochets.
    internal sealed partial class FieldArms {
        const int MaxTraces=8;
        static AccessTools.FieldRef<BulletSim,List<BulletSim.Bullet>> shotsInFlight;
        static Camera traceOptic;
        static Mesh streaks;
        static MeshRenderer traceBatch;
        static int traceFrame=-1;
        static Material tracer;
        static Texture2D spark;
        static bool attemptedTraces;
        static V[] corners;
        BulletSim.Bullet[] live;
        int liveCount,traceWarmFrames;

        // Use the same streamed world renderer as the other small effects.
        // Exclude the aircraft feeds and never carry a draw into another frame.
        static void TraceCamera(ScriptableRenderContext context,Camera camera){
            if(!traceBatch)return;
            bool show=traceFrame==Time.frameCount&&FieldControl.Active&&(camera==FieldView.Lens||camera==traceOptic);
            if(traceBatch.enabled!=show)traceBatch.enabled=show;
        }
        static void ReleaseTraces(){
            RenderPipelineManager.beginCameraRendering-=TraceCamera;
            if(traceBatch){traceBatch.enabled=false;U.Destroy(traceBatch.gameObject);}
            traceBatch=null;traceFrame=-1;
            if(streaks)U.Destroy(streaks);
            if(tracer)U.Destroy(tracer);
            if(spark)U.Destroy(spark);
            streaks=null;tracer=null;spark=null;corners=null;
            shotsInFlight=null;attemptedTraces=false;
        }
        bool PrepareTraces(){
            if(attemptedTraces)return streaks&&traceBatch&&tracer&&shotsInFlight!=null;
            attemptedTraces=true;
            try{
                var shader=Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if(!shader||!shader.isSupported)shader=Shader.Find("Universal Render Pipeline/Unlit");
                bool lit=!shader||!shader.isSupported;
                if(lit)shader=Shader.Find("Universal Render Pipeline/Lit");
                if(!shader||!shader.isSupported)return false;
                shotsInFlight=AccessTools.FieldRefAccess<BulletSim,List<BulletSim.Bullet>>("bullets");
                if(shotsInFlight==null)return false;
                const int n=32;
                spark=new Texture2D(n,n,TextureFormat.RGBA32,false,true){
                    name="Field / tracer",wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};
                var pixels=new Color32[n*n];
                for(int j=0;j<n;j++)for(int i=0;i<n;i++){
                    float u=(i-15.5f)/15.5f,v=(j-15.5f)/15.5f,d=u*u+v*v;
                    float a=Clamp01(1.08f*Exp(-6.1f*d)+.09f*Exp(-4*d)-.006f);
                    float hot=Exp(-6f*d);
                    pixels[j*n+i]=new Color32(255,(byte)(108+147*hot),(byte)(35+220*hot),(byte)(a*255));
                }
                spark.SetPixels32(pixels);spark.Apply(false,true);
                tracer=new Material(shader){name="Field / tracer",hideFlags=HideFlags.HideAndDontSave};
                tracer.SetOverrideTag("RenderType","Transparent");
                tracer.SetFloat("_Surface",1);tracer.SetFloat("_Blend",0);
                tracer.SetFloat("_ZWrite",0);tracer.SetFloat("_Cull",(float)CullMode.Off);
                tracer.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
                tracer.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
                tracer.SetFloat("_SrcBlendAlpha",1);
                tracer.SetFloat("_DstBlendAlpha",(float)BlendMode.OneMinusSrcAlpha);
                tracer.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                foreach(var pass in new[]{"ShadowCaster","DepthOnly","DepthNormals","MotionVectors"})
                    tracer.SetShaderPassEnabled(pass,false);
                tracer.SetTexture("_BaseMap",spark);
                tracer.SetVector("_BaseColor",new Vector4(2.24f,.88f,.25f,.88f));
                if(lit){
                    tracer.SetTexture("_EmissionMap",spark);
                    tracer.SetColor("_EmissionColor",new Color(.85f,.4f,.14f));
                    tracer.EnableKeyword("_EMISSION");
                }
                tracer.renderQueue=3038;
                corners=new V[MaxTraces*4];
                var normals=new V[corners.Length];var uv=new Vector2[corners.Length];
                var colors=new Color32[corners.Length];
                var indices=new int[MaxTraces*6];
                for(int i=0;i<MaxTraces;i++){
                    int v=i*4,p=i*6;
                    uv[v]=Vector2.zero;uv[v+1]=Vector2.up;uv[v+2]=Vector2.one;uv[v+3]=Vector2.right;
                    normals[v]=normals[v+1]=normals[v+2]=normals[v+3]=V.up;
                    colors[v]=colors[v+1]=colors[v+2]=colors[v+3]=Color.white;
                    indices[p]=v;indices[p+1]=v+1;indices[p+2]=v+2;
                    indices[p+3]=v;indices[p+4]=v+2;indices[p+5]=v+3;
                }
                streaks=new Mesh{name="Field / tracer batch",hideFlags=HideFlags.HideAndDontSave};
                streaks.MarkDynamic();streaks.vertices=corners;streaks.normals=normals;
                streaks.uv=uv;streaks.colors32=colors;streaks.triangles=indices;
                var go=new GameObject("Field / tracers"){hideFlags=HideFlags.HideAndDontSave,layer=root.gameObject.layer};
                go.AddComponent<MeshFilter>().sharedMesh=streaks;
                traceBatch=go.AddComponent<MeshRenderer>();
                traceBatch.enabled=false;
                traceBatch.sharedMaterial=tracer;
                traceBatch.shadowCastingMode=ShadowCastingMode.Off;
                traceBatch.receiveShadows=false;
                traceBatch.lightProbeUsage=LightProbeUsage.Off;
                traceBatch.reflectionProbeUsage=ReflectionProbeUsage.Off;
                traceBatch.allowOcclusionWhenDynamic=false;
                traceBatch.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
                RenderPipelineManager.beginCameraRendering+=TraceCamera;
                return true;
            }catch(System.Exception ex){
                ReleaseTraces();attemptedTraces=true;
                LittleOwl.Log.LogWarning("Infantry tracer: "+ex.Message);
                return false;
            }
        }
        // The camera weapon bobs independently of the replicated world rig.
        // Capture only the firing pose. Never drag an old shot with the gun.
        V[] muzzleOffsets;
        internal V MuzzleOffset(V origin){
            var gun=props[0];
            if(!gun||!gun.gameObject.activeInHierarchy)return V.zero;
            V delta=gun.TransformPoint(kit.Barrel(who.stores.shots))-origin;
            return delta.sqrMagnitude<.36f?delta:V.zero;
        }
        internal void WatchRound(BulletSim sim,V offset=default){
            if(!PrepareTraces())return;
            var all=shotsInFlight(sim);
            if(all==null||all.Count==0)return;
            var round=all[all.Count-1];
            if(!round.active||round.impacted)return;
            if(live==null){live=new BulletSim.Bullet[MaxTraces];muzzleOffsets=new V[MaxTraces];}
            if(liveCount<MaxTraces){muzzleOffsets[liveCount]=offset;live[liveCount++]=round;return;}
            // A sustained belt can outlive the display budget. Prefer the
            // freshest rounds without retiring any native projectile.
            int oldest=0;
            for(int i=1;i<MaxTraces;i++)
                if(!live[i].active||live[i].destructTimer<live[oldest].destructTimer)oldest=i;
            live[oldest]=round;muzzleOffsets[oldest]=offset;
        }
        internal void StepTraces(V eye,Q rotation,float fov,V drift=default){
            if(liveCount==0){
                // Keep the first-person mesh, texture and bullet accessor off
                // both the equip frame and trigger. WatchRound still prepares
                // them on demand if a shot arrives before the third idle frame.
                if(!attemptedTraces&&++traceWarmFrames==3&&root)PrepareTraces();
                return;
            }
            var cam=FieldView.Lens;
            if(!cam||!streaks||!tracer||!traceBatch||!who.simulation||FieldView.Blocked){
                System.Array.Clear(live,0,liveCount);liveCount=0;return;
            }
            V front=rotation*V.forward,up=rotation*V.up;
            // Interpolate inside the segment the game has already checked.
            // No prediction past a wall, physics queries or extra simulation.
            float dt=Time.fixedDeltaTime;
            float back=Clamp(Time.fixedTime+dt-Time.time,0,dt);
            float angle=depthRatio*Tan(fov*.5f*Deg2Rad)*(kit.job==Job.Grenadier?.0065f:.0062f);
            int vertex=0;
            for(int i=liveCount-1;i>=0;i--){
                var shot=live[i];
                if(!shot.active||shot.impacted){
                    live[i]=live[--liveCount];muzzleOffsets[i]=muzzleOffsets[liveCount];live[liveCount]=null;continue;
                }
                V v=shot.velocity,at=shot.position.ToLocalPosition()-eye-v*back;
                float z=V.Dot(at,front);
                if(z<1f)continue;
                // Bridge muzzle parallax over the first few metres only.
                // Correct lateral screen position, never depth or collision.
                v-=drift;
                if(z<13f){
                    V delta=muzzleOffsets[i];
                    delta-=front*V.Dot(delta,front);
                    float t=(13f-z)/12f;
                    at+=delta*(t*t*(3-2*t));
                    v-=delta*(.5f*t*(1-t)*V.Dot(v,front));
                }
                // Let the point recede instead of leaving full-size lights
                // on the horizon when the shooter pans across a burst.
                float width=z*angle;
                float radius=Min(.82f,width+Min(.002f,width*.15f))/(1+z*.0015f);
                // Only the transverse component produces a short streak.
                // A head-on shot remains round even at a low frame rate.
                V motion=v-at*(V.Dot(v,front)/z);
                float speed=motion.magnitude;
                V axis=speed>.001f?motion/speed:up;
                float smear=Min(radius*1.8f,speed*.0016f);
                V across=V.Cross(axis,front)*radius,along=axis*(radius+smear);
                at-=axis*smear;
                corners[vertex++]=at-across-along;corners[vertex++]=at-across+along;
                corners[vertex++]=at+across+along;corners[vertex++]=at+across-along;
            }
            if(vertex==0)return;
            // A single upload and draw, only for the current first-person
            // camera. Unused triangles collapse to zero area.
            System.Array.Clear(corners,vertex,corners.Length-vertex);
            streaks.SetVertices(corners,0,corners.Length,MeshUpdateFlags.DontRecalculateBounds);
            streaks.RecalculateBounds();
            traceBatch.transform.position=eye;
            traceFrame=Time.frameCount;
            if(!traceBatch.enabled)traceBatch.enabled=true;
        }
    }
}
