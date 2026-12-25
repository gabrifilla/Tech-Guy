// Everything solid that is not a person: one tone in the light, one in the shade, nothing in between.
Shader "Tech Guy/Noir/World"
{
    Properties
    {
        _Dark ("Tom na sombra", Range(0,1)) = 0
        _Lit ("Tom na luz", Range(0,1)) = .12
        _BlackoutTone ("Quanto sobra no blecaute", Range(0,1)) = .6
        _Glow ("Brilho acima do branco", Float) = 0
        [HideInInspector] _Cracks ("Trincas do vidro (escrito pelo poste)", Range(0,1)) = 0
        [HideInInspector] _BaseColor ("Lida pelo esmaecer da câmera, sem uso no desenho", Color) = (1,1,1,1)
        [HideInInspector] _OcclusionOpacity ("Opacidade da câmera", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "NoirCommon.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float _Dark, _Lit, _BlackoutTone, _Glow, _Cracks, _OcclusionOpacity;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; float3 local : TEXCOORD2; };
            Varyings Vert(float4 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                Varyings o; o.local = positionOS.xyz; o.positionWS = TransformObjectToWorld(positionOS.xyz); o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(normalOS); return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                NoirDither(i.positionCS, _OcclusionOpacity);
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float lit = smoothstep(.18, .24, dot(normalize(i.normalWS), light.direction)) * light.shadowAttenuation;
                half4 color = NoirInk(lerp(_Dark, _Lit, lit) * lerp(1, _BlackoutTone, _NoirBlackout), 1);
                color.rgb += _Glow;
                if (_Cracks > 0)
                {
                    float line_ = frac(atan2(i.local.x, i.local.z) * 1.1141 + NoirNoise(float2(i.local.y * 14, 3)) * 1.1); // seven zigzags down the glass
                    color.rgb *= step(.05 + .12 * _Cracks, abs(line_ - .5));
                }
                return color;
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
