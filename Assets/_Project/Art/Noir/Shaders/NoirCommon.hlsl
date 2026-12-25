#ifndef TECHGUY_NOIR_COMMON
#define TECHGUY_NOIR_COMMON
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// 0 = the city is lit, 1 = blackout. Written only by NoirRoomArt; nothing outside the noir reads it.
float _NoirBlackout;

// Every tone of the noir is written as the eye sees it (0 black, 1 white) and leaves here without hue.
half4 NoirInk(float tone, float alpha) { return half4(SRGBToLinear(saturate(tone).xxx), alpha); }

float NoirHash(float2 p) { p = frac(p * float2(.1031, .1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x * 7.13 + p.y); }
float NoirNoise(float2 p)
{
    float2 c = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
    return lerp(lerp(NoirHash(c), NoirHash(c + float2(1, 0)), f.x), lerp(NoirHash(c + float2(0, 1)), NoirHash(c + 1), f.x), f.y);
}

half NoirShadow(float3 positionWS) { return GetMainLight(TransformWorldToShadowCoord(positionWS)).shadowAttenuation; }

// Paving in world metres, so floor, light pools and passages continue each other. x = joint, y = shade of the slab.
float2 NoirSlabs(float2 p)
{
    const float size = 1.6;
    float pixel = max(fwidth(p.x), fwidth(p.y));
    float row = floor(p.y / size);
    p.x += frac(row * .5) * size;
    float2 cell = floor(p / size), f = abs(frac(p / size) - .5);
    float edge = (.5 - max(f.x, f.y)) * size;
    return float2(1 - smoothstep(.022, .022 + pixel * 1.3, edge), NoirHash(cell + 17));
}

// Rings of the drops that hit the floor.
float NoirRipples(float2 p)
{
    const float size = 1.15;
    float pixel = max(fwidth(p.x), fwidth(p.y));
    float2 cell = floor(p / size); float seed = NoirHash(cell + 3), age = frac(_Time.y * .8 + seed * 7);
    float2 centre = (cell + .35 + .3 * float2(NoirHash(cell + 9), NoirHash(cell + 21))) * size;
    float ring = abs(length(p - centre) - age * .34);
    return (1 - smoothstep(.008, .008 + pixel * 1.4, ring)) * (1 - age) * step(.45, seed);
}

float NoirPuddle(float2 p) { return smoothstep(.55, .59, NoirNoise(p * .23) * .72 + NoirNoise(p * .95) * .28); }
// Reflections stretch towards the camera, which always looks along +z.
float NoirSmear(float2 p) { return smoothstep(.6, .86, NoirNoise(float2(p.x * 1.9, p.y * .13))); }

void NoirDither(float4 positionCS, float opacity)
{
    uint2 pixel = (uint2)positionCS.xy & 3;
    const float thresholds[16] = { .03125, .53125, .15625, .65625, .78125, .28125, .90625, .40625,
        .21875, .71875, .09375, .59375, .96875, .46875, .84375, .34375 };
    clip(opacity - thresholds[pixel.y * 4 + pixel.x]);
}

float3 _LightDirection;
float4 NoirShadowClip(float3 positionOS, float3 normalOS)
{
    float3 position = TransformObjectToWorld(positionOS);
    return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(position, TransformObjectToWorldNormal(normalOS), _LightDirection)));
}
#endif
