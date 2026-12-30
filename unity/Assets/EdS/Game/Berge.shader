// Berge de la rivière (essai du 22 décembre 2026 : « des berges marron comme découpées ») : la terre des chemins, mouillée près de l'eau, qui se perd
// dans l'herbe. L'opacité vient du maillage (EdS.Runtime/ShoreLooks), un grain fin en ronge le bord. Dessinée avec le décor opaque, juste après
// le sol qu'elle recouvre : l'eau, les ombres et la profondeur la voient comme du sol. V3.29.1 : la couleur vient aussi du maillage (gazon, terre, sable,
// galets, vase), la photo n'en donne que le grain ; la même matière sert aux hauts-fonds clairs, au-dessus de l'eau, et aux chemins des cases lointaines.
Shader "EdS/Berge"
{
    Properties
    {
        _BaseMap ("Terre", 2D) = "gray" {}
        _BaseColor ("Teinte", Color) = (1, 1, 1, 1)
        _Ronge ("Grain du bord et de la terre", Range(0, 1)) = 1
        // Hauteurs (m) du ras de l'eau (ni neige, ni teinte de saison dessous) et du sec (toute la neige) : ShoreLooks.Dry ; FarDry dans les cases lointaines.
        _Sec ("Ras de l'eau, sec (m)", Vector) = (-0.24, -0.08, 0, 0)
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
            #include "Berge.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Ronge;
                float4 _Sec;
            CBUFFER_END

            // Saisons et Nuit Rouge (globales, comme Neige.shader ; jamais posées, elles valent 0).
            half _EdsSnow;
            float4 _EdsSnowPass;
            half4 _EdsSeasonTint;   // herbe de la saison (Herbe.shader, Sol.shader) : le gazon ras de la berge la suit

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;    // rgb : racine de la couleur (lumière linéaire) ; a : opacité
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half4 color : TEXCOORD3;
                float fogFactor : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.color = half4(input.color.rgb * input.color.rgb, input.color.a);   // écrite en racine : les tons sombres gardent leurs nuances sur 8 bits
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.positionWS.xz;
                half grain = BergeGrain(p);
                half alpha = BergeOpacite(input.color.a, grain, _Ronge);
                clip(alpha - 0.02h);
                // Le grain de la photo seulement : sa couleur moyenne (sa plus petite réduction) est retirée, comme pour l'herbe (Sol.shader).
                half3 photo = clamp(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb / max(SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, float2(0.5, 0.5), 16.0).rgb, 0.004h), 0.0h, 2.6h);
                half3 albedo = BergeTeinte(p, input.color.rgb, photo, grain, _Ronge) * _BaseColor.rgb;
                // La saison ne teinte que le gazon de la berge : ni les hauts-fonds, ni les roselières, au ras de l'eau ou sous elle.
                half vert = saturate((input.color.g - input.color.r) * 40.0h) * _EdsSeasonTint.a * (half)step(_Sec.x, input.positionWS.y);
                albedo = lerp(albedo, albedo * _EdsSeasonTint.rgb * 2.0h, vert);
                half3 normal = normalize(input.normalWS);
                Light sun = EdsSoleil(input.positionWS);
                half3 light = SampleSH(normal) + sun.color * saturate(dot(normal, sun.direction)) * sun.shadowAttenuation;
                half3 color = albedo * light;
                // L'hiver, la neige de la plaine (ou du col) la couvre, sauf au ras de l'eau.
                half neigeDuCol = _EdsSnowPass.x * saturate((input.positionWS.y - (_EdsSnowPass.y - _EdsSnowPass.z)) / max(_EdsSnowPass.z, 0.01));
                half snow = saturate(max(_EdsSnow, neigeDuCol) * 1.3h * smoothstep(0.35h, 0.8h, normal.y + (grain - 0.5h) * 0.3h) * smoothstep(_Sec.x, _Sec.y, input.positionWS.y));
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
                half _Ronge;
                float4 _Sec;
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
