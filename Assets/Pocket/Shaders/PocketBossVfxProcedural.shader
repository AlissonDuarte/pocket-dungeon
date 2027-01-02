Shader "PocketDungeon/BossVfxProcedural"
{
    Properties
    {
        [HDR] _BaseColor ("Base Color", Color) = (1.0, 0.48, 0.12, 1.0)
        [HDR] _EdgeColor ("Edge / Fresnel Color", Color) = (1.8, 0.85, 0.25, 1.0)
        [HDR] _CoreColor ("Core Color", Color) = (2.2, 1.9, 1.2, 1.0)
        _Speed ("Flow Speed", Float) = 1.6
        _NoiseScale ("Noise Scale", Float) = 3.2
        _FresnelPower ("Fresnel Power", Range(0.25, 8.0)) = 2.4
        _Erosion ("Edge Erosion", Range(0.0, 0.95)) = 0.22
        _Alpha ("Opacity", Range(0.0, 1.5)) = 0.90
        _ScrollDir ("Scroll Direction (XY)", Vector) = (0.15, -1.0, 0.0, 0.0)
        _VertexDisplace ("Vertex Displace", Range(0.0, 0.45)) = 0.04
        _Mode ("Mode (0=Energy 1=Puddle 2=Vortex 3=Crystal)", Range(0, 3)) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull Mode", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "BossVfxProcedural"
            Blend [_SrcBlend] [_DstBlend]
            Cull [_Cull]
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 viewDirWS  : TEXCOORD2;
                float3 posOS      : TEXCOORD3;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _EdgeColor;
                half4 _CoreColor;
                half4 _ScrollDir;
                half _Speed;
                half _NoiseScale;
                half _FresnelPower;
                half _Erosion;
                half _Alpha;
                half _VertexDisplace;
                half _Mode;
            CBUFFER_END

            half Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            half ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                half a = Hash21(i);
                half b = Hash21(i + float2(1.0, 0.0));
                half c = Hash21(i + float2(0.0, 1.0));
                half d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            half Fbm2(float2 p)
            {
                half n = ValueNoise(p) * 0.65h;
                n += ValueNoise(p * 2.07 + float2(11.3, 7.1)) * 0.35h;
                return n;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 posOS = IN.positionOS.xyz;
                float t = _Time.y * _Speed;

                if (_VertexDisplace > 0.0005h)
                {
                    float wave = sin(posOS.y * 5.5 + t * 3.1 + posOS.x * 4.0) * cos(posOS.z * 4.8 - t * 2.3);
                    posOS += IN.normalOS * (wave * _VertexDisplace);
                }

                VertexPositionInputs posInputs = GetVertexPositionInputs(posOS);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);

                OUT.positionCS = posInputs.positionCS;
                OUT.uv = IN.uv;
                OUT.normalWS = normalize(normInputs.normalWS);
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posInputs.positionWS);
                OUT.posOS = posOS;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                float t = _Time.y * _Speed;
                float2 uv = IN.uv;
                half3 N = normalize(IN.normalWS);
                half3 V = normalize(IN.viewDirWS);
                half ndotv = abs(dot(N, V));
                half fresnel = pow(saturate(1.0h - ndotv), _FresnelPower);

                half mask = 1.0h;
                half coreWeight = 0.0h;
                half edgeWeight = fresnel;

                if (_Mode < 0.5h)
                {
                    // Mode 0: Energy / Flame / Necrotic aura
                    float2 flowUv = uv * _NoiseScale + _ScrollDir.xy * t;
                    half n1 = Fbm2(flowUv);
                    half n2 = ValueNoise(uv * (_NoiseScale * 1.75) - _ScrollDir.xy * (t * 1.45));
                    half combined = n1 * 0.65h + n2 * 0.35h;
                    half verticalFade = saturate(1.0h - uv.y * 0.85h) * saturate(uv.y * 4.0h + 0.25h);
                    mask = smoothstep(_Erosion, _Erosion + 0.38h, combined * verticalFade + fresnel * 0.35h);
                    coreWeight = smoothstep(0.55h, 0.92h, combined * (1.0h - uv.y * 0.5h));
                }
                else if (_Mode < 1.5h)
                {
                    // Mode 1: Bubbling Puddle / Flood surface (radial disc UV)
                    float2 centered = uv * 2.0 - 1.0;
                    float r = length(centered);
                    float ang = atan2(centered.y, centered.x);
                    half wobble = (ValueNoise(float2(ang * 2.0 + t * 0.5, r * 3.0)) - 0.5h) * 0.12h;
                    half radialMask = 1.0h - smoothstep(0.74h + wobble, 0.98h + wobble, r);
                    half ripple = sin(r * _NoiseScale * 4.0 - t * 3.2 + Fbm2(centered * _NoiseScale + t * 0.4) * 3.5) * 0.5h + 0.5h;
                    half bubbles = smoothstep(0.68h, 0.90h, ValueNoise(centered * (_NoiseScale * 2.2) + float2(t * 0.35, -t * 0.55)));
                    half rim = smoothstep(0.58h, 0.84h, r) * radialMask;
                    mask = radialMask * saturate(0.55h + ripple * 0.30h + rim * 0.35h - _Erosion * 0.5h);
                    edgeWeight = saturate(rim * 0.95h + bubbles * 0.75h);
                    coreWeight = saturate(bubbles * 0.85h + (1.0h - r) * ripple * 0.35h);
                }
                else if (_Mode < 2.5h)
                {
                    // Mode 2: Spiraling Vortex / Sandstorm / Blizzard funnel
                    float2 spiralUv = float2(uv.x * _NoiseScale + uv.y * 2.2 + t * 0.95, uv.y * (_NoiseScale * 0.75) - t * 0.75);
                    half streak = Fbm2(spiralUv);
                    half band = ValueNoise(float2(uv.x * _NoiseScale * 2.0 - t * 1.4, uv.y * 2.5));
                    half ends = smoothstep(0.0h, 0.18h, uv.y) * smoothstep(1.0h, 0.72h, uv.y);
                    half v = streak * 0.7h + band * 0.3h;
                    mask = smoothstep(_Erosion, _Erosion + 0.34h, v) * ends;
                    edgeWeight = saturate(fresnel * 0.85h + band * 0.45h);
                    coreWeight = smoothstep(0.62h, 0.95h, v);
                }
                else
                {
                    // Mode 3: Faceted Ice Crystal / Arcane Prism
                    half facet = Fbm2(uv * _NoiseScale + float2(t * 0.15, -t * 0.25));
                    half glint = pow(saturate(fresnel * 0.85h + facet * 0.35h), 2.0h);
                    mask = saturate(0.76h + fresnel * 0.24h - _Erosion * 0.5h);
                    edgeWeight = saturate(fresnel * 1.15h);
                    coreWeight = saturate(glint + (1.0h - uv.y) * 0.25h);
                }

                half3 col = lerp(_BaseColor.rgb, _EdgeColor.rgb, saturate(edgeWeight));
                col = lerp(col, _CoreColor.rgb, saturate(coreWeight));
                col *= IN.color.rgb;

                half outAlpha = saturate(mask * _Alpha * IN.color.a);
                clip(outAlpha - 0.015h);
                return half4(col, outAlpha);
            }
            ENDHLSL
        }
    }
    Fallback "Universal Render Pipeline/Unlit"
}
