// Light in the air. Shape 0: cone of a lamp (y from 0 at the floor to 1 at the bulb). Shape 1: flash of a burst lamp, lying
// on the floor. Shape 2: flash that covers an arena, a ring that runs over the floor around a small star. All only add white and are drawn before the transparent warnings.
Shader "Tech Guy/Noir/Glow"
{
    Properties
    {
        [Enum(Cone,0,Clarao,1,Arena,2)] _Shape ("Forma", Float) = 0
        _Strength ("Força máxima", Range(0,1)) = .16
        _Level ("Nível", Range(0,1)) = 1
        _Grow ("Crescimento do clarão", Range(0,1)) = 1
        _Core ("Raio da estrela na arena, em metros", Float) = 3.5
        [HideInInspector] _NoirContour ("Contorno da sala (escrito pelo poste)", 2D) = "white" {}
        [HideInInspector] _NoirContourArea ("Onde fica o contorno; zero não corta", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-100" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One One, Zero One
            ZWrite Off Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "NoirCommon.hlsl"
            #include "NoirContour.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Shape, _Strength, _Level, _Grow, _Core;
                float4 _NoirContourArea;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; float3 local : TEXCOORD2; };
            Varyings Vert(float4 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                Varyings o; o.positionWS = TransformObjectToWorld(positionOS.xyz); o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(normalOS); o.local = positionOS.xyz; return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float light;
                NoirCutAtContour(i.positionWS.xz, _NoirContourArea);
                if (_Shape < .5)
                {
                    float facing = saturate(dot(normalize(i.normalWS), GetWorldSpaceNormalizeViewDir(i.positionWS)));
                    light = lerp(.12, 1, i.local.y * i.local.y) * smoothstep(0, .55, facing) * lerp(.5, 1, _NoirBlackout);
                }
                else if (_Shape > 1.5)
                {
                    // In metres, whatever the size of the arena.
                    float3 centre = TransformObjectToWorld(float3(0, 0, 0)); float2 q = i.positionWS.xz - centre.xz;
                    float scale = length(TransformObjectToWorld(float3(1, 0, 0)) - centre), d = length(q), front = _Grow * scale, a = atan2(q.x, q.y);
                    float ring = step(front - 1.1, d) * step(d, front), rays = step(.94, sin(a * 24 + sin(a * 7) * 2)) * step(d, front) * .35;
                    float star = _Core * (.72 + .28 * sin(a * 11 + sin(a * 5) * 2));
                    light = max(max(ring, rays), step(d, star));
                }
                else
                {
                    float d = length(i.local.xz) / max(_Grow, .01), a = atan2(i.local.x, i.local.z);
                    float star = .72 + .28 * sin(a * 11 + sin(a * 5) * 2);
                    light = 1 - smoothstep(star - .03, star, d);
                }
                return half4((light * _Strength * _Level).xxx, 1);
            }
            ENDHLSL
        }
    }
}
