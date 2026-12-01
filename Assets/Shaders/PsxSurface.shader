Shader "HHM/PSX Surface"
{
    Properties
    {
        [MainTexture] _MainTex ("Surface / wall", 2D) = "white" {}
        _FloorTex ("Floor", 2D) = "white" {}
        _CeilingTex ("Ceiling", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1,1,1,1)
        [Enum(Architecture,0,MeshUV,1,World,2)] _Projection ("Texture projection", Float) = 0
        _WorldScale ("World texture repeats per unit", Float) = 0.45
        _Cutoff ("Alpha cutout", Range(0,1)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull [_Cull]

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
        TEXTURE2D(_FloorTex); SAMPLER(sampler_FloorTex);
        TEXTURE2D(_CeilingTex); SAMPLER(sampler_CeilingTex);

        CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            half4 _BaseColor;
            float _Projection;
            float _WorldScale;
            float _Cutoff;
            float _Cull;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            float2 uv : TEXCOORD2;
            half fog : TEXCOORD3;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        Varyings SurfaceVertex(Attributes input)
        {
            Varyings output = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
            output.positionCS = TransformWorldToHClip(output.positionWS);
            float3 normalOS = dot(input.normalOS, input.normalOS) > 0.1 ? input.normalOS : float3(0,0,-1);
            output.normalWS = TransformObjectToWorldNormal(normalOS);
            output.uv = TRANSFORM_TEX(input.uv, _MainTex);
            output.fog = ComputeFogFactor(output.positionCS.z);

            if (output.positionCS.w > 0.15)
            {
                // Snap to a slightly finer grid than the color pass to limit motion shimmer.
                float2 grid = float2(360.0 * _ScaledScreenParams.x / _ScaledScreenParams.y, 360.0) * 0.5;
                float2 ndc = output.positionCS.xy / output.positionCS.w;
                output.positionCS.xy = round(ndc * grid) / grid * output.positionCS.w;
            }
            return output;
        }

        half4 SampleSurface(Varyings input)
        {
            if (_Projection > 0.5 && _Projection < 1.5)
                return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv) * _BaseColor;

            float3 position = input.positionWS * _WorldScale;
            half3 axis = abs(input.normalWS);
            if (axis.y > max(axis.x, axis.z))
            {
                if (_Projection < 0.5)
                    return (input.normalWS.y > 0 ? SAMPLE_TEXTURE2D(_FloorTex, sampler_FloorTex, position.xz)
                                                : SAMPLE_TEXTURE2D(_CeilingTex, sampler_CeilingTex, position.xz)) * _BaseColor;
                return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, position.xz) * _BaseColor;
            }

            float2 wallUV = axis.x > axis.z ? position.zy : position.xy;
            return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, wallUV) * _BaseColor;
        }

        half3 DiffuseLight(Light light, half3 normal)
        {
            return light.color * (saturate(dot(normal, light.direction)) * light.distanceAttenuation * light.shadowAttenuation);
        }

        half4 SurfaceFragment(Varyings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
            half4 surface = SampleSurface(input);
            clip(surface.a - _Cutoff);
            half3 normal = normalize(input.normalWS) * IS_FRONT_VFACE(face, 1.0, -1.0);
            half3 light = DiffuseLight(GetMainLight(TransformWorldToShadowCoord(input.positionWS)), normal);
            uint lightCount = GetAdditionalLightsCount();
            LIGHT_LOOP_BEGIN(lightCount)
                light += DiffuseLight(GetAdditionalLight(lightIndex, input.positionWS, half4(1,1,1,1)), normal);
            LIGHT_LOOP_END

            // A soft shoulder preserves the texture when the beam is close to a surface.
            half3 color = surface.rgb * (light / (1.0h + light * 0.48h));
            return half4(MixFog(color, input.fog), 1);
        }
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForwardOnly" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex SurfaceVertex
            #pragma fragment SurfaceFragment
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            float3 _LightDirection;
            float3 _LightPosition;

            Varyings ShadowVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 position = TransformObjectToWorld(input.positionOS.xyz);
                float3 normal = TransformObjectToWorldNormal(input.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 direction = normalize(_LightPosition - position);
                #else
                    float3 direction = _LightDirection;
                #endif
                output.positionCS = TransformWorldToHClip(ApplyShadowBias(position, normal, direction));
                output.positionCS = ApplyShadowClamping(output.positionCS);
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                return output;
            }

            half4 ShadowFragment(Varyings input) : SV_Target
            {
                if (_Cutoff > 0)
                    clip(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).a * _BaseColor.a - _Cutoff);
                return 0;
            }
            ENDHLSL
        }
    }
}
