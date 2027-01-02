Shader "PocketDungeon/ContinuousFloor"
{
    Properties
    {
        _BaseMap ("Primary", 2D) = "white" {}
        _SecondaryMap ("Secondary", 2D) = "white" {}
        _BumpMap ("Primary normals", 2D) = "bump" {}
        _SecondaryNormal ("Secondary normals", 2D) = "bump" {}
        _BlendMode ("Blend mode", Float) = 0
        // Preset de bioma (camada A = piso + height, camada B = preenchimento das frestas)
        _HeightMap ("Primary height (mask, canal B)", 2D) = "gray" {}
        _UseHeightMap ("Use height map", Float) = 0
        _GroutColor ("Grout color", Color) = (.180, .165, .157, 1)
        _StoneContrast ("Stone contrast kept", Float) = .65
        _FillAmount ("Fill climbs stones", Float) = .14
        _FillSharpness ("Fill edge sharpness", Float) = 3.2
        _WetSmoothness ("Stone smoothness", Float) = .40
        _DrySmoothness ("Fill smoothness", Float) = .08
        _BiomeTint ("Biome tint", Color) = (1, 1, 1, 1)
        _GroundRatio ("Ground class from mesh uv.x", Float) = 0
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
            TEXTURE2D(_HeightMap); SAMPLER(sampler_HeightMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _SecondaryMap_ST;
                float _BlendMode;
                float _UseHeightMap;
                half4 _GroutColor;
                float _StoneContrast;
                float _FillAmount;
                float _FillSharpness;
                float _WetSmoothness;
                float _DrySmoothness;
                half4 _BiomeTint;
                float _GroundRatio;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 blend : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 world : TEXCOORD0; float2 ground : TEXCOORD1; float fog : TEXCOORD2; float3 worldNrm : TEXCOORD3; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.world = TransformObjectToWorld(input.positionOS.xyz);
                output.worldNrm = normalize(TransformObjectToWorldNormal(input.normalOS));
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
                          : _BlendMode == 1 ? smoothstep(.51, .65, noise) * .98 : 0;
                float quicksandMask = 0;
                if (_BlendMode == 4)
                {
                    // Areias: ground.y = peso de areia de duna (0 templo pavimentado, 1 dunas); ground.x = areia movedica nas bacias.
                    quicksandMask = smoothstep(.26, .74, input.ground.x + (noise - .5) * .36);
                    patch = saturate(smoothstep(.16, .78, input.ground.y + (noise - .5) * .32));
                    patch = max(patch, quicksandMask);
                }
                float2 uv = ground * (_BlendMode == 1 ? .135 : .14);
                float2 primary = TRANSFORM_TEX(uv, _BaseMap);
                float2 secondary = TRANSFORM_TEX(uv, _SecondaryMap);
                half3 colA = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, primary).rgb;
                half3 colB = SAMPLE_TEXTURE2D(_SecondaryMap, sampler_SecondaryMap, secondary).rgb;
                half3 nA = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, primary));
                half3 nB = UnpackNormal(SAMPLE_TEXTURE2D(_SecondaryNormal, sampler_SecondaryNormal, secondary));
                if (_BlendMode == 2)
                {
                    // Fortaleza de Gelo: neve mineral azul-ardósia nos terraços + gelo cristalino espelhado com fendas no lago
                    float2 warp = float2(GroundNoise(ground * .07 + 3.1), GroundNoise(ground * .07 + 17.4)) - .5;
                    float2 iceUvA = ground * .042 + warp * .45;
                    float2 rot = float2(ground.x * .82 - ground.y * .57, ground.x * .57 + ground.y * .82);
                    float2 iceUvB = rot * .068 + float2(.37, .61) - warp * .3;
                    float mixIce = GroundNoise(ground * .085);
                    half3 iceA = SAMPLE_TEXTURE2D(_SecondaryMap, sampler_SecondaryMap, iceUvA).rgb;
                    half3 iceB = SAMPLE_TEXTURE2D(_SecondaryMap, sampler_SecondaryMap, iceUvB).rgb;
                    float macroDepth = GroundNoise(ground * .045 + 9.2);
                    // Fendas glaciais sutis no gelo profundo
                    float crackBand = abs(GroundNoise(ground * .24 + warp * 1.4) - .5);
                    float crack = 1.0 - smoothstep(.015, .055, crackBand);
                    colB = lerp(iceA, iceB, mixIce) * lerp(half3(.72, .88, 1.06), half3(.96, 1.04, 1.12), macroDepth);
                    colB = lerp(colB, half3(.42, .68, .92), crack * .45);
                    // Neve/pedra fria dos terraços com contraste azul-ardósia (zero cara de areia branca)
                    float slatePatch = smoothstep(.42, .74, GroundNoise(ground * .14 + 4.1));
                    colA = lerp(colA * half3(.88, .93, 1.02), colA * half3(.64, .72, .84), slatePatch * .55);
                    half3 nIceA = UnpackNormal(SAMPLE_TEXTURE2D(_SecondaryNormal, sampler_SecondaryNormal, iceUvA));
                    half3 nIceB = UnpackNormal(SAMPLE_TEXTURE2D(_SecondaryNormal, sampler_SecondaryNormal, iceUvB));
                    nB = normalize(lerp(nIceA, nIceB, mixIce) * half3(.35, .35, 1));
                }
                if (_BlendMode == 3) colB = colA * half3(.51,.72,.64);
                float wetStone = 0;
                float slabN = 0;
                if (_BlendMode == 1)
                {
                    // Floresta: height blend. The stone brightness is its height, so dirt and moss fill the
                    // grout first and only then climb over the stones (no blurry linear fade, no black lines).
                    // Second rotated, warped sample of the slabs, mixed by a large noise, hides the tile repeat.
                    float2 fWarp = float2(GroundNoise(ground * .06 + 5.3), GroundNoise(ground * .06 + 21.7)) - .5;
                    float2 fRot = float2(ground.x * .64 - ground.y * .77, ground.x * .77 + ground.y * .64);
                    float2 stoneRawB = fRot * .118 + float2(.29, .53) + fWarp * .35;
                    float2 stoneUvB = TRANSFORM_TEX(stoneRawB, _BaseMap);
                    float stoneMix = smoothstep(.3, .7, GroundNoise(ground * .05 + 2.9));
                    colA = lerp(colA, SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, stoneUvB).rgb, stoneMix);
                    nA = lerp(nA, UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, stoneUvB)), stoneMix);
                    // Frestas claras: nunca preto puro. A cor média da laje (mip alto) serve de referência:
                    // a fresta vira exatamente #2E2A28 (projeto em Gamma: valor do hex direto) e a pedra perde 35% do contraste.
                    half3 groutCol = _GroutColor.rgb; // preset: #2E2A28 na floresta
                    half3 avgA = SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, primary, 7).rgb;
                    half3 avgB = SAMPLE_TEXTURE2D_LOD(_SecondaryMap, sampler_SecondaryMap, secondary, 7).rgb;
                    float lumAvgA = max(dot(avgA, half3(.3, .59, .11)), .001);
                    float lumAvgB = max(dot(avgB, half3(.3, .59, .11)), .001);
                    float rawLum = dot(colA, half3(.3, .59, .11));
                    float groutA = 1 - smoothstep(.35, .85, rawLum / lumAvgA);
                    float heightMap = 0;
                    if (_UseHeightMap > .5)
                    {
                        // Height real (canal B do mask): laje alta, fresta baixa, mesma mistura anti-repeticao da cor.
                        float hA = SAMPLE_TEXTURE2D(_HeightMap, sampler_HeightMap, primary).b;
                        float hB = SAMPLE_TEXTURE2D(_HeightMap, sampler_HeightMap, stoneUvB).b;
                        heightMap = lerp(hA, hB, stoneMix);
                        groutA = 1 - smoothstep(.40, .56, heightMap);
                    }
                    float groutB = 1 - smoothstep(.35, .85, dot(colB, half3(.3, .59, .11)) / lumAvgB);
                    colA = lerp(lerp(avgA, colA, _StoneContrast), groutCol, groutA);
                    colB = lerp(lerp(avgB, colB, _StoneContrast), groutCol, groutB);
                    nA.xy *= lerp(1, .3, groutA);
                    nB.xy *= lerp(1, .3, groutB);
                    half3 stone = max(colA, half3(.12, .114, .108));
                    float stoneTone = GroundNoise(floor(ground * 1.6) + 4.7);
                    stone *= lerp(half3(.92, .95, 1.03), half3(1.05, 1.0, .93), stoneTone);
                    float height = _UseHeightMap > .5 ? saturate((heightMap - .36) / .5) : saturate((rawLum - .12) / .42);
                    float grit = GroundNoise(ground * 2.6 + 7.1) * .6 + GroundNoise(ground * 6.3) * .4;
                    // Biome Ground Ratio: uv.x = peso de pedra da celula (Wilderness 0, Path .85, Ruin 1).
                    // Na mata a terra cobre tudo; a pedra so aparece na trilha e nas ruinas, com borda irregular.
                    float mask = saturate(patch * 1.05 + _FillAmount + (grit - .5) * .32);
                    float dirt = saturate((mask - height) * _FillSharpness + .5);
                    half3 dirtCol = colB;
                    if (_GroundRatio > .5)
                    {
                        // Camada A = solo de humus, camada B = lajes com musgo. A laje so existe onde a
                        // celula e Trilha/Ruina; na mata o humus cobre tudo, com folhas e musgo por cima.
                        float slab = smoothstep(.3, .7, input.ground.x + (grit - .5) * .55);
                        float wild = 1 - slab;
                        float litter = smoothstep(.42, .72, GroundNoise(ground * .9 + 31.3));
                        float moss = smoothstep(.5, .78, GroundNoise(ground * .21 + 44.1));
                        half3 soil = stone;
                        soil = lerp(soil, soil * half3(1.22, .94, .66), litter * wild * .8);
                        soil = lerp(soil, dot(soil, half3(.3, .59, .11)) * half3(.62, .92, .48) * 1.35, moss * wild * .65);
                        colA = lerp(soil, colB, slab);
                        patch = 0;
                        wetStone = slab;
                        slabN = slab;
                    }
                    else
                    {
                        colA = lerp(stone, dirtCol, dirt);
                        patch = 0;
                        wetStone = 1 - dirt;
                    }
                }
                half3 n = lerp(nA, _BlendMode == 3 ? nA * half3(.22,.22,1) : nB, patch);
                n = lerp(n, nB, slabN);
                if (_BlendMode == 1) n = normalize(lerp(n, half3(0, 0, 1), (1 - wetStone) * .6));
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = lerp(colA, colB, patch) * lerp(.78, 1.10, noise);
                float3 geomN = normalize(input.worldNrm);
                float duneElev = saturate(input.world.y / 4.4);
                float slopeAmt = saturate((1.0 - geomN.y) * 6.5);
                float windRipple = 0;
                if (_BlendMode == 4)
                {
                    // Desert sand dune shading: rich shaded ochre trough/base -> golden wind-rippled slope -> bright sunlit crest ridge!
                    float ripplePhase = ground.x * 2.9 + ground.y * 1.9 + sin(ground.y * 0.42 - ground.x * 0.25) * 2.4;
                    windRipple = sin(ripplePhase) * patch * (1.0 - quicksandMask * 0.85);
                    half3 troughTint = half3(0.68, 0.54, 0.40);
                    half3 slopeTint  = half3(1.00, 0.90, 0.74);
                    half3 crestTint  = half3(1.30, 1.18, 0.96);
                    half3 duneGrade = lerp(troughTint, slopeTint, smoothstep(0.04, 0.52, duneElev));
                    duneGrade = lerp(duneGrade, crestTint, smoothstep(0.52, 0.92, duneElev));
                    // Strong directional contrast between sunlit windward face and shaded leeward slipface!
                    float sunFace = saturate(dot(geomN, normalize(float3(0.75, 0.42, 0.50))));
                    duneGrade *= lerp(half3(0.68, 0.60, 0.64), half3(1.16, 1.10, 1.00), smoothstep(0.18, 0.84, sunFace));
                    surface.albedo *= lerp(half3(1, 1, 1), duneGrade * (1.0 + windRipple * 0.065), patch);
                    // Quicksand troughs read as darker, denser swirling wet-ochre basins at the base of the dunes
                    surface.albedo = lerp(surface.albedo, surface.albedo * half3(0.54, 0.44, 0.34), quicksandMask * 0.88);
                }
                if (_BlendMode == 2)
                {
                    // Arctic snow dunes: cool glacial blue shadow in troughs & leeward drops -> crisp sunlit powdery white ridges!
                    float snowMask = 1.0 - patch;
                    float sastrugi = sin(ground.x * 2.1 - ground.y * 2.5 + sin(ground.x * 0.35 + ground.y * 0.3) * 2.5) * snowMask;
                    half3 valleyTint = half3(0.64, 0.76, 0.94);
                    half3 midTint    = half3(0.96, 1.02, 1.10);
                    half3 ridgeTint  = half3(1.26, 1.30, 1.34);
                    half3 snowGrade = lerp(valleyTint, midTint, smoothstep(0.04, 0.50, duneElev));
                    snowGrade = lerp(snowGrade, ridgeTint, smoothstep(0.50, 0.90, duneElev));
                    float sunFace = saturate(dot(geomN, normalize(float3(0.68, 0.45, -0.56))));
                    snowGrade *= lerp(half3(0.62, 0.74, 0.96), half3(1.14, 1.16, 1.18), smoothstep(0.18, 0.84, sunFace));
                    surface.albedo *= lerp(half3(1, 1, 1), snowGrade * (1.0 + sastrugi * 0.04), snowMask);
                }
                if (_BlendMode == 1)
                {
                    float moisture = smoothstep(.46, .72, GroundNoise(ground * .32 + 13.8));
                    surface.albedo *= lerp(half3(1.12, 1.07, 1.03), half3(.80, 1.0, .90), moisture * (1 - wetStone * .5));
                    surface.albedo *= _BiomeTint.rgb;
                }
                if (_BlendMode == 5) surface.albedo *= lerp(.8, 1.65, saturate(input.world.y / 8));
                if (_BlendMode == 6)
                {
                    // Vulcão: faixas quentes ("a"/"b") se fundem organicamente no basalto sem cantos quadrados!
                    float2 vWarp = float2(GroundNoise(ground * .24 + 4.3), GroundNoise(ground * .24 + 19.7)) - .5;
                    float2 vP = ground * .34 + vWarp * 1.45;
                    float nBig = GroundNoise(vP) * .62 + GroundNoise(vP * 2.1 + float2(7.1, 3.4)) * .38;
                    float hotMask = smoothstep(.24, .76, input.ground.x + (nBig - .5) * .68);
                    float shoreGlow = smoothstep(.22, .88, input.ground.y + (nBig - .5) * .35);
                    float flow = GroundNoise(ground * .52 + float2(-_Time.y * .16, _Time.y * .06) + vWarp * 1.2);
                    float vein = 1.0 - abs(GroundNoise(ground * .78 + vWarp * 1.6 + float2(-_Time.y * .11, 0)) * 2.0 - 1.0);
                    float magmaSeam = smoothstep(.30, .82, pow(saturate(vein), 1.55) * .75 + flow * .45);
                    float pulse = .86 + .14 * sin(_Time.y * 1.8 + flow * 5.0);
                    half3 hotMagma = lerp(half3(.88, .16, .016), half3(1.0, .62, .08), saturate(magmaSeam * 1.15));
                    half3 hotCrust = surface.albedo * half3(.58, .38, .34);
                    // Hot-crust lanes: cracked charred basalt floating over organic glowing molten seams
                    surface.albedo = lerp(surface.albedo, lerp(hotCrust, hotMagma * .62, magmaSeam), hotMask);
                    // Warm ember underglow along the curved lava shoreline
                    surface.albedo = lerp(surface.albedo, surface.albedo * half3(1.18, .86, .74), shoreGlow * .45);
                    surface.emission = hotMagma * (hotMask * (0.28 + magmaSeam * 0.92) * pulse)
                                     + half3(.82, .20, .03) * (shoreGlow * 0.16 * (0.65 + 0.35 * flow));
                }
                float snowSparkle = _BlendMode == 2 ? (1.0 - patch) * smoothstep(0.74, 0.96, GroundNoise(ground * 4.8)) * 0.35 : 0;
                surface.smoothness = _BlendMode == 3 ? lerp(.29, .87, patch)
                    : _BlendMode == 2 ? lerp(.24 + snowSparkle, .68, patch)
                    : _BlendMode == 4 ? lerp(.22, lerp(.18, .34, quicksandMask), patch)
                    : _BlendMode == 1 ? lerp(_DrySmoothness, _WetSmoothness, wetStone) : .27;
                surface.occlusion = 1;
                surface.alpha = 1;
                InputData lighting = (InputData)0;
                lighting.positionWS = input.world;
                lighting.positionCS = input.positionCS;
                // Combine real 3D dune normal with micro detail normal (and sand wind ripples) so slopes & crests catch real sunlight!
                half3 detailOffset = half3(n.x * .62 + windRipple * .12, 0, n.y * .62 + windRipple * .08);
                lighting.normalWS = normalize(geomN + detailOffset);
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
