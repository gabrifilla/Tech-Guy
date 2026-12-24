// Ico's scales: three flat tones per piece and an ink hull. It ignores every light on purpose, because the cyan lights
// of the rooms turn the purple into the blue of the floor. Drawn after the rest of the opaque world, so the stencil bit
// is only left where a scale is what the player really sees; WarningOverScales uses it to keep enemy warnings on top.
Shader "TechGuy/IcoScale"
{
    Properties
    {
        _Shadow ("Sombra", Color) = (0.22, 0, 0.502, 1)
        _Main ("Principal", Color) = (0.439, 0, 0.973, 1)
        _Ground ("No chao", Color) = (0.471, 0.345, 0.973, 1)
        _Light ("Faceta clara", Color) = (0.69, 0.502, 0.973, 1)
        _Edge ("Aresta", Color) = (0.969, 0.906, 1, 1)
        _Trail ("Rastro", Color) = (0.839, 0.788, 1, 1)
        _Crack ("Rachadura", Color) = (0.059, 0.035, 0.169, 1)
        _Star ("Estrela", Color) = (0.302, 0.859, 1, 1)
        _Core ("Centro da estrela", Color) = (1, 1, 1, 1)
        _Ink ("Contorno", Color) = (0.02, 0.012, 0.06, 1)
        _InkWidth ("Contorno em metros", Float) = 0.02
        [HideInInspector] _FloorY ("Chao", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+490" "RenderType" = "Opaque" }
        Stencil { Ref 64 WriteMask 64 Comp Always Pass Replace }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Shadow, _Main, _Ground, _Light, _Edge, _Trail, _Crack, _Star, _Core, _Ink;
            float _InkWidth, _FloorY;
        CBUFFER_END
        UNITY_INSTANCING_BUFFER_START(IcoScaleProps)
            UNITY_DEFINE_INSTANCED_PROP(float4, _Look) // x = palette row, y = flash, z = ink scale (below zero: white line), w = metres back in depth per metre of height
        UNITY_INSTANCING_BUFFER_END(IcoScaleProps)
        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 tone : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
        // Same place on the screen, farther in depth: the player stays in front of a fist of his own from any side.
        // It grows evenly with the height and stops short of the floor: nothing cuts it and its faces keep their order.
        float4 ClipBehind(float3 position, float back)
        {
            if (back > 0)
            {
                float3 ray = -GetWorldSpaceNormalizeViewDir(position);
                position += ray * (max(0, position.y - _FloorY) * min(back, 0.85 / max(0.2, -ray.y)));
            }
            return TransformWorldToHClip(position);
        }
        ENDHLSL

        Pass
        {
            Name "Ink"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            struct InkVaryings { float4 positionCS : SV_POSITION; nointerpolation half3 color : TEXCOORD0; };
            InkVaryings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                InkVaryings output;
                float4 look = UNITY_ACCESS_INSTANCED_PROP(IcoScaleProps, _Look);
                output.color = (half3)(look.z < 0 ? _Edge.rgb : _Ink.rgb);
                // Flat pieces carry no normal: their ink is already in the mesh, so the hull collapses.
                if (dot(input.normalOS, input.normalOS) < 0.01) { output.positionCS = float4(0, 0, 0, 1); return output; }
                float4x4 world = GetObjectToWorldMatrix();
                float3 x = float3(world._m00, world._m10, world._m20), y = float3(world._m01, world._m11, world._m21), z = float3(world._m02, world._m12, world._m22);
                // Inverse transpose of rotation * scale: the pieces are far from uniform.
                float3 normal = x * (input.normalOS.x / max(dot(x, x), 1e-6)) + y * (input.normalOS.y / max(dot(y, y), 1e-6)) + z * (input.normalOS.z / max(dot(z, z), 1e-6));
                float3 position = TransformObjectToWorld(input.positionOS.xyz) + SafeNormalize(normal) * _InkWidth * (look.z < 0 ? -2.2 * look.z : look.z);
                output.positionCS = ClipBehind(position, look.w);
                return output;
            }
            half4 Frag(InkVaryings input) : SV_Target { return half4(input.color, 1); }
            ENDHLSL
        }
        Pass
        {
            Name "Tones"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            struct ToneVaryings { float4 positionCS : SV_POSITION; nointerpolation half3 color : TEXCOORD0; };
            float3 Tone(float tone, float row)
            {
                // Fixed colours of the flat pieces.
                if (tone > 7.5) return _Ink.rgb;
                if (tone > 6.5) return _Edge.rgb;
                if (tone > 5.5) return _Trail.rgb;
                if (tone > 4.5) return _Core.rgb;
                if (tone > 3.5) return _Star.rgb;
                if (tone > 2.5) return _Crack.rgb;
                // Scales: lit side, other side, underside. Rows: main, bright, deep, ground, bright ground.
                float3 a, b, c;
                if (row < 0.5) { a = _Light.rgb; b = _Main.rgb; c = _Shadow.rgb; }
                else if (row < 1.5) { a = _Edge.rgb; b = _Light.rgb; c = _Main.rgb; }
                else if (row < 2.5) { a = _Main.rgb; b = _Shadow.rgb; c = _Shadow.rgb * 0.45; }
                else if (row < 3.5) { a = _Light.rgb; b = _Ground.rgb; c = _Shadow.rgb; }
                else { a = lerp(_Light.rgb, _Edge.rgb, 0.55); b = _Light.rgb; c = _Ground.rgb; }
                return tone < 0.5 ? a : tone < 1.5 ? b : c;
            }
            ToneVaryings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                ToneVaryings output;
                float4 look = UNITY_ACCESS_INSTANCED_PROP(IcoScaleProps, _Look);
                output.positionCS = ClipBehind(TransformObjectToWorld(input.positionOS.xyz), look.w);
                output.color = (half3)lerp(Tone(input.tone.x, look.x), _Edge.rgb, saturate(look.y));
                return output;
            }
            half4 Frag(ToneVaryings input) : SV_Target { return half4(input.color, 1); }
            ENDHLSL
        }
    }
}
