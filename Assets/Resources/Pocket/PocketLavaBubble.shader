Shader "PocketDungeon/LavaBubble"
{
    Properties
    {
        _Stretch ("Bubble Stretch", Range(0.0, 1.0)) = 0.5
        _Glow ("Glow Strength", Float) = 1.55
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+5" }
        Pass
        {
            Name "LavaBubbleForward"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Stretch;
                float _Glow;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 worldPos   : TEXCOORD0;
                float3 worldNrm   : TEXCOORD1;
                float  localY     : TEXCOORD2;
                float  fog        : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 pos = input.positionOS.xyz;
                // Subtle organic viscous wobble as the magma dome inflates
                float wob = sin(_Time.y * 5.2 + pos.x * 7.0 + pos.z * 6.0) * 0.04 * (0.3 + _Stretch);
                pos.xz *= (1.0 + wob * saturate(pos.y * 2.0));
                o.worldPos = TransformObjectToWorld(pos);
                o.worldNrm = normalize(TransformObjectToWorldNormal(input.normalOS));
                o.positionCS = TransformWorldToHClip(o.worldPos);
                o.localY = saturate(input.positionOS.y);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.worldNrm);
                float3 v = GetWorldSpaceNormalizeViewDir(input.worldPos);
                float ndv = saturate(dot(n, v));
                float fresnel = pow(1.0 - ndv, 2.2);

                // Stretched molten skin gets brighter and yellower at the apex right before bursting
                float heat = saturate(0.28 + input.localY * 0.56 + _Stretch * 0.34 - fresnel * 0.22);

                half3 cRim    = half3(0.72, 0.09, 0.012);
                half3 cOrange = half3(1.00, 0.38, 0.022);
                half3 cGold   = half3(1.00, 0.72, 0.10);
                half3 cApex   = half3(1.00, 0.92, 0.42);

                half3 col = lerp(cRim, cOrange, smoothstep(0.10, 0.45, heat));
                col       = lerp(col,  cGold,   smoothstep(0.45, 0.78, heat));
                col       = lerp(col,  cApex,   smoothstep(0.78, 1.00, heat));

                // Glossy molten specular highlight on the curved bubble dome
                float3 lightDir = normalize(float3(0.45, 0.82, -0.35));
                float3 halfVec = normalize(lightDir + v);
                float spec = pow(saturate(dot(n, halfVec)), 28.0) * 0.55;

                // Subtle darker viscous outline near the grazing edge so the bubble pops cleanly against the lava
                half3 finalRgb = col * (_Glow * (0.72 + 0.48 * heat)) + half3(1.0, 0.90, 0.55) * spec;
                finalRgb *= lerp(1.0, 0.74, fresnel * (1.0 - input.localY * 0.5));
                finalRgb = MixFog(finalRgb, input.fog);
                return half4(finalRgb, 1.0);
            }
            ENDHLSL
        }
    }
}
