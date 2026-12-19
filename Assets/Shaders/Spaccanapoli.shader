Shader "Let Him Cook/Spaccanapoli"
{
    Properties { _Night ("Night", Range(0,1)) = 0 }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex SkyVertex
            #pragma fragment SkyColor
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Night;
            CBUFFER_END

            struct SkyVaryings
            {
                float4 position : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            SkyVaryings SkyVertex(float3 vertex : POSITION)
            {
                SkyVaryings o;
                o.position = TransformObjectToHClip(vertex);
                o.direction = vertex;
                return o;
            }

            float Hash(float n)
            {
                float p = frac(n * .1031);
                p *= p + 33.33;
                return frac(p * (p + p));
            }

            half4 SkyColor(SkyVaryings input) : SV_Target
            {
                float3 ray = normalize(input.direction);
                float y = ray.y;
                float azimuth = atan2(ray.x, ray.z) / TWO_PI + .5;
                float3 horizon = lerp(float3(1, .64, .39), float3(.38, .37, .56), _Night);
                float3 zenith = lerp(float3(.34, .26, .47), float3(.047, .073, .17), _Night);
                float3 sky = lerp(horizon, zenith, smoothstep(.015, .245, y));
                // Two silhouettes around the bay. Windows stay fixed as the camera moves.
                float mountain = .054 + .034 * sin(azimuth * TWO_PI * 7) + .009 * sin(azimuth * TWO_PI * 37);
                if (y < mountain) sky = lerp(zenith, horizon, .38);
                float block = azimuth * 128;
                float house = floor(block);
                float x = frac(block);
                float roof = .015 + .068 * Hash(house);
                float chimney = step(.16, x) * step(x, .25) * .012;
                if (y < roof + chimney)
                {
                    sky = lerp(float3(.25, .16, .25), float3(.085, .09, .18), _Night);
                    sky += .06 * Hash(house + 21);
                    float2 pane = float2(x * 4, (roof - y) * 64);
                    float light = Hash(house * 8 + floor(pane.x) + floor(pane.y) * 717);
                    if (light > .77 && all(abs(frac(pane) - .5) < float2(.16,.25)) && y < roof)
                        sky = float3(1, .7, .37);
                }
                return half4(SRGBToLinear(sky), 1);
            }
            ENDHLSL
        }
    }
}
