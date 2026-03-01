// ToonLit.shader
// URP custom shader implementing:
//   Pass 1 — Classic vertex-extrusion outline (inverted culling)
//   Pass 2 — Toon (cel) diffuse with hard NdotL quantization
//   Pass 3 — Blinn-Phong specular with single hard step (wet surface)
//
// Compatible with Unity URP 12+ (2021.3 LTS, 2022, 2023)

Shader "IndigestibleHero/ToonLit"
{
    Properties
    {
        // ─── Diffuse ──────────────────────────────────────────────────────────
        _MainTex        ("Albedo (RGB)", 2D)            = "white" {}
        _Color          ("Tint Color", Color)           = (1,1,1,1)

        // ─── Toon Bands ───────────────────────────────────────────────────────
        _ShadowThreshold ("Shadow Threshold", Range(0,1))  = 0.35
        _ShadowColor     ("Shadow Color", Color)            = (0.3, 0.2, 0.1, 1)
        _AmbientStrength ("Ambient Strength", Range(0,1))  = 0.2

        // ─── Specular ─────────────────────────────────────────────────────────
        _SpecColor       ("Specular Color", Color)          = (1, 1, 1, 1)
        _Shininess       ("Shininess", Range(1, 128))       = 32
        _SpecThreshold   ("Specular Threshold", Range(0,1)) = 0.7

        // ─── Outline ──────────────────────────────────────────────────────────
        _OutlineColor    ("Outline Color", Color)           = (0,0,0,1)
        _OutlineWidth    ("Outline Width", Range(0, 0.1))   = 0.02
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        LOD 200

        // ═════════════════════════════════════════════════════════════════════
        // PASS 1 — OUTLINE (vertex extrusion, inverted culling)
        // ═════════════════════════════════════════════════════════════════════
        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            Cull Front   // Draw back-faces only so outline appears behind model

            HLSLPROGRAM
            #pragma vertex   OutlineVert
            #pragma fragment OutlineFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ToonLit.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _OutlineColor;
                float  _OutlineWidth;
            CBUFFER_END

            struct AttributesOutline
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct VaryingsOutline
            {
                float4 positionCS : SV_POSITION;
            };

            VaryingsOutline OutlineVert(AttributesOutline IN)
            {
                VaryingsOutline OUT;
                float3 normalWS = TransformObjectToWorldNormal(IN.normalOS);
                float3 posWS    = TransformObjectToWorld(IN.positionOS.xyz);

                // Extrude along world-space normal
                posWS += normalWS * _OutlineWidth;

                OUT.positionCS = TransformWorldToHClip(posWS);
                return OUT;
            }

            half4 OutlineFrag(VaryingsOutline IN) : SV_Target
            {
                return _OutlineColor;
            }
            ENDHLSL
        }

        // ═════════════════════════════════════════════════════════════════════
        // PASS 2 — TOON LIT (diffuse + ambient + specular)
        // ═════════════════════════════════════════════════════════════════════
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back

            HLSLPROGRAM
            #pragma vertex   ToonVert
            #pragma fragment ToonFrag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "ToonLit.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Color;
                float4 _ShadowColor;
                float4 _SpecColor;
                float  _ShadowThreshold;
                float  _AmbientStrength;
                float  _Shininess;
                float  _SpecThreshold;
                float  _OutlineWidth;   // declared here to avoid CBUFFER mismatch
                float4 _OutlineColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
            };

            Varyings ToonVert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.normalWS   = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv         = TRANSFORM_TEX(IN.uv, _MainTex);
                return OUT;
            }

            half4 ToonFrag(Varyings IN) : SV_Target
            {
                // Sample albedo
                half4 albedo = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv) * _Color;

                // Main light direction
                Light mainLight = GetMainLight();
                float3 lightDir = normalize(mainLight.direction);
                float3 normal   = normalize(IN.normalWS);

                // Quantized NdotL — two-step cel shading
                float NdotL   = dot(normal, lightDir);
                float toonDiff = NdotL >= _ShadowThreshold ? 1.0 : 0.0;

                // Ambient
                float3 ambient = _AmbientStrength * unity_AmbientSky.rgb;

                // Blinn-Phong specular (one hard step)
                float3 viewDir  = normalize(GetCameraPositionWS() - IN.positionWS);
                float3 halfDir  = normalize(lightDir + viewDir);
                float  NdotH    = max(0, dot(normal, halfDir));
                float  specRaw  = pow(NdotH, _Shininess);
                float  toonSpec = specRaw >= _SpecThreshold ? 1.0 : 0.0;

                // Combine
                float3 diffuse  = lerp(_ShadowColor.rgb, albedo.rgb, toonDiff);
                float3 specular = toonSpec * _SpecColor.rgb;
                float3 finalRGB = diffuse + specular + ambient * albedo.rgb;

                return half4(finalRGB, albedo.a);
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Lit"
}
