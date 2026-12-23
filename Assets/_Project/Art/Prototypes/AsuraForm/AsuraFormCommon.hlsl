#ifndef TECHGUY_ASURA_FORM_COMMON
#define TECHGUY_ASURA_FORM_COMMON
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

float AsuraHash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
float2 AsuraHash2(float2 p) { return float2(AsuraHash(p), AsuraHash(p + 17.7)); }
float AsuraNoise(float2 p)
{
    float2 cell = floor(p), f = frac(p); f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(AsuraHash(cell), AsuraHash(cell + float2(1, 0)), f.x), lerp(AsuraHash(cell + float2(0, 1)), AsuraHash(cell + float2(1, 1)), f.x), f.y);
}

float3 AsuraWorld(float2 uv, out float sky)
{
    float depth = SampleSceneDepth(uv);
    #if UNITY_REVERSED_Z
        sky = step(depth, 0.00001);
    #else
        sky = step(0.99999, depth);
        depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, depth);
    #endif
    return ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
}

// The enemy warning lines are opaque, pure and unlit: vivid (red, amber, cyan) or plain white. Lit scenery is neither.
// Every effect of the prototype gives way over them, and the dark world does not touch them.
// The warm lamps of the form also make a grey floor vivid, so close to them the bar is higher.
float4 _AsuraFormBody, _AsuraFormBlast; // xyz, w = intensity
float AsuraLamp(float4 lamp, float3 world) { float3 to = world - lamp.xyz; return 0.35 * lamp.w / max(dot(to, to), 0.25); }
float AsuraWarning(float3 scene, float3 world)
{
    float lit = AsuraLamp(_AsuraFormBody, world) + AsuraLamp(_AsuraFormBlast, world);
    float high = max(scene.r, max(scene.g, scene.b)), low = min(scene.r, min(scene.g, scene.b));
    // The lamps are orange: they can never make a floor pure red or blue, so those two are safe right beside him.
    float vivid = high - low, red = smoothstep(0.34, 0.24, scene.g / max(high, 0.001)) * smoothstep(0.34, 0.24, scene.b / max(high, 0.001)) * smoothstep(0.25, 0.4, vivid);
    float cool = smoothstep(0.02, 0.12, scene.b - scene.r) * smoothstep(0.45, 0.65, vivid);
    return saturate(max(max(red, cool), max(smoothstep(0.5 + lit, 0.72 + lit, high - low), smoothstep(0.93 + lit, 1.0 + lit, low))));
}
#endif
