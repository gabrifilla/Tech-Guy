// Second material of the ground warnings: repaints them only where one of Ico's scales covers them (stencil
// bit 64) and only where the world does not hide them (bit 128, from WarningMark).
Shader "TechGuy/WarningOverScales"
{
    Properties { _BaseColor ("Color", Color) = (1, 0, 0, 1) }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+1" "RenderType" = "Transparent" }
        Pass
        {
            Stencil { Ref 192 ReadMask 192 Comp Equal }
            ZTest Greater ZWrite Off Cull Off
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings Vert(float4 positionOS : POSITION) { Varyings output; output.positionCS = TransformObjectToHClip(positionOS.xyz); return output; }
            half4 Frag(Varyings input) : SV_Target { return (half4)_BaseColor; }
            ENDHLSL
        }
    }
}
