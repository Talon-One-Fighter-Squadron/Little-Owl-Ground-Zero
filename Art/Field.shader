// One rigid index per vertex. Same URP finish, shadows and depth on all three mesh levels.
Shader "LittleOwl/Field equipment" {
Properties {
    [MainTexture] _BaseMap("Colour",2D)="white" {}
    [MainColor] _BaseColor("Tint",Color)=(1,1,1,1)
    _MetallicGlossMap("Finish",2D)="white" {}
    _Smoothness("Smoothness",Float)=1
    _Metallic("Metal",Float)=1
    [PerRendererData] _OwlSlot("Pose slot",Float)=0
}
SubShader {
    Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
    ZWrite On
    Cull Back
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    StructuredBuffer<float4x4> _OwlPose;
    UNITY_INSTANCING_BUFFER_START(GuardData)
        UNITY_DEFINE_INSTANCED_PROP(float, _OwlSlot)
    UNITY_INSTANCING_BUFFER_END(GuardData)
    bool pose(float part,inout float4 pos,inout float3 norm) {
        uint row=(uint)(UNITY_ACCESS_INSTANCED_PROP(GuardData,_OwlSlot)+.5)*8;
        float4x4 joint=_OwlPose[row+(uint)(part+.5)];
        if(joint[3][3]<.5) return false;
        pos=mul(joint,pos);
        // Inverse transpose for the compressed rucksack and its hinged flap.
        float3 x=joint[0].xyz,y=joint[1].xyz,z=joint[2].xyz;
        norm=normalize(mul(float3x3(cross(y,z),cross(z,x),cross(x,y)),norm));
        return true;
    }
    ENDHLSL
    Pass {
        Name "Forward"
        Tags { "LightMode"="UniversalForward" }
        HLSLPROGRAM
        #pragma target 4.5
        #pragma multi_compile_instancing
        #pragma vertex Fit
        #pragma fragment LitPassFragment
        #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
        #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
        #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
        #pragma multi_compile_fragment _ _SHADOWS_SOFT
        #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
        #pragma multi_compile_fog
        #define _METALLICSPECGLOSSMAP 1
        #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
        Varyings Fit(Attributes v,float part:TEXCOORD5) {
            UNITY_SETUP_INSTANCE_ID(v);
            if(pose(part,v.positionOS,v.normalOS))return LitPassVertex(v);
            Varyings z=(Varyings)0;z.positionCS=float4(-2,-2,-2,1);return z;
        }
        ENDHLSL
    }
    Pass {
        Name "GBuffer"
        Tags { "LightMode"="UniversalGBuffer" }
        ZWrite On ZTest LEqual
        HLSLPROGRAM
        #pragma target 4.5
        #pragma multi_compile_instancing
        #pragma vertex FitOpaque
        #pragma fragment LitGBufferPassFragment
        #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
        #pragma multi_compile_fragment _ _RENDER_PASS_ENABLED
        #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
        #pragma multi_compile_fragment _ _WRITE_RENDERING_LAYERS
        #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
        #define _METALLICSPECGLOSSMAP 1
        #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/Shaders/LitGBufferPass.hlsl"
        Varyings FitOpaque(Attributes v,float part:TEXCOORD5) {
            UNITY_SETUP_INSTANCE_ID(v);
            if(pose(part,v.positionOS,v.normalOS))return LitGBufferPassVertex(v);
            Varyings z=(Varyings)0;z.positionCS=float4(-2,-2,-2,1);return z;
        }
        ENDHLSL
    }
    Pass {
        Name "ShadowCaster"
        Tags { "LightMode"="ShadowCaster" }
        ZWrite On ZTest LEqual ColorMask 0
        HLSLPROGRAM
        #pragma target 4.5
        #pragma multi_compile_instancing
        #pragma vertex FitShadow
        #pragma fragment ShadowPassFragment
        #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
        #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
        Varyings FitShadow(Attributes v,float part:TEXCOORD5) {
            
            UNITY_SETUP_INSTANCE_ID(v);
            if(pose(part,v.positionOS,v.normalOS))return ShadowPassVertex(v);
            Varyings z=(Varyings)0;z.positionCS=float4(-2,-2,-2,1);return z;
        }
        ENDHLSL
    }
    Pass {
        Name "DepthNormals"
        Tags { "LightMode"="DepthNormals" }
        ZWrite On
        HLSLPROGRAM
        #pragma target 4.5
        #pragma multi_compile_instancing
        #pragma vertex FitNormal
        #pragma fragment DepthNormalsFragment
        #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
        #pragma multi_compile_fragment _ _WRITE_RENDERING_LAYERS
        #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/Shaders/LitDepthNormalsPass.hlsl"
        Varyings FitNormal(Attributes v,float part:TEXCOORD5) {
            UNITY_SETUP_INSTANCE_ID(v);
            if(pose(part,v.positionOS,v.normal))return DepthNormalsVertex(v);
            Varyings z=(Varyings)0;z.positionCS=float4(-2,-2,-2,1);return z;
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
        #pragma vertex FitDepth
        #pragma fragment DepthOnlyFragment
        #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
        Varyings FitDepth(Attributes v,float part:TEXCOORD5) {
            float3 n=float3(0,1,0);
            UNITY_SETUP_INSTANCE_ID(v);
            if(pose(part,v.position,n))return DepthOnlyVertex(v);
            Varyings z=(Varyings)0;z.positionCS=float4(-2,-2,-2,1);return z;
        }
        ENDHLSL
    }
}
}
