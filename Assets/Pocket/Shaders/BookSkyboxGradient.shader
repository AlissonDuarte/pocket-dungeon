Shader "PocketDungeon/SkyboxGradient"
{
    Properties
    {
        _TopColor ("Top Color", Color) = (0.09, 0.08, 0.16, 1)
        _HorizonColor ("Horizon Color", Color) = (0.18, 0.16, 0.28, 1)
        _BottomColor ("Bottom Color", Color) = (0.05, 0.04, 0.08, 1)
        _Exponent ("Horizon Sharpness", Range(0.2, 6.0)) = 1.8
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings   { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            CBUFFER_START(UnityPerMaterial)
                half4 _TopColor;
                half4 _HorizonColor;
                half4 _BottomColor;
                half _Exponent;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.dir = IN.positionOS.xyz;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half y = normalize(IN.dir).y;
                half tUp = pow(saturate(y), _Exponent);
                half tDown = pow(saturate(-y), _Exponent);
                half3 col = lerp(_HorizonColor.rgb, _TopColor.rgb, tUp);
                col = lerp(col, _BottomColor.rgb, tDown);
                return half4(col, 1.0h);
            }
            ENDHLSL
        }
    }
}
