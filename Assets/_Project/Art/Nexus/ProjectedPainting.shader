// Etapa 5N · N2 (14/11/2026): a room painting projected onto the gray-box geometry from the exact camera pose the reference
// was captured from (camera projection mapping). Unlit: the painting already carries its light. The projector's
// view-projection matrix is stored as four row vectors so it is serialized with the material.
Shader "TechGuy/ProjectedPainting"
{
    Properties
    {
        _MainTex ("Painting", 2D) = "black" {}
        _Row0 ("Projector row 0", Vector) = (1,0,0,0)
        _Row1 ("Projector row 1", Vector) = (0,1,0,0)
        _Row2 ("Projector row 2", Vector) = (0,0,1,0)
        _Row3 ("Projector row 3", Vector) = (0,0,0,1)
        _Fallback ("Outside the painting", Color) = (0.05, 0.06, 0.09, 1)
        _Brightness ("Brightness", Range(0.5, 2)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "Unlit"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Row0, _Row1, _Row2, _Row3;
                float4 _Fallback;
                float _Brightness;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings vert (Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            half4 frag (Varyings input) : SV_Target
            {
                float4 p = float4(input.positionWS, 1);
                float4 clip = float4(dot(_Row0, p), dot(_Row1, p), dot(_Row2, p), dot(_Row3, p));
                if (clip.w <= 0.0001) return _Fallback;
                float2 uv = clip.xy / clip.w * 0.5 + 0.5;
                if (any(uv < 0) || any(uv > 1)) return _Fallback;
                half4 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                return half4(color.rgb * _Brightness, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; };
            float4 vert (Attributes input) : SV_POSITION { return TransformObjectToHClip(input.positionOS.xyz); }
            half4 frag () : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
