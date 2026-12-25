// Pool of light of a street lamp, on a square of side 2: its edge is the radius of the light rule. Drawn right after the
// floor and below every warning (depth decides), so red always stays on top.
Shader "Tech Guy/Noir/Pool"
{
    Properties
    {
        _Tone ("Luz", Range(0,1)) = .84
        _Joint ("Junta", Range(0,1)) = .6
        _ShadowTone ("Quanto sobra na sombra", Range(0,1)) = .05
        _Scenery ("Força quando é só cenário", Range(0,1)) = .3
        _Ring ("Aro em metros", Float) = .11
        _Radius ("Raio em metros", Float) = 3.5
        _Level ("Força", Range(0,1)) = 1
        _Douse ("Quanto já apagaram", Range(0,1)) = 0
        [HideInInspector] _Cracks ("Trincas do vidro (escrito pelo poste)", Range(0,1)) = 0
        [HideInInspector] _NoirContour ("Contorno da sala (escrito pelo poste)", 2D) = "white" {}
        [HideInInspector] _NoirContourArea ("Onde fica o contorno; zero não corta", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+50" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "NoirCommon.hlsl"
            #include "NoirContour.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Tone, _Joint, _ShadowTone, _Ring, _Radius, _Level, _Douse, _Scenery, _Cracks;
                float4 _NoirContourArea;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 disc : TEXCOORD1; };
            Varyings Vert(float4 positionOS : POSITION)
            { Varyings o; o.positionWS = TransformObjectToWorld(positionOS.xyz); o.positionCS = TransformWorldToHClip(o.positionWS); o.disc = positionOS.xz; return o; }
            half4 Frag(Varyings i) : SV_Target
            {
                float d = length(i.disc), pixel = fwidth(d);
                NoirCutAtContour(i.positionWS.xz, _NoirContourArea);
                float2 p = i.positionWS.xz, slab = NoirSlabs(p);
                float edge = 1 - smoothstep(1 - pixel, 1, d);
                clip(edge * _Level - .004);
                float tone = lerp(_Tone * (.93 + .1 * slab.y), _Joint, slab.x);
                tone -= NoirPuddle(p) * (.05 + .1 * NoirSmear(p)) + NoirRipples(p) * .3;
                tone *= lerp(_ShadowTone, 1, NoirShadow(i.positionWS));
                // The cracks of the glass, thrown on the floor: more of them with every blow.
                if (_Cracks > 0)
                {
                    float metres = d * _Radius, sector = atan2(i.disc.x, i.disc.y) / 6.2831853 * 9 + NoirNoise(float2(metres * 2.3, 7)) * .8;
                    float away = abs(frac(sector) - .5) * .698 * metres, shown = step(NoirHash(float2(fmod(floor(sector) + 18, 9), 5)), _Cracks * 1.1);
                    tone *= 1 - .9 * shown * (1 - smoothstep(.03, .03 + pixel * _Radius * 1.5, away)) * step(.35, metres) * step(d, .5 + .4 * _Cracks);
                }
                // The ring burns away clockwise while somebody puts the lamp out; the radius itself never lies.
                float turn = atan2(i.disc.x, i.disc.y) / 6.2831853 + .5;
                float ring = smoothstep(1 - _Ring / _Radius - pixel, 1 - _Ring / _Radius, d);
                tone = lerp(tone, turn < _Douse ? .0 : 1, ring * _NoirBlackout);
                // With the city lit the lamp rules nothing: a soft pool without its ring.
                float rule = lerp(_Scenery, 1, _NoirBlackout), strength = lerp(_Level, max(_Level, .75), ring * _NoirBlackout);
                return NoirInk(tone, edge * strength * rule);
            }
            ENDHLSL
        }
    }
}
