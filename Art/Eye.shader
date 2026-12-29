// Local opaque first-person geometry only. The separate lens keeps its
// animated material. World geometry retains its own SSAO and shadow passes.
Shader "LittleOwl/First person" {
Properties {
    [MainTexture] _BaseMap("Base",2D)="white" {}
    [MainColor] _BaseColor("Colour",Color)=(1,1,1,1)
    _MetallicGlossMap("Finish",2D)="white" {}
    _Metallic("Metallic",Range(0,1))=0
    _Smoothness("Smoothness",Range(0,1))=.5
    _BumpMap("Normal",2D)="bump" {}
    _BumpScale("Strength",Float)=1
    _OcclusionMap("Local occlusion",2D)="white" {}
    _OcclusionStrength("Local occlusion strength",Range(0,1))=1
    [HideInInspector] _Surface("Surface",Float)=0
}
SubShader {
    Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque" "UniversalMaterialType"="Lit" }
    ZWrite On ZTest LEqual Cull Back Blend One Zero
    Pass {
        Name "EyeForward"
        Tags { "LightMode"="UniversalForwardOnly" }
        HLSLPROGRAM
        #pragma target 4.5
        #pragma vertex LitPassVertex
        #pragma fragment LitPassFragment
        #pragma multi_compile_local _ _NORMALMAP
        #pragma multi_compile_local_fragment _ _METALLICSPECGLOSSMAP
        #pragma multi_compile_local_fragment _ _OCCLUSIONMAP
        #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
        #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
        #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
        #pragma multi_compile_fragment _ _SHADOWS_SOFT
        #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
        // No screen-space occlusion variant on the near-eye layer.
        #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
        ENDHLSL
    }
    Pass {
        Name "EyeDepth"
        Tags { "LightMode"="DepthOnly" }
        ColorMask R
        HLSLPROGRAM
        #pragma target 4.5
        #pragma vertex DepthOnlyVertex
        #pragma fragment DepthOnlyFragment
        #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
        ENDHLSL
    }
    Pass {
        Name "EyeNormals"
        Tags { "LightMode"="DepthNormalsOnly" }
        HLSLPROGRAM
        #pragma target 4.5
        #pragma vertex DepthNormalsVertex
        #pragma fragment DepthNormalsFragment
        #pragma multi_compile_local _ _NORMALMAP
        #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
        #pragma multi_compile_fragment _ _WRITE_RENDERING_LAYERS
        #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/Shaders/LitDepthNormalsPass.hlsl"
        ENDHLSL
    }
}
Fallback Off
}
