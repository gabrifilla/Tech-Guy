// Danger of the scenery: black and white stripes that swap places, never red. The state is read from the colours that
// ElectricFloorStrip already writes (dark = idle, amber = warning, pale blue = discharge), so its code stays the same.
// With _Track on, the same rectangle is the bed of the tram: always drawn, and the warning runs over it.
Shader "Tech Guy/Noir/Hazard"
{
    Properties
    {
        [MainColor] _BaseColor ("Estado (escrito pelo perigo)", Color) = (.9,.55,.12,1)
        [HDR] _EmissionColor ("Escrito pelo perigo", Color) = (0,0,0,1)
        _Stripe ("Listra em metros", Float) = .38
        _Blink ("Trocas por segundo", Float) = 5
        [HideInInspector] _Track ("Leito do bonde (escrito pelo bonde)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+52" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "NoirCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor, _EmissionColor;
                float _Stripe, _Blink, _Track;
            CBUFFER_END
            // uv: metres from the centre. uv2: half of the size, or minus the radius of a circle.
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float4 area : TEXCOORD1; };
            Varyings Vert(float4 positionOS : POSITION, float2 uv : TEXCOORD0, float2 extent : TEXCOORD1)
            { Varyings o; o.positionWS = TransformObjectToWorld(positionOS.xyz); o.positionCS = TransformWorldToHClip(o.positionWS); o.area = float4(uv, extent); return o; }
            float Band(float distance, float halfWidth, float pixel) { return 1 - smoothstep(halfWidth, halfWidth + pixel, abs(distance)); }
            // Ballast darker than the paving, sleepers, two cased rails, a clear border on the exact width of the danger and arrows
            // towards local +z, where the tram goes. m: metres from the centre. During the warning the arrows run between the stripes.
            float Bed(float2 m, float2 size, float2 p, float pixel, bool warning, float stripe)
            {
                float x = abs(m.x), run = m.y + x * .8 - (warning ? _Time.y * 5 : 0), arrow = (frac(run / 2.4) - .5) * 2.4;
                float arrows = max(Band(arrow, .1, pixel), Band(arrow - .42, .1, pixel)) * step(x, size.x * .28);
                float tone;
                if (warning) tone = x < size.x * .36 ? arrows : stripe;
                else
                {
                    tone = .025 + .045 * NoirHash(floor(m * 9)) + NoirSmear(p) * .05 + NoirRipples(p) * .25;
                    tone = lerp(tone, .2, Band((frac(m.y / .8 + .5) - .5) * .8, .13, pixel) * step(x, size.x * .8));
                    tone = lerp(tone, .5, arrows);
                }
                float rail = x - size.x * .58; // where NoirTramLook lays the solid ones
                tone = lerp(tone, .01, Band(rail, .14, pixel)); tone = lerp(tone, .9, Band(rail, .055, pixel));
                tone = lerp(tone, warning ? 1 : .8, step(size.x - x, .09));
                return tone * (warning ? 1 : lerp(1, .5, _NoirBlackout));
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.positionWS.xz, inside = i.area.zw - abs(i.area.xy);
                float edge = i.area.z < 0 ? -i.area.z - length(i.area.xy) : min(inside.x, inside.y);
                float pixel = max(fwidth(i.area.x), fwidth(i.area.y));
                bool discharge = _BaseColor.b > .8, warning = !discharge && _BaseColor.r > .5;
                if (discharge)
                {
                    float2 q = p * 2.4 + floor(_Time.y * 22) * 3.7;
                    return NoirInk(step(.09, abs(NoirNoise(q) - .5)), 1);
                }
                if (warning)
                {
                    float stripe = step(.5, frac((i.area.x + i.area.y) / (_Stripe * 2) + .5 * step(.5, frac(_Time.y * _Blink * .5))));
                    return NoirInk(_Track > .5 ? Bed(i.area.xy, i.area.zw, p, pixel, true, stripe) : edge < .07 ? 1 : stripe, 1);
                }
                if (_Track > .5) return NoirInk(Bed(i.area.xy, i.area.zw, p, pixel, false, 0), 1);
                float dash = step(.4, frac((i.area.x + i.area.y) * 1.6));
                float tone = .07 + NoirSmear(p) * .3 + NoirRipples(p) * .6;
                return NoirInk(edge < .06 ? dash * .75 : tone, 1);
            }
            ENDHLSL
        }
    }
}
