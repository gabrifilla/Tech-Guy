// Third material of the ground warnings: before Ico's scales are drawn, it marks (stencil bit 128) where the world really
// lets the warning be seen. Without it, a scale in front of a wall would show a warning that is hidden behind that wall.
Shader "TechGuy/WarningMark"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+480" "RenderType" = "Opaque" }
        Pass
        {
            Stencil { Ref 128 WriteMask 128 Comp Always Pass Replace }
            ColorMask 0 ZTest LEqual ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 Vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
