Shader "PocketDungeon/Lava"
{
    Properties
    {
        _BaseMap ("Basalt Crust Detail", 2D) = "gray" {}
        _CrustCoverage ("Floating Slag Coverage", Range(0.0, 0.90)) = 0.34
        _FlowSpeed ("Flow Speed", Float) = 0.16
        _GlowStrength ("Magma Glow Strength", Float) = 1.05
        _Scale ("World Scale", Float) = 0.24
        _BubbleIntensity ("Shader Bubble Intensity", Range(0.0, 1.5)) = 0.72
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Name "LavaForward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float _CrustCoverage;
                float _FlowSpeed;
                float _GlowStrength;
                float _Scale;
                float _BubbleIntensity;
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
                float3 wp = TransformObjectToWorld(input.positionOS.xyz);
                // Gentle viscous magma heave on the liquid river surface
                float swell = sin(wp.x * 0.42 + _Time.y * 1.15) * cos(wp.z * 0.37 - _Time.y * 0.85) * 0.035;
                wp.y += swell;
                o.worldPos = wp;
                o.worldNrm = TransformObjectToWorldNormal(input.normalOS);
                o.positionCS = TransformWorldToHClip(wp);
                o.color = input.color;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float2 Hash22(float2 p)
            {
                p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
                return frac(sin(p) * 43758.5453123);
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float Fbm(float2 p)
            {
                float v = 0.0;
                float amp = 0.5;
                float2x2 rot = float2x2(0.80, 0.60, -0.60, 0.80);
                for (int i = 0; i < 4; i++)
                {
                    v += amp * ValueNoise(p);
                    p = mul(rot, p) * 2.03 + float2(13.7, 7.1);
                    amp *= 0.5;
                }
                return v;
            }

            // Procedural simmering magma bubbles & popping ripples in world space.
            // Returns float4(domeHeat, rippleRing, collarDark, domeSpecMask) and outputs normal offset.
            float4 EvalBubbleLayer(float2 p, float time, float density, float speed, out float2 nOffset)
            {
                float2 gp = p * density;
                float2 cell = floor(gp);
                float2 f = frac(gp);

                float domeHeat = 0.0;
                float rippleRing = 0.0;
                float collarDark = 0.0;
                float specMask = 0.0;
                nOffset = float2(0.0, 0.0);

                for (int j = -1; j <= 1; j++)
                {
                    for (int i = -1; i <= 1; i++)
                    {
                        float2 g = float2((float)i, (float)j);
                        float2 id = cell + g;
                        float2 rnd = Hash22(id);
                        float rnd3 = Hash21(id + float2(19.7, 43.1));

                        // Only ~22% of cells bubble at a time so bubbles feel organic, not polka-dot soup
                        if (rnd3 < 0.78) continue;

                        float2 center = g + 0.22 + rnd * 0.56;
                        float2 dVec = f - center;
                        float dist = length(dVec);

                        float ph = frac(time * speed * (0.75 + 0.55 * rnd.y) + rnd.x * 9.73);
                        float rMax = lerp(0.16, 0.30, rnd3);

                        if (ph < 0.58)
                        {
                            // Swelling molten bubble dome
                            float u = ph / 0.58;
                            float grow = sin(u * 1.5707963);
                            float r = rMax * grow;
                            if (dist < r * 1.28 && r > 0.01)
                            {
                                float q = dist / r;
                                if (q < 1.0)
                                {
                                    float dome = sqrt(max(0.0, 1.0 - q * q));
                                    float stretch = smoothstep(0.15, 1.0, u);
                                    float hot = pow(dome, 1.15) * (0.55 + 0.65 * stretch);
                                    domeHeat = max(domeHeat, hot);
                                    specMask = max(specMask, dome * stretch);
                                    nOffset += (dVec / max(r, 0.02)) * (1.25 * grow);
                                }
                                // Darkened viscous meniscus collar where bubble pulls skin up from magma
                                float rim = exp(-pow((q - 1.03) / 0.16, 2.0)) * grow;
                                collarDark = max(collarDark, rim);
                            }
                        }
                        else if (ph < 0.92)
                        {
                            // Burst & expanding incandescent magma ripple ring
                            float pPop = (ph - 0.58) / 0.34;
                            float ringR = lerp(rMax * 0.72, rMax * 1.55, pPop);
                            float width = lerp(0.065, 0.032, pPop);
                            float ring = exp(-pow((dist - ringR) / width, 2.0)) * (1.0 - pPop);
                            rippleRing = max(rippleRing, ring * 1.15);
                            if (dist > 0.005 && dist < ringR + 0.15)
                            {
                                nOffset += (dVec / dist) * ring * 0.65;
                            }
                        }
                    }
                }
                return float4(domeHeat, rippleRing, collarDark, specMask);
            }

            half3 MagmaRamp(float h)
            {
                // Vibrant molten volcanic blackbody gradient: deep incandescent crimson -> vivid lava orange -> molten gold -> bright amber core.
                half3 cDeepRed  = half3(0.36, 0.025, 0.008);
                half3 cCrimson  = half3(0.82, 0.105, 0.012);
                half3 cOrange   = half3(1.00, 0.300, 0.016);
                half3 cGold     = half3(1.00, 0.580, 0.055);
                half3 cHotCore  = half3(1.00, 0.820, 0.220);

                half3 col = lerp(cDeepRed, cCrimson, smoothstep(0.06, 0.36, h));
                col       = lerp(col,      cOrange,  smoothstep(0.36, 0.64, h));
                col       = lerp(col,      cGold,    smoothstep(0.64, 0.86, h));
                col       = lerp(col,      cHotCore, smoothstep(0.86, 1.00, h));
                return col;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float t = _Time.y * _FlowSpeed;
                float2 wp = input.worldPos.xz * _Scale;

                // Viscous advected liquid currents flowing smoothly along the river channel
                float2 flowMain  = float2(-t * 1.25, t * 0.18);
                float2 flowEddy  = float2(t * 0.42, -t * 0.58);

                float2 warp1 = float2(
                    Fbm(wp * 0.62 + flowMain * 0.65),
                    Fbm(wp * 0.62 + flowEddy * 0.72 + float2(5.2, 1.3))
                ) - 0.5;
                float2 warp2 = float2(
                    Fbm(wp * 1.28 + warp1 * 1.45 + flowEddy * 0.85),
                    Fbm(wp * 1.28 - warp1 * 1.30 + flowMain * 0.90 + float2(11.4, 8.7))
                ) - 0.5;

                float2 pLiquid = wp + warp1 * 1.35 + warp2 * 0.52 + flowMain * 0.95;
                float2 pDrift  = wp * 0.85 + warp1 * 0.78 + flowMain * 0.52;

                // Flowing molten currents: smooth broad upwelling pools + sinuous ridged hot ribbons
                float broadHeat = Fbm(pLiquid * 0.95 + float2(0.0, t * 0.35));
                float swirlA    = 1.0 - abs(Fbm(pLiquid * 1.75 + warp2 * 0.95) * 2.0 - 1.0);
                float swirlB    = 1.0 - abs(Fbm(pLiquid * 2.85 - warp1 * 0.80 + float2(4.1, 7.3)) * 2.0 - 1.0);
                float ribbons   = pow(saturate(swirlA), 2.1) * 0.68 + pow(saturate(swirlB), 2.6) * 0.32;

                // Gentle breathing thermal pulse across the magma body
                float pulse = 0.93 + 0.07 * sin(_Time.y * 1.45 + broadHeat * 6.2831);

                // Liquid magma base stays richly molten crimson-orange (0.20..0.88) with dark slag contrast
                float edgeMask = saturate(input.color.r > 0.001 ? input.color.r : 1.0);
                float liquidHeat = saturate((0.20 + broadHeat * 0.42 + ribbons * 0.38) * pulse);
                liquidHeat = lerp(liquidHeat * 0.68, liquidHeat, edgeMask);

                // Organic drifting dark basalt slag islands (only ~18-26% of surface, soft rounded shapes!)
                float slagNoise = Fbm(pDrift * 1.08 + warp1 * 0.55) * 0.72 + Fbm(pDrift * 2.35 - warp2 * 0.45) * 0.28;
                // Slightly more slag near cooled outer edges, less in the fast hot river core
                float slagBias = lerp(0.10, 0.0, edgeMask);
                float slagThresh = saturate(0.84 - _CrustCoverage * 0.68 - slagBias);
                float crustMask = smoothstep(slagThresh, slagThresh + 0.14, slagNoise);
                // Glowing molten rim where liquid lava laps against the drifting slag chunks
                float slagRim = smoothstep(slagThresh - 0.10, slagThresh + 0.02, slagNoise) * (1.0 - crustMask);
                liquidHeat = saturate(liquidHeat + slagRim * 0.24);

                // Simmering shader-level bubbles & burst rings on the liquid magma
                float2 bOffA, bOffB;
                float2 bPos = input.worldPos.xz + float2(-t * 1.4, t * 0.2) + warp1 * 0.75;
                float4 bubA = EvalBubbleLayer(bPos, _Time.y, 0.30, 0.32, bOffA);
                float4 bubB = EvalBubbleLayer(bPos + float2(7.3, 11.9), _Time.y + 3.1, 0.58, 0.45, bOffB);
                float liquidArea = saturate(1.0 - crustMask * 1.35);
                float bubbleHeat = max(bubA.x, bubB.x * 0.75) * liquidArea * _BubbleIntensity;
                float bubbleRing = max(bubA.y, bubB.y * 0.70) * liquidArea * _BubbleIntensity;
                float bubbleCollar = max(bubA.z, bubB.z * 0.70) * liquidArea * _BubbleIntensity;
                float bubbleSpec = max(bubA.w, bubB.w * 0.75) * liquidArea * _BubbleIntensity;

                // Apply bubble glow, popping ring, and viscous meniscus collar to liquid heat
                float finalHeat = saturate(liquidHeat - bubbleCollar * 0.26 + bubbleHeat * 0.28 + bubbleRing * 0.20);

                // Textured dark volcanic slag albedo for the drifting cooled islands
                float2 crustUv = pDrift * 0.75;
                half3 rockTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, TRANSFORM_TEX(crustUv, _BaseMap)).rgb;
                half3 slagAlbedo = lerp(half3(0.14, 0.068, 0.056), rockTex * half3(0.42, 0.22, 0.17), 0.72);
                // Faint smoldering embers inside the slag plates
                float slagCrack = smoothstep(0.68, 0.88, swirlB) * 0.30;

                // Surface normal: combine viscous liquid waves, bubble domes, and rocky slag bump
                float eps = 0.05;
                float hC = Fbm(pLiquid * 2.2);
                float hX = Fbm((pLiquid + float2(eps, 0.0)) * 2.2);
                float hZ = Fbm((pLiquid + float2(0.0, eps)) * 2.2);
                float2 liquidN = float2(hC - hX, hC - hZ) * 1.15;
                float2 bubN = (bOffA + bOffB * 0.65) * liquidArea * _BubbleIntensity;
                float3 surfN = normalize(float3(liquidN.x + bubN.x, 1.0, liquidN.y + bubN.y));
                float3 worldN = normalize(lerp(input.worldNrm, surfN, 0.78));

                half3 magmaCol = MagmaRamp(finalHeat);
                half3 slagEmissive = MagmaRamp(slagCrack) * (slagCrack * 0.65);

                SurfaceData surf = (SurfaceData)0;
                surf.albedo = lerp(magmaCol * 0.55, slagAlbedo, crustMask);
                // Rich glowing molten emission on liquid magma + hot bubbles, cooled dark emission on floating slag
                float liquidEmitMask = saturate(1.0 - crustMask * 0.92);
                float emitBoost = (0.62 + 0.52 * finalHeat + bubbleHeat * 0.45 + bubbleRing * 0.35);
                surf.emission = lerp(slagEmissive, magmaCol * (_GlowStrength * emitBoost), liquidEmitMask);
                // Glossy viscous magma + shiny stretched bubble domes vs rough matte basalt slag
                surf.smoothness = lerp(saturate(0.56 + bubbleSpec * 0.32), 0.16, crustMask);
                surf.occlusion = 1.0;
                surf.alpha = 1.0;

                InputData lit = (InputData)0;
                lit.positionWS = input.worldPos;
                lit.positionCS = input.positionCS;
                lit.normalWS = worldN;
                lit.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.worldPos);
                lit.shadowCoord = TransformWorldToShadowCoord(input.worldPos);
                lit.bakedGI = SampleSH(worldN);
                lit.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                lit.shadowMask = half4(1, 1, 1, 1);

                half4 finalCol = UniversalFragmentPBR(lit, surf);
                finalCol.rgb = MixFog(finalCol.rgb, input.fog);
                return finalCol;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
