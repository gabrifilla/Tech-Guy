// Rain without a particle system: every streak of the mesh falls in the vertex shader. Scaled time, so pause and hit-stop hold it.
Shader "Tech Guy/Noir/Rain"
{
    Properties
    {
        _Height ("Altura em metros", Float) = 9
        _Length ("Comprimento", Float) = .85
        _Width ("Largura", Float) = .018
        _Slant ("Inclinação", Float) = .24
        _Opacity ("Opacidade", Range(0,1)) = .34
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-50" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "NoirCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Height, _Length, _Width, _Slant, _Opacity;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float2 fade : TEXCOORD0; };
            // positionOS: x and z in metres, y from 0 to 1. uv: side (-1, 1) and end (0, 1). uv2: speed and length of the streak.
            Varyings Vert(float4 positionOS : POSITION, float2 uv : TEXCOORD0, float2 kind : TEXCOORD1)
            {
                float height = frac(positionOS.y - _Time.y * kind.x / _Height) * _Height;
                float3 position = TransformObjectToWorld(float3(positionOS.x, 0, positionOS.z));
                float3 along = normalize(float3(_Slant, 1, 0));
                position += float3(height * _Slant, height, 0) + along * (uv.y * _Length * kind.y);
                float3 side = normalize(cross(along, _WorldSpaceCameraPos - position));
                position += side * uv.x * _Width * .5;
                Varyings o; o.positionCS = TransformWorldToHClip(position);
                o.fade = float2(uv.y, saturate(height * 2) * saturate((_Height - height) * .7)); return o;
            }
            half4 Frag(Varyings i) : SV_Target { return NoirInk(1, _Opacity * i.fade.y * (1 - i.fade.x * .8) * lerp(1, .6, _NoirBlackout)); }
            ENDHLSL
        }
    }
}
