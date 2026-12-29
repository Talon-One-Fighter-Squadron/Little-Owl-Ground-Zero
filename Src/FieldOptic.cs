using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static UnityEngine.Mathf;
using U=UnityEngine.Object;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using P=UnityEngine.Vector2;

namespace AH16N.Airborne {
    internal sealed partial class FieldArms {
        // Only the locally held rifle owns a feed. Nothing is allocated on
        // an AI, on an open sight, or before the first raise of this rifle.
        Transform ocular;
        Camera optic,outer;
        RenderTexture picture;
        Material display;
        Mesh aperture;
        MeshRenderer window;
        Renderer[] localMeshes;
        List<Renderer> masked;
        V[] rim;
        P[] sample,scratchUV;
        bool sampled;
        bool brokenOptic,feeding;
        float baseClip,depthRatio=1;
        int requested=-1,rendered=-1;
        internal float OpticPower=>1/depthRatio;

        void BuildOptic(Camera main){
            // The shipped player strips URP/Unlit. The Owl display already
            // has a one-sample opaque pass with no lighting or extra variants.
            var shader=Shader.Find("Little Owl/Multifunction display");
            if(!shader&&Encyclopedia.Lookup!=null&&Encyclopedia.Lookup.TryGetValue(LittleOwl.Key,out var owl)&&owl&&owl.unitPrefab){
                foreach(var r in owl.unitPrefab.GetComponentsInChildren<MeshRenderer>(true))
                    if(r.name=="LB_PFD"&&r.sharedMaterial&&r.sharedMaterial.HasProperty("_Feed")){
                        shader=r.sharedMaterial.shader;break;
                    }
            }
            if(!shader||!shader.isSupported)shader=Shader.Find("Universal Render Pipeline/Unlit");
            if(!shader||!shader.isSupported||!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset))
                throw new System.NotSupportedException("No URP lens shader");
            // Limit the target to roughly the visible diameter of the glass.
            int size=Clamp(CeilToInt(main.pixelHeight*(kit.job==Job.Marksman?.73f:.49f)/64)*64,320,1024);
            picture=new RenderTexture(size,size,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB){
                name="Field / picture",hideFlags=HideFlags.DontSave,wrapMode=TextureWrapMode.Clamp,
                filterMode=FilterMode.Bilinear,useMipMap=false,autoGenerateMips=false,antiAliasing=1};
            if(!picture.Create())throw new System.InvalidOperationException("No lens texture");
            var go=new GameObject("Field / optic"){hideFlags=HideFlags.DontSave};
            go.transform.SetParent(root,false);
            optic=go.AddComponent<Camera>();
            optic.enabled=false;
            optic.targetTexture=picture;
            optic.depth=main.depth-10;
            optic.aspect=1;
            optic.allowHDR=false;optic.allowMSAA=false;
            optic.useOcclusionCulling=false;
            optic.nearClipPlane=.12f;
            optic.backgroundColor=main.backgroundColor;
            optic.clearFlags=main.clearFlags==CameraClearFlags.SolidColor?CameraClearFlags.SolidColor:CameraClearFlags.Skybox;
            var data=optic.GetUniversalAdditionalCameraData();
            data.renderPostProcessing=false;data.renderShadows=false;
            data.requiresColorTexture=false;data.requiresDepthTexture=false;
            data.volumeLayerMask=0;

