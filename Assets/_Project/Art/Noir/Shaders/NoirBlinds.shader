// Windows with blinds on the walls and the striped light they throw on the floor. uv2.x is the order of the window: in a
// blackout they go out one by one and come back the same way.
Shader "Tech Guy/Noir/Blinds"
{
    Properties
    {
        [Toggle] _Floor ("Luz no chão", Float) = 0
        _Slats ("Lâminas", Float) = 7
        _LitShare ("Janelas acesas", Range(0,1)) = .4
        _Strength ("Força no chão", Range(0,1)) = .3
        [HideInInspector] _Src ("", Float) = 1
        [HideInInspector] _Dst ("", Float) = 0
        [HideInInspector] _ZWrite ("", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend [_Src] [_Dst], Zero One
            ZWrite [_ZWrite] Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "NoirCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Floor, _Slats, _LitShare, _Strength;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 window : TEXCOORD1; };
            Varyings Vert(float4 positionOS : POSITION, float2 uv : TEXCOORD0, float2 order : TEXCOORD1)
            {
                Varyings o; o.positionWS = TransformObjectToWorld(positionOS.xyz); o.positionCS = TransformWorldToHClip(o.positionWS);
                o.window = float3(uv, order.x); return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.window.xy;
                float on = step(i.window.z, _LitShare * (1 - _NoirBlackout) - .001);
                float row = uv.y * _Slats, blur = fwidth(row);
                float slat = smoothstep(.44 - blur, .44 + blur, abs(frac(row) - .5) * 2);
                if (_Floor > .5)
                {
                    float side = smoothstep(0, .04, uv.x) * smoothstep(0, .04, 1 - uv.x);
                    return NoirInk(1, slat * on * side * _Strength * (1 - uv.y * .8) * NoirShadow(i.positionWS));
                }
                float frame = step(min(min(uv.x, 1 - uv.x) * .75, min(uv.y, 1 - uv.y)), .035);
                float tone = lerp(slat * lerp(.09, .96, on), lerp(.3, .96, on), frame);
                return NoirInk(tone * lerp(1, .5, _NoirBlackout), 1);
            }
            ENDHLSL
        }
    }
}
