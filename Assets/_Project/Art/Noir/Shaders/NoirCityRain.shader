// The rain of the noir (see NoirRain) on a map where a room has a roof: no streak is drawn inside it nor in front of its floor.
Shader "Tech Guy/Noir/City Rain"
{
    Properties
    {
        _Height ("Altura em metros", Float) = 9
        _Length ("Comprimento", Float) = .85
        _Width ("Largura", Float) = .018
        _Slant ("Inclinação", Float) = .24
        _Opacity ("Opacidade", Range(0,1)) = .34
        [HideInInspector] _NoirIndoor ("Metros até a parede, mais claro por dentro", 2D) = "black" {}
        [HideInInspector] _NoirIndoorArea ("Onde fica a planta", Vector) = (0,0,0,0)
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
            TEXTURE2D(_NoirIndoor); SAMPLER(sampler_NoirIndoor);
            CBUFFER_START(UnityPerMaterial)
                float _Height, _Length, _Width, _Slant, _Opacity;
                float4 _NoirIndoorArea;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float2 fade : TEXCOORD0; float3 positionWS : TEXCOORD1; };
            Varyings Vert(float4 positionOS : POSITION, float2 uv : TEXCOORD0, float2 kind : TEXCOORD1)
            {
                float height = frac(positionOS.y - _Time.y * kind.x / _Height) * _Height;
                float3 position = TransformObjectToWorld(float3(positionOS.x, 0, positionOS.z));
                float3 along = normalize(float3(_Slant, 1, 0));
                position += float3(height * _Slant, height, 0) + along * (uv.y * _Length * kind.y);
                float3 side = normalize(cross(along, _WorldSpaceCameraPos - position));
                position += side * uv.x * _Width * .5;
                Varyings o; o.positionCS = TransformWorldToHClip(position); o.positionWS = position;
                o.fade = float2(uv.y, saturate(height * 2) * saturate((_Height - height) * .7)); return o;
            }
            // .5 on the wall line, as NoirCityMap writes it.
            float Indoor(float2 p) { return SAMPLE_TEXTURE2D_LOD(_NoirIndoor, sampler_NoirIndoor, (p - _NoirIndoorArea.xy) * _NoirIndoorArea.zw, 0).r; }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 eye = _WorldSpaceCameraPos, way = i.positionWS - eye; float2 ground = eye.xz + way.xz * (eye.y / max(eye.y - i.positionWS.y, .01));
                clip(.46 - max(Indoor(ground), Indoor(i.positionWS.xz)));
                return NoirInk(1, _Opacity * i.fade.y * (1 - i.fade.x * .8) * lerp(1, .6, _NoirBlackout));
            }
            ENDHLSL
        }
    }
}