            // Share the ocular's exact transform. The slight recess is in
            // mesh space so that it survives a floating world origin shift.
            const int sides=96;
            rim=new V[sides+1];sample=new P[sides+1];scratchUV=new P[sides+1];sampled=false;
            rim[0]=V.forward*.00035f;
            var tris=new int[3*sides];
            for(int j=0;j<sides;j++){
                float a=j*2*PI/sides;
                rim[j+1]=rim[0]+new V(Cos(a),Sin(a),0)*.02385f;
                tris[j*3+1]=(j+1)%sides+1;tris[j*3+2]=j+1;
            }
            aperture=new Mesh{name="Field / pupil",hideFlags=HideFlags.DontSave};
            aperture.MarkDynamic();aperture.vertices=rim;aperture.triangles=tris;
            display=new Material(shader){name="Field / image",hideFlags=HideFlags.DontSave};
            // Draw the opaque ocular after the outer camera's volumetric cloud
            // composite. Keep hardware depth testing for the rim and front sight.
            display.renderQueue=(int)RenderQueue.Transparent;
            if(display.HasProperty("_Window"))display.SetVector("_Window",Vector4.zero);
            display.SetTexture("_BaseMap",picture);display.SetColor("_BaseColor",Color.white);
            var surface=new GameObject("Field / exit image"){layer=ocular.gameObject.layer};
            surface.transform.SetParent(ocular,false);
            surface.AddComponent<MeshFilter>().sharedMesh=aperture;
            window=surface.AddComponent<MeshRenderer>();window.enabled=false;
            window.sharedMaterial=display;window.shadowCastingMode=ShadowCastingMode.Off;
            window.receiveShadows=false;window.allowOcclusionWhenDynamic=false;
            window.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            localMeshes=root.GetComponentsInChildren<Renderer>(true);
            masked=new List<Renderer>(localMeshes.Length);
        }
        void OpticFault(string why){
            brokenOptic=true;
            DisposeOptic();
            LittleOwl.Log.LogWarning("Retaining full-view rifle zoom: "+why);
        }
        // Keep the old ADS framing without magnifying the terrain outside
        // the rim. Only the local cosmetic rig changes depth. Its animation,
        // hand contacts, muzzle simulation and the world model stay intact.
        internal float OuterFov(bool rifle,float aim,float normal,float zoom){
            var main=FieldView.Lens;
            if(!rifle||!ocular||!main||aim<=0||brokenOptic||FieldView.Blocked){
                RestOptic();return zoom;
            }
            try{
                if(!optic)BuildOptic(main);
                if(!picture||!window||!picture.IsCreated()&&!picture.Create())
                    throw new System.InvalidOperationException("Lost lens target");
                if(feeding&&requested>=0&&rendered<requested&&Time.frameCount>requested)
                    throw new System.InvalidOperationException("No optic render callback");
                if(!outer){outer=main;baseClip=main.nearClipPlane;}
                depthRatio=Tan(zoom*Deg2Rad*.5f)/Tan(normal*Deg2Rad*.5f);
                root.localScale=new V(1,1,depthRatio);
                main.nearClipPlane=baseClip*depthRatio;
                return normal;
            }catch(System.Exception e){OpticFault(e.Message);return zoom;}
        }
        internal void DrawOptic(V eye,Q look,float aim){
            if(!outer)return;
            if(aim<(kit.job==Job.Marksman?.896f:.81f)||swap>0||active!=HandItem.Weapon||
               !ocular.gameObject.activeInHierarchy){StopFeed();return;}
            try{
                // Collect the ocular's camera-local pose before the depth
                // scaling. Include the moving Peregrine feed cover. One unit
                // of x/z here is one unit of zoomed view slope.
                Matrix4x4 pose=Matrix4x4.identity;
                for(var t=ocular;t!=root;t=t.parent)
                    pose=Matrix4x4.TRS(t.localPosition,t.localRotation,t.localScale)*pose;
                V center=pose.MultiplyPoint3x4(rim[0]);
                float radius=pose.MultiplyVector(V.right*.02385f).magnitude;
                if(center.z<=radius){StopFeed();return;}
                float cx=center.x/center.z,cy=center.y/center.z;
                // Frame a tight off-axis square around the lens. Project
                // each rim point back into it, so recoil moves the housing
                // over the target instead of dragging the image with it.
                float span=radius/center.z*1.045f;
                // UVs only change when the lens tilts relative to the eye.
                // Test against the last uploaded coordinates, so even slow
                // movement can never accumulate more than 1/16 texel of drift.
                bool refresh=!sampled;
                float pixelTolerance=.0625f/picture.width;
                var pending=scratchUV;
                for(int i=0;i<rim.Length;i++){
                    V p=pose.MultiplyPoint3x4(rim[i]);
                    P uv=new P(p.x/p.z-cx,p.y/p.z-cy);
                    pending[i]=uv;
                    span=Max(span,Max(Abs(uv.x),Abs(uv.y))*1.015f);
                }
                float half=.5f/span;
                for(int i=0;i<pending.Length;i++){
                    var next=new P(.5f,.5f)+pending[i]*half;
                    var delta=sample[i]-next;
                    if(Abs(delta.x)>pixelTolerance||Abs(delta.y)>pixelTolerance)refresh=true;
                    pending[i]=next;
                }
                if(refresh){
                    scratchUV=sample;sample=pending;sampled=true;
                    aperture.uv=sample;
                }
                optic.transform.SetPositionAndRotation(eye,look);
                optic.cullingMask=outer.cullingMask&~(1<<5);
                optic.farClipPlane=outer.farClipPlane;
                optic.fieldOfView=2*Rad2Deg*Atan(span);
                var projection=Matrix4x4.Perspective(optic.fieldOfView,1,optic.nearClipPlane,optic.farClipPlane);
                projection.m02=cx/span;projection.m12=cy/span;
                optic.projectionMatrix=projection;
                requested=Time.frameCount;
                if(!feeding){
                    feeding=true;traceOptic=optic;
                    RenderPipelineManager.beginCameraRendering+=BeginPicture;
                    RenderPipelineManager.endCameraRendering+=EndPicture;
                    optic.enabled=true;
                }
            }catch(System.Exception e){OpticFault(e.Message);}
        }
        void BeginPicture(ScriptableRenderContext context,Camera camera){
            if(camera!=optic)return;
            foreach(var r in localMeshes){
                if(!r||r.forceRenderingOff)continue;
                r.forceRenderingOff=true;masked.Add(r);
            }
        }
        void RestorePicture(){
            foreach(var r in masked)if(r)r.forceRenderingOff=false;
            masked.Clear();
        }
        void EndPicture(ScriptableRenderContext context,Camera camera){
            if(camera!=optic)return;
            RestorePicture();
            rendered=Time.frameCount;
            if(window&&!window.enabled)window.enabled=true;
        }
        void StopFeed(){
            if(!feeding)return;
            if(traceOptic==optic)traceOptic=null;
            RenderPipelineManager.beginCameraRendering-=BeginPicture;
            RenderPipelineManager.endCameraRendering-=EndPicture;
            RestorePicture();
            if(optic)optic.enabled=false;
            if(window)window.enabled=false;
            feeding=false;requested=rendered=-1;
        }
        internal void RestOptic(){
            StopFeed();
            if(depthRatio!=1&&root)root.localScale=V.one;
            depthRatio=1;
            if(outer)outer.nearClipPlane=baseClip;
            outer=null;
        }
        void DisposeOptic(){
            RestOptic();
            if(optic){optic.targetTexture=null;U.Destroy(optic.gameObject);}
            if(window)U.Destroy(window.gameObject);
            if(display)U.Destroy(display);
            if(aperture)U.Destroy(aperture);
            if(picture){picture.Release();U.Destroy(picture);}
            optic=null;window=null;display=null;aperture=null;picture=null;
            masked=null;localMeshes=null;rim=null;sample=null;scratchUV=null;
        }
    }
}
