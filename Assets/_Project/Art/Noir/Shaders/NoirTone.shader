// Flat greys drawn piece by piece in one mesh: kerbs, painted lines, shop windows, awnings, letters, rails. uv.x is the tone as the
// eye sees it, uv.y how much of it is left in a blackout.
Shader "Tech Guy/Noir/Tone"
{
    Properties
    {
        _ShadowTone ("Quanto sobra na sombra", Range(0,1)) = .55
        [HideInInspector] _BaseColor ("Lida pelo esmaecer da câmera, sem uso no desenho", Color) = (1,1,1,1)
        [HideInInspector] _OcclusionOpacity ("Opacidade da câmera", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "NoirCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float _ShadowTone, _OcclusionOpacity;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 tone : TEXCOORD1; };
            Varyings Vert(float4 positionOS : POSITION, float2 uv : TEXCOORD0)
            { Varyings o; o.positionWS = TransformObjectToWorld(positionOS.xyz); o.positionCS = TransformWorldToHClip(o.positionWS); o.tone = uv; return o; }
            half4 Frag(Varyings i) : SV_Target
            {
                NoirDither(i.positionCS, _OcclusionOpacity);
                // What gives light (nothing left in a blackout) takes no shadow.
                float shadow = i.tone.y < .2 ? 1 : lerp(_ShadowTone, 1, NoirShadow(i.positionWS));
                return NoirInk(i.tone.x * shadow * lerp(1, i.tone.y, _NoirBlackout), 1);
            }
            ENDHLSL
        }
    }
}
