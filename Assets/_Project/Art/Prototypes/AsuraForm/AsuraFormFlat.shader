// Prototype of the Asura Form only: glows, rings, ground cracks and crater, column, halo and sparks on flat meshes.
Shader "Hidden/TechGuy/Prototype/AsuraFormFlat"
{
    Properties { _Mode ("Mode", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-15" "RenderType" = "Transparent" }
        Pass
        {
            ZTest LEqual ZWrite Off Cull Off
            Blend One OneMinusSrcAlpha, Zero One
            HLSLPROGRAM
            #pragma target 3.5
            #pragma editor_sync_compilation
            #pragma vertex Vert
            #pragma fragment Frag
            #include "AsuraFormCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color, _Ember, _Core;
                float4 _Data; // cracks: half size in metres, z = 1 for the crater; halo: x = filled
                float4 _Life; // x = 0..1, y = seconds, z = heat, w = seed
                float _Mode;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float4 color : TEXCOORD1; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz); output.uv = input.uv; output.color = input.color;
                return output;
            }

            // Distance to the border between two shards, and the shard itself.
            float2 Shards(float2 p)
            {
                float2 cell = floor(p), f = frac(p), nearest = 0; float best = 8, border = 8; int x, y;
                for (y = -1; y <= 1; y++) for (x = -1; x <= 1; x++)
                { float2 o = float2(x, y), r = o + AsuraHash2(cell + o) - f; float d = dot(r, r); if (d < best) { best = d; nearest = r; } }
                for (y = -1; y <= 1; y++) for (x = -1; x <= 1; x++)
                {
                    float2 o = float2(x, y), r = o + AsuraHash2(cell + o) - f, across = r - nearest;
                    if (dot(across, across) > 0.0001) border = min(border, dot((r + nearest) * 0.5, normalize(across)));
                }
                return float2(border, AsuraHash(cell + floor(f + nearest)));
            }

            float4 Cracks(float2 uv)
            {
                float2 metres = uv * _Data.xy; float crater = _Data.z, age = _Life.x, heat = _Life.z;
                float shape;
                if (crater > 0.5)
                {
                    // 1 on the edge of the damage box, whose corners are only slightly rounded.
                    float2 box = abs(uv) * 1.25; shape = pow(pow(box.x, 7.0) + pow(box.y, 7.0), 1.0 / 7.0);
                }
                else shape = length(uv);
                float2 warped = metres + (float2(AsuraNoise(metres * 1.7 + _Life.w), AsuraNoise(metres * 1.7 + 40 + _Life.w)) - 0.5) * 0.55;
                float2 large = Shards(warped * 0.95 + _Life.w), small = Shards(warped * 2.3 + _Life.w * 1.7);
                float ragged = shape + (AsuraNoise(metres * 2.1 + _Life.w) - 0.5) * 0.35;
                float grown = saturate(_Life.y * 9.0) * (crater > 0.5 ? 1.18 : 1.0);
                float reach = 1 - smoothstep(grown * 0.62, max(0.001, grown), ragged);
                reach *= smoothstep(1.0, 0.88, max(abs(uv.x), abs(uv.y))); // Never cut straight by the edge of the mesh.
                // Hot at first, thin red lines later, then only soot.
                float cool = saturate(1 - age * 1.25), width = lerp(0.012, 0.075, cool) * (1.25 - saturate(shape));
                float lines = max(1 - smoothstep(width * 0.4, width, large.x), (1 - smoothstep(width * 0.3, width * 0.7, small.x)) * 0.55 * step(shape, 0.8));
                float glow = exp(-large.x * 11.0) * 0.38 * cool;
                float pulse = 0.85 + 0.15 * sin(_Life.y * 6.0 + large.y * 20.0);
                float3 hot = lerp(_Ember.rgb * 1.5, lerp(_Core.rgb, float3(1.9, 0.55, 0.1), smoothstep(0.05, 0.7, shape)), cool * cool);
                float power = heat * cool * pulse;
                float fade = 1 - smoothstep(0.72, 1.0, age);
                float3 light = hot * (lines + glow) * reach * power;
                float soot = (0.28 + 0.34 * crater) * reach * fade * (0.7 + 0.3 * large.y);
                soot = max(soot, lines * reach * fade * 0.8);
                if (crater > 0.5)
                {
                    float rim = exp(-abs(shape - 1.0) * 30.0), inside = 1 - smoothstep(0.96, 1.0, shape);
                    light += hot * rim * (0.35 + 0.65 * cool) * fade * 1.1 + _Ember.rgb * inside * cool * 0.55;
                    // The far wall is lit and the near one is black: a hole, not a decal.
                    float depth = saturate((uv.y * 1.25 + 1.0) * 0.5);
                    light += hot * inside * smoothstep(0.72, 1.0, depth) * 0.4 * cool; soot = max(soot, inside * fade * lerp(0.9, 0.5, depth));
                }
                // Close to the middle he stands on it: the light stays under him, not over him.
                if (crater < 0.5) light *= smoothstep(0.15, 1.3, length(metres)) * 0.85 + 0.15;
                return float4(light, saturate(soot));
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv; float r = length(uv), age = _Life.x; float4 result = 0;
                if (_Mode < 0.5) // Glow
                {
                    float glow = saturate(1 - r); result.rgb = _Color.rgb * glow * glow * (1 - age) * (1 - age);
                }
                else if (_Mode < 1.5) // Ring: hard front, ragged tail
                {
                    float2 around = uv / max(r, 0.001); // Round sampling: an angle would leave a seam.
                    float torn = AsuraNoise(around * 4.5 + _Life.w - _Life.y * 2.0) * 0.6 + AsuraNoise(around * 13.0 + _Life.w) * 0.4;
                    float front = smoothstep(1.0, 0.985, r) * smoothstep(0.985 - 0.09 * torn * (1.3 - age), 0.985, r);
                    float tail = smoothstep(0.35 + torn * 0.35, 0.95, r) * step(r, 0.985) * 0.3 * torn * torn;
                    result.rgb = (_Color.rgb * front + _Ember.rgb * tail * 2.0) * pow(saturate(1 - age), 1.5);
                    result.a = saturate(front * 0.35 * (1 - age));
                }
                else if (_Mode < 2.5) result = Cracks(uv);
                else if (_Mode < 3.5) // Column of energy, uv.y from the ground up
                {
                    float up = uv.y * 0.5 + 0.5;
                    float streak = AsuraNoise(float2(uv.x * 7.0 + _Life.w, up * 3.0 - _Life.y * 9.0));
                    float width = lerp(1.0, 0.55, up) * (0.75 + 0.25 * streak), side = abs(uv.x) / width;
                    float body = saturate(1 - side); float top = 1 - smoothstep(0.35, 1.0, up + streak * 0.25);
                    result.rgb = (_Color.rgb * smoothstep(0.45, 0.95, body) + float3(1.9, 0.5, 0.08) * body * body * (0.5 + streak)) * top * pow(saturate(1 - age), 1.3);
                    result.a = saturate(body * top * 0.35 * (1 - age));
                }
                else if (_Mode < 4.5) // Halo: broken strokes that close as the time runs out
                {
                    float turn = frac(atan2(uv.x, uv.y) / 6.2831853 + 0.5), mirrored = abs(turn - 0.5) * 2;
                    float lit = step(mirrored, _Data.x);
                    float stroke = step(0.16, frac(turn * 9.0 + _Life.y * 0.12)) * (1 - smoothstep(0.02, 0.05, abs(r - 0.88)));
                    float inner = step(0.45, frac(turn * 23.0 - _Life.y * 0.2)) * (1 - smoothstep(0.008, 0.02, abs(r - 0.74))) * 0.6;
                    float haze = exp(-abs(r - 0.86) * 16.0) * 0.3 * (0.7 + 0.3 * AsuraNoise(float2(turn * 24.0, _Life.y * 2.0))) * step(r, 1);
                    result.rgb = _Color.rgb * (stroke + inner + haze) * lerp(0.05, 1, lit) * smoothstep(1.0, 0.95, r);
                    result.a = saturate(stroke * 0.4 * lit);
                }
                else // Sparks: vertex colour, soft across
                {
                    float soft = saturate(1 - abs(uv.x)); soft *= saturate((uv.y + 1) * 0.6) * smoothstep(1.0, 0.8, uv.y);
                    result.rgb = input.color.rgb * input.color.a * smoothstep(0, 0.6, soft);
                }
                float2 screen = GetNormalizedScreenSpaceUV(input.positionCS); float sky; float3 world = AsuraWorld(screen, sky);
                result *= 1 - AsuraWarning(SampleSceneColor(screen), world);
                return result;
            }
            ENDHLSL
        }
    }
}
