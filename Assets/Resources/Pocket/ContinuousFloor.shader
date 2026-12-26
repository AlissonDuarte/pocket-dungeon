Shader "PocketDungeon/ContinuousFloor"
{
    Properties
    {
        _BaseMap ("Primary", 2D) = "white" {}
        _SecondaryMap ("Secondary", 2D) = "white" {}
        _BumpMap ("Primary normals", 2D) = "bump" {}
        _SecondaryNormal ("Secondary normals", 2D) = "bump" {}
        _BlendMode ("Blend mode", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Name "Floor"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_SecondaryMap); SAMPLER(sampler_SecondaryMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_SecondaryNormal); SAMPLER(sampler_SecondaryNormal);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _SecondaryMap_ST;
                float _BlendMode;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 blend : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 world : TEXCOORD0; float2 ground : TEXCOORD1; float fog : TEXCOORD2; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.world = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.world);
                output.fog = ComputeFogFactor(output.positionCS.z);
                output.ground = input.blend;
                return output;
            }

            float RandomCell(float2 p)
            {
                p = frac(p * float2(.1031, .11369));
                p += dot(p, p.yx + 19.19);
                return frac(p.x * p.y * 31.31);
            }

            float GroundNoise(float2 p)
            {
                float2 cell = floor(p), t = frac(p);
                t = t * t * (3.0 - 2.0 * t);
                return lerp(lerp(RandomCell(cell), RandomCell(cell + float2(1,0)), t.x),
                    lerp(RandomCell(cell + float2(0,1)), RandomCell(cell + 1), t.x), t.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 ground = input.world.xz;
                float noise = GroundNoise(ground * .31) * .72 + GroundNoise(ground * 1.25) * .28;
                float patch = _BlendMode >= 2 && _BlendMode <= 4 ? smoothstep(.30, .72, input.ground.x + (noise - .5) * .58)
                          : _BlendMode == 1 ? smoothstep(.48, .78, noise) * .42 : 0;
                if (_BlendMode == 4) patch = max(patch, input.ground.y * .84);
                float2 uv = ground * .14;
                float2 primary = TRANSFORM_TEX(uv, _BaseMap);
                float2 secondary = TRANSFORM_TEX(uv, _SecondaryMap);
                half3 colA = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, primary).rgb;
                half3 colB = SAMPLE_TEXTURE2D(_SecondaryMap, sampler_SecondaryMap, secondary).rgb;
                half3 nA = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, primary));
                half3 nB = UnpackNormal(SAMPLE_TEXTURE2D(_SecondaryNormal, sampler_SecondaryNormal, secondary));
                if (_BlendMode == 2)
                {
                    // Break any repeating tile grid on the frozen lake using dual-scale rotated & warped ice sampling
                    float2 warp = float2(GroundNoise(ground * .07 + 3.1), GroundNoise(ground * .07 + 17.4)) - .5;
                    float2 iceUvA = ground * .042 + warp * .45;
                    float2 rot = float2(ground.x * .82 - ground.y * .57, ground.x * .57 + ground.y * .82);
                    float2 iceUvB = rot * .068 + float2(.37, .61) - warp * .3;
                    float mixIce = GroundNoise(ground * .085);
                    half3 iceA = SAMPLE_TEXTURE2D(_SecondaryMap, sampler_SecondaryMap, iceUvA).rgb;
                    half3 iceB = SAMPLE_TEXTURE2D(_SecondaryMap, sampler_SecondaryMap, iceUvB).rgb;
                    float macroDepth = GroundNoise(ground * .045 + 9.2);
                    colB = lerp(iceA, iceB, mixIce) * lerp(half3(.86, .95, 1.04), half3(1.06, 1.09, 1.12), macroDepth);
                    half3 nIceA = UnpackNormal(SAMPLE_TEXTURE2D(_SecondaryNormal, sampler_SecondaryNormal, iceUvA));
                    half3 nIceB = UnpackNormal(SAMPLE_TEXTURE2D(_SecondaryNormal, sampler_SecondaryNormal, iceUvB));
                    nB = normalize(lerp(nIceA, nIceB, mixIce) * half3(.35, .35, 1));
                }
                if (_BlendMode == 3) colB = colA * half3(.51,.72,.64);
                half3 n = lerp(nA, _BlendMode == 3 ? nA * half3(.22,.22,1) : nB, patch);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = lerp(colA, colB, patch) * lerp(.78, 1.10, noise);
                if (_BlendMode == 1) surface.albedo *= 1.28;
                if (_BlendMode == 5) surface.albedo *= lerp(.8, 1.65, saturate(input.world.y / 8));
                surface.smoothness = _BlendMode == 3 ? lerp(.29, .87, patch) : _BlendMode == 2 ? lerp(.27, .65, patch) : .27;
                surface.occlusion = 1;
                surface.alpha = 1;
                InputData lighting = (InputData)0;
                lighting.positionWS = input.world;
                lighting.positionCS = input.positionCS;
                lighting.normalWS = normalize(half3(n.x * .74, n.z, n.y * .74));
                lighting.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.world);
                lighting.shadowCoord = TransformWorldToShadowCoord(input.world);
                lighting.bakedGI = SampleSH(lighting.normalWS);
                lighting.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                lighting.shadowMask = half4(1,1,1,1);
                half4 color = UniversalFragmentPBR(lighting, surface, false, true, false, false, true, false, true);
                color.rgb = MixFog(color.rgb, input.fog);
                return color;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
