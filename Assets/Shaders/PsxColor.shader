Shader "Hidden/HHM/PSX Color"
{
    Properties
    {
        [HideInInspector] _SceneSource ("Camera color", 2D) = "black" {}
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            ZTest Always
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            TEXTURE2D_X(_SceneSource);

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float height = min(270.0, _ScreenParams.y);
                float2 grid = float2(round(height * _ScreenParams.x / _ScreenParams.y), height);
                float2 pixel = floor(saturate(input.texcoord) * grid);
                float2 uv = (pixel + 0.5) / grid;
                half3 sceneColor = SAMPLE_TEXTURE2D_X_LOD(_SceneSource, sampler_PointClamp, uv, 0).rgb;
                half3 color = LinearToSRGB(saturate(sceneColor));

                static const half bayer[16] = {0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5};
                uint2 cell = (uint2)pixel & 3u;
                half threshold = (bayer[cell.x + cell.y * 4u] + 0.5h) / 16.0h;
                color = floor(color * 31.0h + threshold) / 31.0h;
                return half4(SRGBToLinear(color), 1);
            }
            ENDHLSL
        }
    }
}
