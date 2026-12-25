// What is not the floor of the fight: the street around the rooms and the floor of the passages.
// Kind 0 reads the plan of the city (metres to the edge of the far pavement, positive on it): asphalt, a pale kerb line and dark slabs.
// Kind 1 is the cobbled alley with its gutter, uv in metres (x across, y along). Kind 2 is bare asphalt.
Shader "Tech Guy/Noir/Street"
{
    Properties
    {
        [Enum(Cidade,0,Beco,1,Asfalto,2)] _Kind ("Tipo", Float) = 0
        _Tone ("Asfalto ou pedra", Range(0,1)) = .059
        _Joint ("Junta", Range(0,1)) = .15
        _Wet ("Reflexo nas poças", Range(0,1)) = .16
        _Ripple ("Pingos", Range(0,1)) = .2
        _Pavement ("Calçada do outro lado", Range(0,1)) = .125
        _KerbLine ("Guia do outro lado", Range(0,1)) = .29
        _ShadowTone ("Quanto sobra na sombra", Range(0,1)) = .5
        _BlackoutTone ("Quanto sobra no blecaute", Range(0,1)) = .3
        [HideInInspector] _NoirCity ("Planta da cidade", 2D) = "black" {}
        [HideInInspector] _NoirCityArea ("Onde fica a planta", Vector) = (0,0,0,0)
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
            TEXTURE2D(_NoirCity); SAMPLER(sampler_NoirCity);
            CBUFFER_START(UnityPerMaterial)
                float _Kind, _Tone, _Joint, _Wet, _Ripple, _Pavement, _KerbLine, _ShadowTone, _BlackoutTone;
                float4 _NoirCityArea;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 uv : TEXCOORD1; };
            Varyings Vert(float4 positionOS : POSITION, float2 uv : TEXCOORD0)
            { Varyings o; o.positionWS = TransformObjectToWorld(positionOS.xyz); o.positionCS = TransformWorldToHClip(o.positionWS); o.uv = uv; return o; }

            float Asphalt(float2 p) { return _Tone * (.82 + .36 * NoirNoise(p * 7)) + step(.86, NoirHash(floor(p * 22))) * .012; }
            float Cobbles(float2 p)
            {
                const float2 size = float2(.62, .42); float pixel = max(fwidth(p.x), fwidth(p.y)), row = floor(p.y / size.y);
                float2 q = float2(p.x + frac(row * .5) * size.x, p.y), cell = floor(q / size), f = (.5 - abs(frac(q / size) - .5)) * size;
                float joint = 1 - smoothstep(.014, .014 + pixel * 1.3, min(f.x, f.y)), tone = lerp(_Tone * (.72 + .56 * NoirHash(cell + 31)), _Joint, joint * .8);
                float gutter = abs(p.x); tone = lerp(tone, _Tone * .3, 1 - smoothstep(.15, .15 + pixel, gutter));
                return lerp(tone, _Joint * 1.4, smoothstep(.15 - pixel, .15, gutter) * (1 - smoothstep(.19, .19 + pixel, gutter)));
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.positionWS.xz; float puddle = NoirPuddle(p), smear = NoirSmear(p), tone;
                if (_Kind > .5 && _Kind < 1.5) tone = Cobbles(i.uv);
                else tone = Asphalt(p);
                if (_Kind < .5)
                {
                    float s = SAMPLE_TEXTURE2D_LOD(_NoirCity, sampler_NoirCity, (p - _NoirCityArea.xy) * _NoirCityArea.zw, 0).r, pixel = fwidth(s);
                    float2 slab = NoirSlabs(p); float side = smoothstep(-pixel, pixel, s);
                    float pavement = lerp(_Pavement * (.75 + .5 * slab.y), _Joint, slab.x);
                    pavement = lerp(_KerbLine, pavement, smoothstep(.17 - pixel, .17 + pixel, s));
                    tone = lerp(tone * smoothstep(-.02, -.16, s), pavement, side);
                }
                tone = lerp(tone, tone * .45, puddle);
                tone += smear * lerp(.012, _Wet, puddle) + NoirRipples(p) * _Ripple * lerp(.35, 1, puddle);
                tone *= lerp(_ShadowTone, 1, NoirShadow(i.positionWS)) * lerp(1, _BlackoutTone, _NoirBlackout);
                return NoirInk(tone, 1);
            }
            ENDHLSL
        }
    }
}
