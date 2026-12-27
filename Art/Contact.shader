Shader "LittleOwl/Contact" {
SubShader {
    Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-125" }
    Pass {
        Name "Ground contact"
        Tags { "LightMode"="SRPDefaultUnlit" }
        Cull Off ZWrite Off ZTest LEqual
        Offset -1,-1
        Blend Zero OneMinusSrcAlpha
        ColorMask RGB
        HLSLPROGRAM
        #pragma vertex project
        #pragma fragment soft
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        struct Point { float3 pos:POSITION; float3 blend:TEXCOORD0; };
        struct Span { float4 clip:SV_POSITION; half3 mask:TEXCOORD0; };
        Span project(Point v) {
            Span p;
            p.clip=TransformObjectToHClip(v.pos);
            p.mask=v.blend;
            return p;
        }
        half4 soft(Span v):SV_Target {
            half x=saturate(1-dot(v.mask.xy,v.mask.xy));
            return half4(0,0,0,x*x*v.mask.z);
        }
        ENDHLSL
    }
}
}
