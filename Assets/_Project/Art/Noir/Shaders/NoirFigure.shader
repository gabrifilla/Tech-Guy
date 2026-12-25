// Enemies of the noir: black cloth with a hard white contour. _Reveal at 0 leaves a black shape without contour, and
// only the eyes (another renderer) say that somebody is there.
Shader "Tech Guy/Noir/Figure"
{
    Properties
    {
        _Dark ("Tom na sombra", Range(0,1)) = 0
        _Lit ("Tom na luz", Range(0,1)) = .2
        _Reveal ("Revelado", Range(0,1)) = 1
        _OutlineColor ("Contorno", Color) = (1,1,1,1)
        _OutlineWidth ("Contorno em metros", Range(0,.12)) = .036
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+60" }
        HLSLINCLUDE
        #include "NoirCommon.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _OutlineColor;
            float _Dark, _Lit, _Reveal, _OutlineWidth;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Name "Contour"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Vert(float4 positionOS : POSITION, float3 normalOS : NORMAL) : SV_POSITION
            {
                float3 position = TransformObjectToWorld(positionOS.xyz) + TransformObjectToWorldNormal(normalOS) * _OutlineWidth * _Reveal;
                // Pushed back a little: only the silhouette keeps the line, not every fold.
                position += normalize(position - _WorldSpaceCameraPos) * .12;
                return TransformWorldToHClip(position);
            }
            half4 Frag() : SV_Target { return half4(_OutlineColor.rgb * _Reveal, 1); }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; };
            Varyings Vert(float4 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                Varyings o; o.positionWS = TransformObjectToWorld(positionOS.xyz); o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(normalOS); return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 light = GetMainLight().direction;
                float lit = smoothstep(.42, .48, dot(normalize(i.normalWS), light));
                return NoirInk(lerp(_Dark, _Lit, lit) * _Reveal, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            float4 ShadowVert(float4 positionOS : POSITION, float3 normalOS : NORMAL) : SV_POSITION { return NoirShadowClip(positionOS.xyz, normalOS); }
            half4 ShadowFrag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
