Shader "PocketDungeon/KitCamaleao"
{
    // Material unico do kit de set dressing. O bioma muda so cor e cobertura:
    // - _Tint mistura a cor do bioma sem escurecer (lerp com luminancia preservada, nao multiplicacao pura);
    // - _CoverColor cobre as faces voltadas para cima (musgo, neve, cinza, areia);
    // - _CoverEmission acende a cobertura (brasa no vulcao).
    Properties
    {
        _BaseMap ("Albedo", 2D) = "white" {}
        _BaseColor ("Base color", Color) = (1, 1, 1, 1)
        _Tint ("Biome tint", Color) = (1, 1, 1, 1)
        _TintAmount ("Tint amount", Range(0, 1)) = .5
        _Lift ("Brightness lift", Range(0, 1)) = .15
        _CoverColor ("Cover color", Color) = (.35, .5, .25, 1)
        _CoverAmount ("Cover amount", Range(0, 1)) = .5
        _CoverSharpness ("Cover sharpness", Range(1, 12)) = 5
        _CoverEmission ("Cover emission", Color) = (0, 0, 0, 0)
        _Smoothness ("Smoothness", Range(0, 1)) = .15
        _Cutoff ("Alpha cutoff", Range(0, 1)) = .5
        _AlphaClip ("Alpha clip", Float) = 0
        _FoliageUp ("Foliage normal up", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="AlphaTest" }
        Cull Off
        Pass
        {
            Name "Kit"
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
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half4 _Tint;
                half _TintAmount;
                half _Lift;
                half4 _CoverColor;
                half _CoverAmount;
                half _CoverSharpness;
                half4 _CoverEmission;
                half _Smoothness;
                half _Cutoff;
                half _AlphaClip;
                half _FoliageUp;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1;
                float2 uv : TEXCOORD2; float fog : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.world = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(input.normalOS);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float Hash(float3 p) { p = frac(p * .3183099 + .1); p *= 17; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }

            half4 Frag(Varyings input, bool front : SV_IsFrontFace) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                if (_AlphaClip > .5) clip(tex.a - _Cutoff);
                float3 n = normalize(front ? input.normal : -input.normal);
                // Folhagem: normal invertida/rasante deixa a folha preta vista de cima; puxa para o ceu.
                if (_FoliageUp > 0) { if (n.y < 0) n = -n; n = normalize(lerp(n, float3(0, 1, 0), _FoliageUp)); }
                half lum = dot(tex.rgb, half3(.3, .59, .11));
                // Tinta do bioma: troca o matiz mantendo a luminancia da textura (nunca apaga o detalhe).
                half tintLum = max(dot(_Tint.rgb, half3(.3, .59, .11)), .05);
                half3 tinted = _Tint.rgb / tintLum * lum;
                half3 albedo = lerp(tex.rgb, tinted, _TintAmount);
                albedo = albedo + (1 - albedo) * _Lift * .5;
                // Cobertura por cima: faces para o ceu recebem musgo/neve/cinza/areia com borda quebrada.
                float jitter = Hash(floor(input.world * 6)) * .25;
                float up = saturate(n.y);
                float cover = saturate((up - (1 - _CoverAmount) + jitter - .12) * _CoverSharpness);
                cover *= step(.001, _CoverAmount);
                float patchy = Hash(floor(input.world * 2.3)) * .5 + .5;
                albedo = lerp(albedo, _CoverColor.rgb * lerp(.55, 1.3, lum) * lerp(.85, 1.1, patchy), cover * .85);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.smoothness = _Smoothness;
                surface.occlusion = 1;
                surface.alpha = 1;
                surface.emission = _CoverEmission.rgb * cover;
                InputData lighting = (InputData)0;
                lighting.positionWS = input.world;
                lighting.positionCS = input.positionCS;
                lighting.normalWS = n;
                lighting.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.world);
                lighting.shadowCoord = TransformWorldToShadowCoord(input.world);
                lighting.bakedGI = SampleSH(n);
                lighting.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                lighting.shadowMask = half4(1, 1, 1, 1);
                half4 color = UniversalFragmentPBR(lighting, surface);
                color.rgb = MixFog(color.rgb, input.fog);
                return half4(color.rgb, 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
