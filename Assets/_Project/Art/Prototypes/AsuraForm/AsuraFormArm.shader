// Prototype of the Asura Form only. One spectral arm (or the giant fist) as a distance field marched inside a box: a
// real closed fist with knuckles, thumb and a forearm that thickens, with a single clean surface and no depth written,
// so an enemy warning drawn later is never cut by it.
Shader "Hidden/TechGuy/Prototype/AsuraFormArm"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-10" "RenderType" = "Transparent" }
        Pass
        {
            ZTest Always ZWrite Off Cull Front
            Blend One OneMinusSrcAlpha, Zero One
            HLSLPROGRAM
            #pragma target 4.5
            #pragma editor_sync_compilation
            #pragma vertex Vert
            #pragma fragment Frag
            #include "AsuraFormCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Shoulder, _Elbow; // xyz, w = radius
                float4 _Fist;             // xyz, w = half size
                float4 _FistForward;      // xyz, w = side
                float4 _FistUp;           // xyz, w = seed
                float4 _Look;             // x = dissolve, y = heat, z = clock
                float4 _BoxCenter, _BoxHalf;
            CBUFFER_END

            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };
            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings output; output.positionWS = TransformObjectToWorld(positionOS.xyz); output.positionCS = TransformWorldToHClip(output.positionWS); return output;
            }

            float Join(float a, float b, float k) { float h = saturate(0.5 + 0.5 * (b - a) / k); return lerp(b, a, h) - k * h * (1 - h); }
            float Capsule(float3 p, float3 a, float3 b, float ra, float rb)
            {
                float3 ab = b - a; float h = saturate(dot(p - a, ab) / max(dot(ab, ab), 0.00001)); return length(p - a - ab * h) - lerp(ra, rb, h);
            }
            float Block(float3 p, float3 extent, float round) { float3 q = abs(p) - extent + round; return length(max(q, 0)) + min(max(q.x, max(q.y, q.z)), 0) - round; }

            // Unit fist: +z = knuckles, +y = back of the hand, thumb on the inner side.
            float Hand(float3 p)
            {
                p.x *= _FistForward.w;
                float palm = Block(p - float3(0, 0.02, -0.05), float3(0.8, 0.56, 0.62), 0.26);
                float finger = clamp(round((p.x + 0.6) / 0.4), 0, 3); float3 q = p; q.x -= finger * 0.4 - 0.6;
                float drop = abs(finger - 1.4) * 0.05;
                float front = Capsule(q, float3(0, 0.36 - drop, 0.6 - drop), float3(0, -0.34, 0.66 - drop), 0.215, 0.19);
                float knuckle = length(q - float3(0, 0.46 - drop, 0.46 - drop)) - 0.235;
                float thumb = Capsule(p, float3(-0.78, -0.12, 0.05), float3(-0.18, -0.4, 0.8), 0.24, 0.2);
                return Join(Join(palm, min(front, knuckle), 0.07), thumb, 0.06);
            }

            float Field(float3 p)
            {
                float size = _Fist.w; float3 f = _FistForward.xyz, u = _FistUp.xyz, r = cross(u, f), local = (p - _Fist.xyz) / size;
                float hand = Hand(float3(dot(local, r), dot(local, u), dot(local, f))) * size;
                float3 wrist = _Fist.xyz - f * size * 0.72;
                float upper = Capsule(p, _Shoulder.xyz, _Elbow.xyz, _Shoulder.w, _Elbow.w);
                float3 middle = lerp(_Elbow.xyz, wrist, 0.45);
                float fore = Join(Capsule(p, _Elbow.xyz, middle, _Elbow.w, size * 0.68), Capsule(p, middle, wrist, size * 0.68, size * 0.46), size * 0.1);
                return Join(Join(upper, fore, size * 0.2), hand, size * 0.09);
            }

            float3 Normal(float3 p)
            {
                float e = _Fist.w * 0.025; float2 k = float2(1, -1);
                return normalize(k.xyy * Field(p + k.xyy * e) + k.yyx * Field(p + k.yyx * e) + k.yxy * Field(p + k.yxy * e) + k.xxx * Field(p + k.xxx * e));
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float3 eye = GetCameraPositionWS(), ray = normalize(input.positionWS - eye);
                float3 inverse = 1.0 / (abs(ray) < 0.00001 ? 0.00001 : ray), a = (_BoxCenter.xyz - _BoxHalf.xyz - eye) * inverse, b = (_BoxCenter.xyz + _BoxHalf.xyz - eye) * inverse;
                float3 low = min(a, b), high = max(a, b);
                float t = max(max(low.x, max(low.y, low.z)), 0), end = min(high.x, min(high.y, high.z));
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float sky; float3 behind = AsuraWorld(uv, sky); float wall = sky > 0.5 ? 10000 : length(behind - eye);
                end = min(end, wall + 0.05);

                float size = _Fist.w, nearest = 1000, best = t; bool hit = false;
                [loop] for (int i = 0; i < 44; i++)
                {
                    if (t > end) break;
                    float d = Field(eye + ray * t);
                    if (d < nearest) { nearest = d; best = t; }
                    if (d < size * 0.012) { hit = true; break; }
                    t += d * 0.85;
                }

                float3 p = eye + ray * (hit ? t : best);
                // 0 at the shoulder, 1 at the fist: the arm condenses along the way.
                float3 whole = _Fist.xyz - _Shoulder.xyz; float along = saturate(dot(p - _Shoulder.xyz, whole) / max(dot(whole, whole), 0.0001));
                float2 flow = float2(along * 5.0 - _Look.z * 1.9, dot(p, _FistUp.xyz) * 2.2 / max(size, 0.2) + _FistUp.w);
                float energy = AsuraNoise(flow * 1.6) * 0.65 + AsuraNoise(flow * 4.1) * 0.35;
                float torn = energy + along * 0.25 - _Look.x * 1.35, heat = _Look.y;
                float warning = 1 - 0.88 * AsuraWarning(SampleSceneColor(uv), behind);
                float presence = smoothstep(0.0, 0.3, along + 0.05);
                if (!hit)
                {
                    float aura = exp(-max(nearest, 0) * 7.0 / max(size, 0.15)) * (0.2 + 0.35 * heat) * presence * (1 - _Look.x);
                    return float4(float3(1.5, 0.36, 0.06) * aura * (0.6 + energy * 0.7), 0) * warning;
                }
                if (torn < 0) discard;

                float3 n = Normal(p); float facing = saturate(dot(n, -ray));
                float lit = dot(n, normalize(float3(-0.35, 0.85, -0.4))) * 0.5 + 0.5;
                // Three flat tones like the rest of the game, a white-hot core seen through the middle and a bright contour.
                float3 tone = lit > 0.72 ? float3(1.1, 0.34, 0.06) : lit > 0.45 ? float3(0.6, 0.1, 0.02) : float3(0.2, 0.018, 0.015);
                float contour = smoothstep(0.42, 0.24, facing), core = pow(facing, 3.0) * smoothstep(0.45, 0.8, energy) * (0.35 + 0.65 * along);
                float3 color = tone * (0.8 + energy * 0.4) + float3(1.9, 0.95, 0.32) * core * 0.4 + float3(2.1, 1.25, 0.5) * contour;
                // Dark gaps between the fingers: without them a fist this small reads as a block.
                float3 palm = (p - _Fist.xyz) / size; float finger = dot(palm, cross(_FistUp.xyz, _FistForward.xyz)) * _FistForward.w, ahead = dot(palm, _FistForward.xyz);
                float gap = abs(frac((finger + 0.8) / 0.4 + 0.5) - 0.5) * 0.4;
                float crease = smoothstep(0.075, 0.03, gap) * smoothstep(0.2, 0.4, ahead) * step(abs(finger), 0.62);
                color *= 1 - 0.78 * crease;
                color += float3(1.6, 0.8, 0.3) * heat * (0.25 + 0.75 * along) * 0.32;
                color += float3(2.4, 1.1, 0.3) * smoothstep(0.1, 0.0, torn) * step(0.01, _Look.x);
                // See-through at rest, so an enemy behind an arm is still an enemy; solid while it strikes.
                float alpha = lerp(0.2, lerp(0.7, 0.95, saturate(heat * 1.5)), presence * smoothstep(0.05, 0.6, along)) * saturate((wall - t) * 9.0 + 0.1) * warning;
                return float4(color * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
