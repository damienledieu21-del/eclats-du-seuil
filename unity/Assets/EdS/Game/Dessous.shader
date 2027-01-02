// V3.28.0 (accord de Damien du 29 décembre 2026 : refaire les donjons au niveau de la place) : murs, voûtes et sols des dessous, pour URP (Unity 6).
// La lumière des torches, des lanternes et des cristaux est cuite dans les sommets (EdS.Runtime/DungeonBake.cs) avec le sens d'où elle vient : le relief et
// l'eau y répondent sans aucune lumière temps réel. La lanterne du héros et les lumières qui bougent s'ajoutent (8 par morceau). Une seule matière par
// dessous : un dessin par morceau. Images calculées au chargement (DungeonImages) : rien à importer.
Shader "EdS/Dessous"
{
    Properties
    {
        [NoScaleOffset] _Paroi ("Mur (ton, marque, pentes)", 2D) = "gray" {}
        [NoScaleOffset] _Sol ("Sol (ton, marque, pentes)", 2D) = "gray" {}
        [NoScaleOffset] _Bois ("Bois (ton, marque, pentes)", 2D) = "gray" {}
        [HideInInspector] [MainColor] _BaseColor ("Teinte (fondu)", Color) = (1, 1, 1, 1)
        // Des nombres linéaires, pas des couleurs d'écran : posés par DungeonSkin.
        [HideInInspector] _ParoiCreux ("Mur : creux, répétitions par mètre", Vector) = (0.05, 0.05, 0.05, 0.3)
        [HideInInspector] _ParoiPlein ("Mur : plein, relief", Vector) = (0.3, 0.3, 0.3, 1)
        [HideInInspector] _ParoiMarque ("Mur : marque, brillance", Vector) = (0.1, 0.1, 0.1, 0.2)
        [HideInInspector] _SolCreux ("Sol : creux, répétitions par mètre", Vector) = (0.05, 0.05, 0.05, 0.3)
        [HideInInspector] _SolPlein ("Sol : plein, relief", Vector) = (0.3, 0.3, 0.3, 1)
        [HideInInspector] _SolMarque ("Sol : marque, brillance", Vector) = (0.1, 0.1, 0.1, 0.2)
        [HideInInspector] _BoisCreux ("Bois : creux, répétitions par mètre", Vector) = (0.02, 0.01, 0.01, 0.7)
        [HideInInspector] _BoisPlein ("Bois : plein, relief", Vector) = (0.2, 0.1, 0.05, 1)
        [HideInInspector] _BoisMarque ("Bois : marque, brillance", Vector) = (0.01, 0.01, 0.01, 0.1)
        [HideInInspector] _Fer ("Fer", Vector) = (0.03, 0.02, 0.01, 0)
        [HideInInspector] _Salissure ("Salissure", Vector) = (0.02, 0.02, 0.01, 0)
        [HideInInspector] _Lueur ("Lueur propre", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Genre ("Thème", Vector) = (0, 0, 0, 0)
        // Fondu d'un pilier (SpaceView.Transparent) : les mêmes propriétés que « Lit », sans mot-clé.
        [HideInInspector] _Surface ("Surface", Float) = 0
        [HideInInspector] _Blend ("Mélange", Float) = 0
        [HideInInspector] _SrcBlend ("Source", Float) = 1
        [HideInInspector] _DstBlend ("Fond", Float) = 0
        [HideInInspector] _SrcBlendAlpha ("Source, opacité", Float) = 1
        [HideInInspector] _DstBlendAlpha ("Fond, opacité", Float) = 0
        [HideInInspector] _ZWrite ("Profondeur", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float4 _ParoiCreux, _ParoiPlein, _ParoiMarque, _SolCreux, _SolPlein, _SolMarque, _BoisCreux, _BoisPlein, _BoisMarque, _Fer, _Salissure, _Lueur, _Genre;
            half _Surface;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            Blend [_SrcBlend] [_DstBlend], [_SrcBlendAlpha] [_DstBlendAlpha]
            ZWrite [_ZWrite]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            // Le moins de variantes possible : pas d'ombre des lanternes (elles n'en ont pas), pas de lumières cuites d'Unity.
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Paroi); SAMPLER(sampler_Paroi);
            TEXTURE2D(_Sol); SAMPLER(sampler_Sol);
            TEXTURE2D(_Bois); SAMPLER(sampler_Bois);

            #include "SoleilOmbre.hlsl"
            #include "Dessous.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                half4 color : COLOR;
                float4 uv0 : TEXCOORD0;
                float4 uv1 : TEXCOORD1;
                float4 uv2 : TEXCOORD2;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half4 normalWS : TEXCOORD2;     // w : vacillement
                half4 tangentWS : TEXCOORD3;
                half4 color : TEXCOORD4;
                half4 sens : TEXCOORD5;
                half4 part : TEXCOORD6;
                half fogFactor : TEXCOORD7;
                float3 lieu : TEXCOORD8;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                // Le point en mètres dans le dessous (l'enveloppe n'est ni tournée ni agrandie) : jamais tiré de la place dans le monde.
                output.lieu = input.positionOS.xyz;
                output.normalWS = half4(TransformObjectToWorldNormal(input.normalOS), DessousVacille(input.positionOS.xyz));
                output.tangentWS = half4(input.tangentOS);
                output.uv = input.uv0;
                output.color = input.color;
                output.sens = half4(input.uv1);
                output.part = half4(input.uv2);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 geo = normalize(input.normalWS.xyz);
                half3 vue = GetWorldSpaceNormalizeViewDir(input.positionWS);
                DessousPoint p = DessousCalcul(input.lieu, geo, input.tangentWS, input.uv, input.part, input.sens.w, distance(input.positionWS, _WorldSpaceCameraPos));

                half contact = input.color.a;
                float2 ecran = GetNormalizedScreenSpaceUV(input.positionCS);
                AmbientOcclusionFactor cran = GetScreenSpaceAmbientOcclusion(ecran);

                // Lumière principale : une lueur de fond (CaveLooks) ; son ombre dit surtout où les pieds se posent.
                Light soleil = EdsSoleil(input.positionWS);
                half ombre = lerp(1.0h, soleil.shadowAttenuation, (half)_EdsDessousFond.z * saturate(geo.y));
                half3 couleur = DessousCuite(p, geo, vue, input.color.rgb, (half)input.uv.z, input.sens.xyz, input.normalWS.w, ombre) * cran.directAmbientOcclusion;
                couleur += SampleSH(p.normale) * p.couleur * (contact * p.creux * cran.indirectAmbientOcclusion * (half)_EdsDessousFond.x);

                couleur += DessousDirecte(p, vue, soleil.direction, soleil.color * (soleil.distanceAttenuation * soleil.shadowAttenuation * (half)_EdsDessousFond.y * contact));

                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;                 // lu par LIGHT_LOOP_BEGIN
                    inputData.positionWS = input.positionWS;
                    inputData.normalizedScreenSpaceUV = ecran;
                    uint combien = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(combien)
                        Light lampe = GetAdditionalLight(lightIndex, input.positionWS, half4(1, 1, 1, 1));
                        couleur += DessousDirecte(p, vue, lampe.direction, lampe.color * (lampe.distanceAttenuation * (0.5h + 0.5h * contact) * cran.directAmbientOcclusion));
                    LIGHT_LOOP_END
                #endif

                couleur += p.lueur;
                couleur = MixFog(couleur, input.fogFactor);
                return half4(couleur, _BaseColor.a);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            float4 Vert(Attributes input) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, TransformObjectToWorldNormal(input.normalOS), _LightDirection));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return positionCS;
            }

            half4 Frag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            float4 Vert(float4 positionOS : POSITION) : SV_POSITION
            {
                return TransformWorldToHClip(TransformObjectToWorld(positionOS.xyz));
            }

            half Frag(float4 positionCS : SV_POSITION) : SV_Target
            {
                return positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalWS : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformWorldToHClip(TransformObjectToWorld(input.positionOS.xyz));
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                return half4(NormalizeNormalPerPixel(input.normalWS), 0.0h);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
