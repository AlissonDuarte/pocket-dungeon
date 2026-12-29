Shader "PocketDungeon/LavaShore"
{
    Properties
    {
        _BaseMap ("Basalt Albedo", 2D) = "gray" {}
        _BumpMap ("Basalt Normal", 2D) = "bump" {}
        _LavaLevel ("Lava Waterline Y", Float) = -0.62
        _ShoreGlow ("Waterline Glow", Float) = 1.15
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Name "LavaShoreForward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float _LavaLevel;
                float _ShoreGlow;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 worldPos   : TEXCOORD0;
                float3 worldNrm   : TEXCOORD1;
                half4  color      : TEXCOORD2;
                float  fog        : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.worldPos = TransformObjectToWorld(input.positionOS.xyz);
                o.worldNrm = normalize(TransformObjectToWorldNormal(input.normalOS));
                o.positionCS = TransformWorldToHClip(o.worldPos);
                o.color = input.color;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(0.1031, 0.11369));
                p += dot(p, p.yx + 19.19);
                return frac(p.x * p.y * 31.31);
            }

            float Noise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(Hash21(i), Hash21(i + float2(1.0, 0.0)), f.x),
                    lerp(Hash21(i + float2(0.0, 1.0)), Hash21(i + float2(1.0, 1.0)), f.x),
                    f.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 ground = input.worldPos.xz;
                // Match ContinuousFloor world-space scale (0.14) so the curved shoreline fuses seamlessly with walkable basalt!
                float2 baseUv = ground * 0.14;
                float2 uv = TRANSFORM_TEX(baseUv, _BaseMap);
                float noise = Noise2D(ground * 0.31) * 0.72 + Noise2D(ground * 1.25) * 0.28;
                half3 rockCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb * lerp(0.78, 1.10, noise);
                half3 nMap = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv));

                // Darken the steep rocky drop slightly into rugged charred volcanic obsidian
                float heightAboveLava = input.worldPos.y - _LavaLevel;
                float topBlend = smoothstep(0.28, 0.56, heightAboveLava);
                half3 cliffCol = rockCol * lerp(half3(0.46, 0.36, 0.34), half3(1.0, 1.0, 1.0), topBlend);

                // Glowing incandescent lava meniscus right where molten magma laps against the curved rock bank
                float lapWave = sin(ground.x * 0.75 + ground.y * 0.55 - _Time.y * 1.55) * 0.045;
                float meniscus = 1.0 - smoothstep(-0.04, 0.24, heightAboveLava + lapWave);
                float emberBand = (1.0 - smoothstep(0.02, 0.42, heightAboveLava)) * smoothstep(0.32, 0.85, noise);
                float glowMask = saturate(meniscus * 0.95 + emberBand * 0.42);
                half3 shoreFire = lerp(half3(0.88, 0.16, 0.015), half3(1.00, 0.52, 0.05), meniscus);

                // Blend hot-lane glow along edges touching "a"/"b" tiles (passed via vertex color.r)
                float hotEdge = saturate(input.color.r) * topBlend;
                float hotVein = smoothstep(0.38, 0.82, Noise2D(ground * 0.65 + float2(-_Time.y * 0.12, 0.0)));
                half3 hotEmit = half3(0.95, 0.28, 0.02) * (hotEdge * hotVein * 0.55);

                SurfaceData surf = (SurfaceData)0;
                surf.albedo = lerp(cliffCol, shoreFire * 0.55, meniscus * 0.55);
                surf.emission = shoreFire * (glowMask * _ShoreGlow * (0.78 + 0.22 * sin(_Time.y * 1.6 + ground.x * 0.5))) + hotEmit;
                surf.smoothness = lerp(0.18, 0.27, topBlend);
                surf.occlusion = 1.0;
                surf.alpha = 1.0;

                float3 geomN = normalize(input.worldNrm);
                InputData lit = (InputData)0;
                lit.positionWS = input.worldPos;
                lit.positionCS = input.positionCS;
                lit.normalWS = normalize(geomN + half3(nMap.x * 0.55, 0.0, nMap.y * 0.55));
                lit.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.worldPos);
                lit.shadowCoord = TransformWorldToShadowCoord(input.worldPos);
                lit.bakedGI = SampleSH(lit.normalWS);
                lit.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                lit.shadowMask = half4(1, 1, 1, 1);

                half4 col = UniversalFragmentPBR(lit, surf);
                col.rgb = MixFog(col.rgb, input.fog);
                return col;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
