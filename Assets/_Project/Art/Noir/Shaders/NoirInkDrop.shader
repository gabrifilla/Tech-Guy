// Blood of the noir: a black blot with a white rim, which the white of a light pool swallows and the dark does not.
Shader "Tech Guy/Noir/Ink"
{
    Properties { _Rim ("Borda", Range(0,.6)) = .2  _Spikes ("Irregular", Range(0,.4)) = .1 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+55" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "NoirCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Rim, _Spikes;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(float4 positionOS : POSITION, float2 uv : TEXCOORD0)
            { Varyings o; o.positionCS = TransformObjectToHClip(positionOS.xyz); o.uv = uv * 2 - 1; return o; }
            half4 Frag(Varyings i) : SV_Target
            {
                float a = atan2(i.uv.y, i.uv.x);
                float edge = 1 - _Spikes * (1 + .6 * sin(a * 3 + 1) + .4 * sin(a * 7)) * .8, d = length(i.uv);
                clip(edge - d);
                return NoirInk(step(edge - _Rim, d), 1);
            }
            ENDHLSL
        }
    }
}
