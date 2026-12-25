// Dry wooden floor of a house: boards along uv.x, uv in metres in the frame of the counter, with square tiles in one rectangle of it.
// Receives the long shadows. No puddles, no reflections, no drops: it does not rain in here.
Shader "Tech Guy/Noir/Planks"
{
    Properties
    {
        _Tone ("Tábua", Range(0,1)) = .165
        _Joint ("Fresta", Range(0,1)) = .085
        _Grain ("Veio", Range(0,1)) = .1
        _TileLight ("Ladrilho claro", Range(0,1)) = .24
        _TileDark ("Ladrilho escuro", Range(0,1)) = .095
        _ShadowTone ("Quanto sobra na sombra", Range(0,1)) = .45
        _BlackoutTone ("Quanto sobra no blecaute", Range(0,1)) = .3
        [HideInInspector] _Tiles ("Ladrilho: canto e canto oposto em uv; igual não desenha", Vector) = (0,0,0,0)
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
                float _Tone, _Joint, _Grain, _TileLight, _TileDark, _ShadowTone, _BlackoutTone;
                float4 _Tiles;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 uv : TEXCOORD1; };
            Varyings Vert(float4 positionOS : POSITION, float2 uv : TEXCOORD0)
            { Varyings o; o.positionWS = TransformObjectToWorld(positionOS.xyz); o.positionCS = TransformWorldToHClip(o.positionWS); o.uv = uv; return o; }

            float Boards(float2 p)
            {
                const float wide = .36, long_ = 3.6; float pixel = max(fwidth(p.x), fwidth(p.y)), row = floor(p.y / wide);
                float x = p.x + NoirHash(float2(row + 60, 11)) * long_ * 3, board = floor(x / long_);
                float2 f = float2((.5 - abs(frac(x / long_) - .5)) * long_, (.5 - abs(frac(p.y / wide) - .5)) * wide);
                float joint = 1 - smoothstep(.012, .012 + pixel * 1.2, min(f.x, f.y)), seed = NoirHash(float2(board + 40, row + 70));
                float tone = _Tone * (.8 + .4 * seed + _Grain * (NoirNoise(float2(x * 1.3 + seed * 30, p.y * 34)) - .5) * 2);
                return lerp(tone, _Joint, joint);
            }
            float Tiles(float2 p)
            {
                const float size = .55; float2 q = (p - _Tiles.xy) / size, cell = floor(q);
                return frac((cell.x + cell.y) * .5) < .25 ? _TileLight : _TileDark;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.uv; float tone = Boards(p);
                if (all(p > _Tiles.xy) && all(p < _Tiles.zw)) tone = Tiles(p);
                tone *= .86 + .28 * NoirNoise(i.positionWS.xz * .28 + 5); // worn unevenly
                tone *= lerp(_ShadowTone, 1, NoirShadow(i.positionWS)) * lerp(1, _BlackoutTone, _NoirBlackout);
                return NoirInk(tone, 1);
            }
            ENDHLSL
        }
    }
}
