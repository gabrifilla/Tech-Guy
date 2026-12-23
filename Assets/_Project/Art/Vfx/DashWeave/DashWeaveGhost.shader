// Ghosts and foot slide of the Manopla dash: Ico's violet scales with pale lilac edges and a touch of cyan.
// Drawn before the other transparents and without depth, so an enemy warning always shows over it.
Shader "TechGuy/Vfx/DashWeaveGhost"
{
    // The material made from this shader is the only place that holds the colours.
    Properties
    {
        [MainColor] _Deep ("Violeta fundo", Color) = (0.220, 0.0, 0.502, 1)
        _Mid ("Violeta", Color) = (0.439, 0.0, 0.973, 1)
        _Edge ("Aresta lilás", Color) = (0.969, 0.910, 1.0, 1)
        _Trail ("Rastro no chão", Color) = (0.839, 0.788, 1.0, 1)
        _Accent ("Ciano", Color) = (0.30, 0.90, 1.0, 1)
        _Opacity ("Opacidade", Range(0, 1)) = 0.6
        _Facet ("Quantidade de facetas", Range(1, 4)) = 1.7
        [HideInInspector] _Fade ("Fade", Float) = 1
        [HideInInspector] _Slide ("Slide", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-20" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            ZTest LEqual ZWrite Off Cull Back
            Blend One OneMinusSrcAlpha, Zero One
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Deep, _Mid, _Edge, _Trail, _Accent;
                float _Opacity, _Facet, _Fade, _Slide;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 viewWS : TEXCOORD1; float4 color : TEXCOORD2; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(world);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewWS = GetWorldSpaceNormalizeViewDir(world);
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float tone, strength;
                if (_Slide > 0.5) { tone = input.color.r; strength = input.color.a; }
                else
                {
                    // Snapped normals turn the smooth body into large scales.
                    float3 normal = normalize(input.normalWS);
                    float3 facet = normalize(round(normal * _Facet) + 0.0001);
                    float light = dot(facet, normalize(float3(-0.35, 0.8, -0.45))) * 0.5 + 0.5;
                    float edge = 1 - saturate(dot(normal, normalize(input.viewWS)));
                    // Cyan only on the thin outer line of the low facets.
                    tone = edge > 0.68 ? (light < 0.3 ? 1.0 : 0.67) : light > 0.72 ? 0.33 : 0.0;
                    strength = tone > 0.5 ? 1.0 : 0.62;
                }
                half3 color = tone > 0.84 ? (_Slide > 0.5 ? _Trail.rgb : _Accent.rgb) : tone > 0.5 ? _Edge.rgb : tone > 0.17 ? _Mid.rgb : _Deep.rgb;
                float alpha = saturate(_Opacity * strength * _Fade);
                return half4(color * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
