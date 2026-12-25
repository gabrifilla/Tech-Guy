// Low light on a wooden floor, many shapes in one mesh: uv is -1 to 1 over a disc, or across a beam whose uv.y runs from its source (0) to
// its end (1); uv2 = strength and shape (0 disc, 1 beam). It only pales what is below, so the boards stay in sight. With _Dust on it is a
// flat grey puff of a particle instead.
Shader "Tech Guy/Noir/House Light"
{
    Properties
    {
        _Tone ("Luz", Range(0,1)) = .95
        _Level ("Força", Range(0,1)) = 1
        _ShadowTone ("Quanto sobra na sombra", Range(0,1)) = .3
        [Toggle] _Dust ("É poeira de partícula", Float) = 0
        [HideInInspector] _NoirContour ("Contorno da sala", 2D) = "white" {}
        [HideInInspector] _NoirContourArea ("Onde fica o contorno; zero não corta", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+45" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "NoirCommon.hlsl"
            #include "NoirContour.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Tone, _Level, _ShadowTone, _Dust;
                float4 _NoirContourArea;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float4 how : TEXCOORD1; half alpha : TEXCOORD2; };
            Varyings Vert(float4 positionOS : POSITION, float2 uv : TEXCOORD0, float2 how : TEXCOORD1, half4 color : COLOR)
            {
                Varyings o; o.positionWS = TransformObjectToWorld(positionOS.xyz); o.positionCS = TransformWorldToHClip(o.positionWS);
                o.how = float4(_Dust > .5 ? uv * 2 - 1 : uv, how); o.alpha = color.a; return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.how.xy; float d = length(uv), pixel = fwidth(d);
                if (_Dust > .5)
                {
                    float a = atan2(uv.y, uv.x), edge = .9 + .1 * sin(a * 5 + 1);
                    return NoirInk(_Tone, (1 - smoothstep(edge - pixel, edge, d)) * i.alpha * _Level);
                }
                NoirCutAtContour(i.positionWS.xz, _NoirContourArea);
                float shape = i.how.w < .5 ? 1 - smoothstep(1 - pixel, 1, d) : (1 - smoothstep(.93, 1, abs(uv.x))) * saturate(1 - uv.y);
                return NoirInk(_Tone, shape * i.how.z * _Level * lerp(_ShadowTone, 1, NoirShadow(i.positionWS)) * lerp(1, .3, _NoirBlackout));
            }
            ENDHLSL
        }
    }
}
