Shader "Let Him Cook/Trattoria Print"
{
    Properties
    {
        _Lines ("Vertical resolution", Range(240,720)) = 360
        _Chroma ("Chroma", Range(0,2)) = 1.28
        _Dither ("Ordered dither", Range(0,1)) = 0.68
        _Steps ("Channel levels", Range(12,64)) = 32
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "Trattoria print"
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Print
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Lines, _Chroma, _Dither, _Steps;
            CBUFFER_END

            // A fixed 4x4 screen, anchored to the low resolution grid. No temporal noise.
            float Threshold(uint2 cell)
            {
                const float pattern[16] = {
                     0,  8,  2, 10,
                    12,  4, 14,  6,
                     3, 11,  1,  9,
                    15,  7, 13,  5
                };
                return (pattern[(cell.y & 3u) * 4u + (cell.x & 3u)] - 7.5) / 16.0;
            }

            half4 Print(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 size = _ScaledScreenParams.xy;
                float pitch = max(1.0, round(size.y / _Lines));
                float2 cell = floor(input.texcoord * size / pitch);
                float2 uv = min((cell + 0.5) * pitch, size - 0.5) / size;
                half4 scene = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0);
                // Work in display space so the dark end of the alley keeps several distinct tones.
                float3 c = LinearToSRGB(max(scene.rgb, 0.0));
                float luma = dot(c, float3(.25, .64, .11));
                c = lerp(luma.xxx, c, _Chroma);
                float light = smoothstep(.12, .66, luma);
                float3 shade = float3(.026, .042, .075);
                float3 sun = float3(1.19, 1.055, .88);
                c = c * lerp(float3(.94, 1.05, 1.095), sun, light) + shade * (1.0 - light);
                // Keep ivory highlights on the cook and leave the corners in blue-black ink.
                float2 edge = (cell + .5) * pitch / size - .5;
                c *= 1.12 - .49 * dot(edge, edge);
                c = min(c, .78) + .22 * (1.0 - exp(-max(c - .78, 0.0) / .22));
                float levels = _Steps - 1.0;
                float offset = .5 + Threshold((uint2)cell) * _Dither;
                float3 ink = floor(saturate(c) * levels + offset) / levels;
                return half4(SRGBToLinear(ink), scene.a);
            }
            ENDHLSL
        }
    }
}
