Shader "LittleOwl/Round canopy" {
Properties {
    [PerRendererData] _Deployment("Stretch fill settle seed",Vector)=(1,1,0,0)
    [PerRendererData] _Slope("Landing plane",Vector)=(0,0,0,0)
}
SubShader {
    Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
    ZWrite On
    Cull Off
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
    UNITY_INSTANCING_BUFFER_START(Fabric)
        UNITY_DEFINE_INSTANCED_PROP(float4,_Deployment)
        UNITY_DEFINE_INSTANCED_PROP(float4,_Slope)
    UNITY_INSTANCING_BUFFER_END(Fabric)
    struct ClothIn {
        float3 base : POSITION;
        float3 n : NORMAL;
        float2 uv : TEXCOORD0;
        UNITY_VERTEX_INPUT_INSTANCE_ID
    };
    struct Surface {
        float4 position : SV_POSITION;
        float3 world : TEXCOORD0;
        half3 n : TEXCOORD1;
        float2 uv : TEXCOORD2;
        half fog : TEXCOORD3;
        half wear : TEXCOORD4;
        half fade : TEXCOORD5;
        UNITY_VERTEX_OUTPUT_STEREO
    };
    float3 cloth(float3 rest, float theta,float polar, float4 d,float4 plane){
        float f=d.y, slack=d.z;
        float t=_Time.y+d.w;
        float st,ct;
        sincos(theta,st,ct);
        // The tape stays on the same meridian. The rim tightens as the skirt
        // spreads while the spill-hole remains open during full inflation.
        float p=sin(3*theta+t*1.59)+.31*sin(7*theta-t*2.96);
        float width=(.041+.959*f)*(1+.01*p);
        float hem=lerp(7.277,5.63,f*f)+p*.059*f;
        float3 q=float3(rest.x*width,hem+(rest.y-5.63)*lerp(1.35,1,f),rest.z*width);
        float open=saturate((d.x-.32)/.68);
        q.y*=lerp(.045,1,d.x);
        q.xz*=lerp(.22,1,open);
        q.x+=(1-f)*open*sin(t*3.07+q.y*1.03)*.18;
        q.z+=(1-f)*open*cos(t*3+q.y*.78)*.17;
        float k=saturate(slack*1.43-.23*polar+.02*p*slack);
        float3 fallen;
        float r=length(rest.xz);
        fallen.x=rest.x*.816+.43*ct*sin(r*2.71);
        fallen.z=6.02+rest.z*.73+1.26*(1-polar)+.22*p;
        float crease=sin(theta*14+3*polar);
        fallen.y=.032+dot(fallen.xz,plane.xy)+(.075+.10*abs(p))*(1.1-.45*polar)
            +.066*crease+.021*sin(r*14+t);
        q.y*=1-.4*slack*slack;
        q.z+=slack*(q.y*.7+1.27);
        q=lerp(q,fallen,k*k*(3-2*k));
        return q;
    }
    Surface Fold(ClothIn v){
        Surface o=(Surface)0;
        UNITY_SETUP_INSTANCE_ID(v);
        UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
        float4 d=UNITY_ACCESS_INSTANCED_PROP(Fabric,_Deployment);
        float4 plane=UNITY_ACCESS_INSTANCED_PROP(Fabric,_Slope);
        float theta=v.uv.x*.22439947526;
        float3 pos;
        float3 n=v.n;
        if(v.uv.y<0) {
            // Lines use the same animated rim vertex as the shell. Hand straps
            // gather in two bundles with slack once the load is on the ground.
            float side=cos(theta)>=0?1:-1;
            float3 yoke=float3(side*.143,-.016,.001);
            float3 ring=float3(side*.284,.495,.166);
            float3 rim=float3(4.754*cos(theta),5.63,4.754*sin(theta));
            float3 farEnd=cloth(rim,theta,1,d,plane);
            ring=lerp(yoke,ring,saturate(d.x*3.4));
            ring=lerp(ring,float3(side*.24,.027,.69),d.z);
            float u=-v.uv.y-1;
            if(u<0)pos=lerp(yoke,ring,1+u*2);
            else{
                pos=lerp(ring,farEnd,u);
                float sag=sin(u*PI);
                pos.x+=sag*((1-d.y)*.166*sin(theta*3+u*4)+.32*d.z*side);
                pos.y-=sag*(.024+.155*(1-d.y)+d.z*.8);
                pos.y=max(pos.y,lerp(-.43,.03+dot(pos.xz,plane.xy),saturate(1.64*d.z)));
            }
            float3 local=TransformWorldToView(TransformObjectToWorld(pos));
            float diameter=max(.00001,length(v.base));
            float pixel=2*abs(local.z)/max(1,_ScreenParams.y*abs(UNITY_MATRIX_P._m11));
            // Give subpixel lines a stable coverage. Stop widening them before
            // they turn into cables when a player pulls the camera way back.
            pos+=v.base*clamp(pixel*.82/diameter,1,3.6);
        }else{
            pos=cloth(v.base,theta,v.uv.y,d,plane);
            n.y=lerp(n.y*.225,n.y,d.y);
            n=normalize(lerp(n,float3(n.x*.7,.86,n.z*.64),d.z));
        }
        o.world=TransformObjectToWorld(pos);
        o.position=TransformWorldToHClip(o.world);
        o.fog=ComputeFogFactor(o.position.z);
        o.n=TransformObjectToWorldNormal(n);
        o.uv=v.uv;
        o.wear=.958+.048*sin(d.w*12.456);
        o.fade=plane.w;
        return o;
    }
    void keepSilk(Surface i){
        [branch] if(i.fade>.00001){
            float gate=frac(52.9821*frac(dot(floor(i.position.xy),float2(.06711056,.00583715))));
            clip(gate-i.fade);
        }
    }
    half4 nullSurface(Surface i):SV_Target{keepSilk(i);return 0;}
    ENDHLSL
    Pass {
        Name "Shell"
        Tags { "LightMode"="UniversalForwardOnly" }
        HLSLPROGRAM
        #pragma target 4.5
        #pragma vertex Fold
        #pragma fragment Shade
        #pragma multi_compile_instancing
        #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
        #pragma multi_compile_fog
        half4 Shade(Surface i):SV_Target{
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
            keepSilk(i);
            half3 n=normalize(i.n);
            float2 q=i.uv;
            float2 dw=max(fwidth(q),.00001);
            half3 view=GetWorldSpaceNormalizeViewDir(i.world);
            half underneath=step(dot(view,n),0);
            half3 normal=underneath? -n:n;
            half3 base;
            float trans;
            if(q.y<0){
                base=q.y> -1?half3(.044,.051,.041):half3(.060,.067,.057);
                trans=.04;
            }else{
                float gore=floor(q.x);
                float x=abs(frac(q.x+.5)-.5);
                float count=lerp(.061,.0098,saturate(q.y*2.2));
                float seam=1-smoothstep(max(0,count-dw.x*.48),count+dw.x*.58,x);
                float web=1-smoothstep(.0014,.005+dw.y*.53,abs(frac(q.y*7+.016)-.5)*.14285);
                float edge=min(q.y,1-q.y);
                float trim=1-smoothstep(.010,.015+dw.y*.73,edge);
                float sheen=.027*sin(gore*12.97)+.03*cos(gore*2.135+q.y*6);
                float fold=1-saturate(x*3.75);
                float wrinkle=sin(13*q.x+61*q.y+sin(q.x*4))*cos(22*q.y+gore);
                float clothTone=(.89+sheen-.21*fold+.037*wrinkle+.14*sin(PI*q.y))*i.wear;
                base=half3(.163,.196,.114)*clothTone;
                base*=1-.22*web;
                base=lerp(base,half3(.027,.038,.022),max(seam,trim));
                trans=(.19+underneath*.47)*(1-.82*max(seam,trim))*(1-.17*web);
            }
            Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
            half direct=dot(normal,sun.direction);
            half scatter=saturate(dot(-view,sun.direction));
            half3 ambient=max(0,SampleSH(normal))+.28*trans*SampleSH(-normal);
            half3 light=ambient+sun.color*sun.shadowAttenuation*
                (.28*saturate(direct+.17)+.48*saturate(direct)+trans*(.21+.53*saturate(-direct)+.31*scatter*scatter));
            return half4(MixFog(base*light,i.fog),1);
        }
        ENDHLSL
    }
    Pass {
        Name "DepthOnly"
        Tags { "LightMode"="DepthOnly" }
        ColorMask R
        HLSLPROGRAM
        #pragma target 4.5
        #pragma multi_compile_instancing
        #pragma vertex Fold
        #pragma fragment nullSurface
        ENDHLSL
    }
    Pass {
        Name "ShadowCaster"
        Tags { "LightMode"="ShadowCaster" }
        ColorMask 0
        HLSLPROGRAM
        #pragma target 4.5
        #pragma multi_compile_instancing
        #pragma vertex shadow
        #pragma fragment nullSurface
        Surface shadow(ClothIn v) {
            Surface o=Fold(v);
            o.position=ApplyShadowClamping(o.position);
            return o;
        }
        ENDHLSL
    }
    Pass {
        Name "DepthNormals"
        Tags { "LightMode"="DepthNormals" }
        HLSLPROGRAM
        #pragma target 4.5
        #pragma multi_compile_instancing
        #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
        #pragma vertex Fold
        #pragma fragment depthnormal
        half4 depthnormal(Surface i):SV_Target{
            keepSilk(i);
            half3 n=normalize(i.n);
            if(dot(GetWorldSpaceNormalizeViewDir(i.world),n)<0)n=-n;
            #ifdef _GBUFFER_NORMALS_OCT
                float2 uv=PackNormalOctQuadEncode(n);
                return half4(PackFloat2To888(saturate(uv*.5+.5)),0);
            #else
                return half4(n,0);
            #endif
        }
        ENDHLSL
    }
}
FallBack Off
}
