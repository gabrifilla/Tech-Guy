// Wet paving. Receives the long shadows; lights never tint it, so the glow of Dante's strikes stays on Dante.
Shader "Tech Guy/Noir/Floor"
{
    Properties
    {
        _Tone ("Laje", Range(0,1)) = .2
        _Joint ("Junta", Range(0,1)) = .3
        _Wet ("Reflexo nas poças", Range(0,1)) = .42
        _Ripple ("Pingos", Range(0,1)) = .45
        _ShadowTone ("Quanto sobra na sombra", Range(0,1)) = .5
        _BlackoutTone ("Quanto sobra no blecaute", Range(0,1)) = .3
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "NoirCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Tone, _Joint, _Wet, _Ripple, _ShadowTone, _BlackoutTone;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };
            Varyings Vert(float4 positionOS : POSITION)
            { Varyings o; o.positionWS = TransformObjectToWorld(positionOS.xyz); o.positionCS = TransformWorldToHClip(o.positionWS); return o; }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.positionWS.xz, slab = NoirSlabs(p);
                float puddle = NoirPuddle(p), smear = NoirSmear(p);
                float tone = lerp(_Tone * (.7 + .6 * slab.y), _Joint, slab.x);
                tone = lerp(tone, _Tone * .35, puddle);
                tone += smear * lerp(.05, _Wet, puddle) + NoirRipples(p) * _Ripple * lerp(.35, 1, puddle);
                tone *= lerp(_ShadowTone, 1, NoirShadow(i.positionWS)) * lerp(1, _BlackoutTone, _NoirBlackout);
                return NoirInk(tone, 1);
            }
            ENDHLSL
        }
    }
}
