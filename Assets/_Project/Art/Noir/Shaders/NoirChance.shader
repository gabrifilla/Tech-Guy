// Marks of the fight on the floor of the noir. Shape 0: ring that empties like a clock, in the lilac of Dante and Ico: the window
// to strike the boss. Shape 1: life of a lamp, a chalk ring cut in one stroke per point. Shape 2: cased beam along a line.
// Shape 3: edge of a light pool that beats, white, while bursting its lamp floors the boss. Everything carries a black casing:
// it reads on the white pool and on the dark floor alike.
Shader "Tech Guy/Noir/Chance"
{
    Properties
    {
        [MainColor] _BaseColor ("Cor", Color) = (.64,.34,1,1)
        [Enum(Relogio,0,Vida,1,Fio,2,Borda,3)] _Shape ("Forma", Float) = 0
        _Level ("Força", Range(0,1)) = 1
        _Urgent ("Chance garantida", Range(0,1)) = 0
        _Radius ("Raio do anel em metros", Float) = 1.15
        _Fill ("Quanto resta do anel", Range(0,1)) = 1
        _Length ("Comprimento do fio em metros", Float) = 1
        _Flow ("Contas que correm no fio", Range(0,1)) = 0
        _Max ("Pontos do poste", Float) = 3
        _Hits ("Pontos que restam", Float) = 3
        _Before ("Pontos antes do último golpe", Float) = 3
        _Break ("Quebra do último golpe", Range(0,1)) = 1
    }
    SubShader
    {
        // After the additive cone of the lamp, before the transparent filling of the red warnings.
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
                float4 _BaseColor;
                float _Shape, _Level, _Urgent, _Radius, _Fill, _Length, _Flow, _Max, _Hits, _Before, _Break;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float2 p : TEXCOORD0; };
            // p: metres from the centre, or along and across (beam).
            Varyings Vert(float4 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o; float3 positionWS = TransformObjectToWorld(positionOS.xyz);
                o.p = _Shape > 1.5 && _Shape < 2.5 ? uv : positionWS.xz - TransformObjectToWorld(float3(0, 0, 0)).xz;
                o.positionCS = TransformWorldToHClip(positionWS); return o;
            }
            float Band(float distance, float halfWidth, float pixel) { return 1 - smoothstep(halfWidth, halfWidth + pixel, abs(distance)); }
            float Fill(float distance, float pixel) { return 1 - smoothstep(0, pixel, distance); }
            half4 Frag(Varyings i) : SV_Target
            {
                const float Turn = 6.2831853;
                float d = length(i.p), pixel = max(fwidth(i.p.x), fwidth(i.p.y)), across = fwidth(i.p.y), a = atan2(i.p.x, i.p.y);
                float breath = .5 + .5 * sin(_Time.y * lerp(4, 9, _Urgent)), ink = 0, dark = 0, tint = 0; float3 color = _BaseColor.rgb;
                if (_Shape < .5)
                {
                    float width = lerp(.04, .1, _Level) + .05 * _Urgent + .025 * breath * _Level;
                    // Empties clockwise from the top of the screen; the black casing stays as the empty dial.
                    float left = step(1 - _Fill, frac(a / Turn + 1));
                    ink = Band(d - _Radius, width, pixel) * left; dark = Band(d - _Radius, width + .07, pixel);
                    // Thin ring that closes on the target.
                    float phase = frac(_Time.y * lerp(.5, 1.1, _Urgent));
                    ink = max(ink, Band(d - lerp(_Radius, .3, phase), .03 + .025 * _Urgent, pixel) * smoothstep(0, .2, phase) * .8);
                    tint = step(d, _Radius) * .2 * _Level;
                    // Four arrows pointing in.
                    float arc = abs(frac(a / Turn * 4) - .5) * Turn / 4 * d, out_ = d - _Radius - width - .14 - .12 * breath;
                    float arrow = step(0, out_) * step(out_, .42) * step(arc, out_ * .6), casing = step(-.1, out_) * step(out_, .49) * step(arc, (out_ + .1) * .6 + .04);
                    ink = max(ink, arrow * _Urgent); dark = max(dark, casing * _Urgent);
                }
                else if (_Shape < 1.5)
                {
                    // Stroke 0 faces the camera and is the last one lost.
                    float turn = frac(a / Turn + .5 + .5 / _Max) * _Max, k = floor(turn), along = frac(turn), arc = Turn / _Max * _Radius;
                    float rough = (NoirNoise(i.p * 11 + 40) - .5) * .03, off = d - _Radius, end = .11 - (.5 - abs(along - .5)) * arc;
                    float whole = step(k + .5, _Hits), breaking = step(_Hits, k + .5) * step(k + .5, _Before) * step(_Break, .999);
                    float stroke = max(abs(off) - .05 + rough, end); // thicker and thinner, like a hand would
                    ink = Fill(stroke, pixel) * lerp(.35, 1, step(.24, NoirNoise(i.p * 17 + 60))) * whole; // bare spots of the chalk
                    dark = Fill(stroke - .04, pixel) * whole;
                    // The stroke just lost cracks into bits that leave the ring and shrink.
                    float bits = max(2, floor(arc / .3)), bit = floor(along * bits), side = NoirHash(float2(bit + 3, k + 11)) - .5;
                    float broken = max(abs(off - side * 1.1 * _Break) - .06 * (1 - _Break), (abs(frac(along * bits) - .5) - .46 * (1 - _Break)) * arc / bits);
                    ink = max(ink, Fill(broken, pixel) * breaking); dark = max(dark, Fill(broken - .035, pixel) * breaking);
                    // What is gone: a grey scratch, almost nothing.
                    float scratch = Fill(max(abs(off) - .012, end), pixel) * (1 - whole) * .4;
                    tint = scratch; color *= lerp(1, .45, step(max(ink, dark), scratch));
                }
                else if (_Shape > 2.5)
                {
                    // Grows inwards: the outside stays on the exact edge of the rule. _Fill goes with the lamp that is being put out.
                    float left = step(1 - _Fill, a / Turn + .5), width = lerp(.2 + .16 * breath, .3 + .26 * breath, _Urgent) * _Level, off = d - _Radius;
                    ink = Band(off + width * .5, width * .5, pixel) * left; dark = Band(off + width * .5, width * .5 + .1, pixel);
                    // The lamp he is putting out: a second ring beats against the first.
                    float second = off + 1 - .22 * breath;
                    ink = max(ink, Band(second, .07, pixel) * _Urgent * left); dark = max(dark, Band(second, .15, pixel) * _Urgent * left);
                }
                else
                {
                    float c = abs(i.p.y - .5) * 2, bead = _Flow * step(.55, frac(i.p.x * _Length * .7 - _Time.y * 2.6)), core = lerp(.5, .76, bead);
                    ink = 1 - smoothstep(core - across * 2, core, c); dark = 1 - smoothstep(1 - across * 2, 1, c);
                }
                float alpha = max(max(ink, dark), tint);
                color *= max(ink, tint * (1 - dark)) / max(alpha, .001);
                return half4(color, alpha * saturate(_Level * 2.2));
            }
            ENDHLSL
        }
    }
}
