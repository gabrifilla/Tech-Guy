// Prototype of the Asura Form only. Darkens and drains the world, leaves a clearing around Dante and the enemy warnings
// untouched, and draws the impact frames. Blend adds a pre-graded part and scales the sharp frame underneath, so the
// half-resolution scene copy never blurs what stays in colour.
Shader "Hidden/TechGuy/Prototype/AsuraFormVeil"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-100" "RenderType" = "Transparent" }
        Pass
        {
            ZTest Always ZWrite Off Cull Off
            Blend One SrcAlpha, Zero One
            HLSLPROGRAM
            #pragma target 3.5
            #pragma editor_sync_compilation
            #pragma vertex Vert
            #pragma fragment Frag
            #include "AsuraFormCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Focus;       // xyz = chest, w = clear radius
                float4 _Grade;       // x = darkness, y = colour loss, z = scene textures available, w = clock
                float4 _Warm;        // rgb, a = strength
                float4 _Impact;      // x = strength, y = inverted
                float4 _ScreenFocus; // xy = viewport, z = aspect
            CBUFFER_END

            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings output; output.positionCS = float4(positionOS.xy, UNITY_NEAR_CLIP_VALUE, 1); return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float2 screen = (uv - _ScreenFocus.xy) * float2(_ScreenFocus.z, 1);
                if (_Grade.z < 0.5) return float4(0, 0, 0, 1 - _Grade.x * 0.6 * smoothstep(0.08, 0.4, length(screen)));

                float3 scene = SampleSceneColor(uv);
                float sky; float3 world = AsuraWorld(uv, sky);
                float lum = dot(scene, float3(0.2126, 0.7152, 0.0722));
                float aside = length(world.xz - _Focus.xz), above = world.y - (_Focus.y - 1.25);
                float standing = smoothstep(0.1, 0.2, above) * (1 - sky);
                // His own body is never touched; the floor around him opens into a soft pool of light.
                float body = standing * (1 - smoothstep(0.62, 0.95, aside)) * step(above, 2.6);
                float clear = saturate(max(body, 1 - smoothstep(_Focus.w * 0.45, _Focus.w * 1.5, aside)) * (1 - sky));
                float keep = AsuraWarning(scene, world);

                // Enemies stay a step brighter than the floor, so they still read in the dark.
                float light = 1 - _Grade.x * (1 - clear) * lerp(1, 0.72, standing);
                float drained = _Grade.y * (1 - clear);
                float scale = light * (1 - drained);
                float3 add = lum * light * drained * float3(0.86, 0.94, 1.12);
                add += scene * (_Warm.rgb * _Warm.a * 0.55) * light;
                scale = lerp(scale, 1, keep); add *= 1 - keep;

                if (_Impact.x > 0.001)
                {
                    // Ink and light: figures against wedges that open from his chest. The second half swaps the two.
                    float angle = atan2(screen.y, screen.x), reach = length(screen);
                    float wedge = step(0.52, AsuraNoise(float2(angle * 9.0, 3.1)) * 0.7 + AsuraNoise(float2(angle * 31.0, 7.7)) * 0.45 - (0.32 - reach) * 1.1);
                    float3 paper = lerp(float3(1.5, 1.28, 0.95), float3(1.25, 0.34, 0.06), saturate(reach * 1.25));
                    float3 ink = float3(0.012, 0.004, 0.008);
                    float dark = max(standing, wedge * (1 - standing));
                    dark = lerp(dark, 1 - max(standing, wedge * 0.0), _Impact.y);
                    float3 frame = lerp(paper, ink, dark);
                    float amount = _Impact.x * (1 - keep);
                    scale = lerp(scale, 0, amount); add = lerp(add, frame, amount);
                }
                return float4(add, scale);
            }
            ENDHLSL
        }
    }
}
