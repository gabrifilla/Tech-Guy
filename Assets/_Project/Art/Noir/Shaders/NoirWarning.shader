// Warning of an enemy attack inside a noir room: flat colour, exact shape, cut at the edge of the room so it never hangs over
// the void. One material for the line (opaque) and one for the filling (blended).
Shader "Tech Guy/Noir/Warning"
{
    Properties
    {
        [MainColor] _BaseColor ("Cor", Color) = (1,.03,.07,1)
        _Lift ("Altura sobre o piso", Float) = .07
        [Enum(UnityEngine.Rendering.BlendMode)] _Src ("Origem", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _Dst ("Destino", Float) = 0
        [Toggle] _ZWrite ("Escreve profundidade", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend [_Src] [_Dst], Zero One
            ZWrite [_ZWrite] Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "NoirCommon.hlsl"
            #include "NoirContour.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float _Lift, _Src, _Dst, _ZWrite;
            CBUFFER_END
            // Smallest and largest xz of the room of the fight, written by NoirRoomArt. All zero = nothing is cut.
            float4 _NoirArena;
            // The same for a room with a drawn contour, which is cut along its walls. All zero = only the box above.
            float4 _NoirContourArea;
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };
            Varyings Vert(float4 positionOS : POSITION)
            // On the floor (y 0 in every noir room): the line of a shot is born at the height of the gun and would cover the legs.
            { Varyings o; o.positionWS = TransformObjectToWorld(positionOS.xyz); o.positionWS.y = _Lift; o.positionCS = TransformWorldToHClip(o.positionWS); return o; }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 inside = min(i.positionWS.xz - _NoirArena.xy, _NoirArena.zw - i.positionWS.xz);
                if (_NoirArena.z > _NoirArena.x) clip(min(inside.x, inside.y));
                NoirCutAtContour(i.positionWS.xz, _NoirContourArea);
                return (half4)_BaseColor;
            }
            ENDHLSL
        }
    }
}
