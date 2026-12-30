// Berge de la rivière (essai du 22 décembre 2026 : « des berges marron comme découpées ») : la terre des chemins, mouillée près de l'eau, qui se perd
// dans l'herbe. L'opacité vient du maillage (EdS.Runtime/RiverDecor), un grain fin en ronge le bord. Dessinée avec le décor opaque, juste après
// le sol qu'elle recouvre : l'eau, les ombres et la profondeur la voient comme du sol.
Shader "EdS/Berge"
{
    Properties
    {
        _BaseMap ("Terre", 2D) = "gray" {}
        _BaseColor ("Teinte", Color) = (0.5, 0.44, 0.36, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "AlphaTest+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Berge"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "SoleilOmbre.hlsl"
            #include "NeigeRouge.hlsl"
            #include "NeigeLumiere.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
            CBUFFER_END

            // Saisons et Nuit Rouge (globales, comme Neige.shader ; jamais posées, elles valent 0).
            half _EdsSnow;
            float4 _EdsSnowPass;

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;    // a : opacité
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half alpha : TEXCOORD3;
                float fogFactor : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.alpha = input.color.a;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.positionWS.xz;
                half grain = (half)(Noise(p * 3.3) * 0.55 + Noise(p * 11.0) * 0.45);
                half alpha = smoothstep(0.25h, 0.75h, input.alpha + (grain - 0.5h) * 0.9h * (1.0h - abs(2.0h * input.alpha - 1.0h)));
                clip(alpha - 0.02h);
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
                // Mouillée près de l'eau, plus claire et sèche vers le pré ; des graviers clairs par endroits.
                albedo *= lerp(1.25h, 0.72h, saturate(input.alpha));
                half gravier = smoothstep(0.7h, 0.86h, (half)Noise(p * 17.0)) * smoothstep(0.45h, 0.7h, (half)Noise(p * 0.8 + 31.0));
                albedo = lerp(albedo, half3(0.095h, 0.084h, 0.064h) * (0.75h + 0.5h * grain), gravier * 0.7h);
                half3 normal = normalize(input.normalWS);
                Light sun = EdsSoleil(input.positionWS);
                half3 light = SampleSH(normal) + sun.color * saturate(dot(normal, sun.direction)) * sun.shadowAttenuation;
                half3 color = albedo * light;
                // L'hiver, la neige de la plaine (ou du col) la couvre, sauf au ras de l'eau.
                half neigeDuCol = _EdsSnowPass.x * saturate((input.positionWS.y - (_EdsSnowPass.y - _EdsSnowPass.z)) / max(_EdsSnowPass.z, 0.01));
                half snow = saturate(max(_EdsSnow, neigeDuCol) * 1.3h * smoothstep(0.35h, 0.8h, normal.y + (grain - 0.5h) * 0.3h) * smoothstep(-0.24, -0.08, input.positionWS.y));
                half3 white = half3(0.82h, 0.84h, 0.86h) * (EdsNeigeOmbre(SampleSH(normal)) + EdsNeigeSoleil(sun.color) * EdsNeigeFace(dot(normal, sun.direction)) * sun.shadowAttenuation * 0.85h);
                white = EdsNeigeRouge(white, 1.0h);
                color = MixFog(lerp(color, white, snow), input.fogFactor);
                return half4(color, alpha);
            }
            ENDHLSL
        }

        // Profondeur (préparation d'URP, occlusion ambiante) : la partie pleine seulement.
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; half alpha : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.alpha = input.color.a;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                clip(input.alpha - 0.75h);
                return 0;
            }
            ENDHLSL
        }
    }

    FallBack Off
}
