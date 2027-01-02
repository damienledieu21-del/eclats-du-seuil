// V3.28.1 (« les donjons », accord de Damien du 29 décembre 2026) : les objets des dessous, pour URP (Unity 6). Les modèles du kit (wagonnets, tombes, caisses,
// coffres, cristaux…) avaient l'air de pâte à modeler : leur image, réduite au quart sur le PC de Damien, ne garde aucun grain ; et la lumière de remplissage des
// dessous, réglée avant l'espace Linéaire, tombait d'aplomb sur leur dessus (blanc) sans éclairer leurs flancs (noirs). Ici : grain et usure de près par le calcul,
// crasse au pied, poussière mince, humidité, cristaux au cœur clair, remplissage presque égal de tous côtés, et la lumière de toutes les lampes du lieu par sommet
// (les plus proches du héros sont de vraies lumières, comptées à part). Les objets dessinés par le code (leviers, pièges, détails) ont le même shader.
//
// Matériau fait par le jeu à partir de l'ancien (SpaceView.KitLook) : sans ce shader, l'ancien (« Lit ») reste. Rien à préparer, rien à réimporter.
Shader "EdS/Objet"
{
    Properties
    {
        [MainTexture] _BaseMap ("Couleur cuite", 2D) = "white" {}
        [MainColor] _BaseColor ("Teinte", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap ("Relief cuit", 2D) = "bump" {}
        [NoScaleOffset] _Detail ("Détail (bois, enduit, pierre, tuile)", 2D) = "gray" {}
        _Smoothness ("Brillant", Range(0, 1)) = 0.2
        _Nuance ("Variation de teinte", Range(0, 2)) = 0.6
        _Cristal ("Cristal (les bleus et les violets luisent)", Range(0, 1)) = 0
        _Humide ("Humidité propre", Range(0, 1)) = 0
        _Vif ("Couleurs gardées vives", Range(0, 1)) = 1
        _Code ("Peint par le code (matière dans les sommets)", Range(0, 1)) = 0
        _Filon ("Métal à nu d'un filon (couleur : lueur)", Range(0, 1)) = 0
        _Lueur ("Lueur des cristaux (linéaire)", Vector) = (0, 0, 0, 1)
        _Etat ("Lueur d'état, runes et éclats (linéaire)", Vector) = (0, 0, 0, 0)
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
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _Lueur;
            half4 _Etat;
            half _Smoothness;
            half _Nuance;
            half _Cristal;
            half _Humide;
            half _Vif;
            half _Code;
            half _Filon;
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
            // Le moins de variantes possible, comme « EdS/Facade » (docs/UNITY.md, V3.26.3).
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_Detail); SAMPLER(sampler_Detail);

            #include "SoleilOmbre.hlsl"
            #include "Objet.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half4 tangentWS : TEXCOORD3;
                float3 lieu : TEXCOORD4;
                half4 lampes : TEXCOORD5;      // lumière des lampes, brume
                half3 venue : TEXCOORD6;
                half4 matiere : TEXCOORD7;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                // Un objet du code n'a pas de tangente : son relief cuit est plat, n'importe quelle tangente convient.
                half3 tangente = dot(input.tangentOS.xyz, input.tangentOS.xyz) > 0.01 ? TransformObjectToWorldDir(input.tangentOS.xyz) : normalize(cross(output.normalWS, half3(0.31h, 0.17h, 0.93h)));
                output.tangentWS = half4(tangente, (input.tangentOS.w < 0.0 ? -1.0 : 1.0) * GetOddNegativeScale());
                // En mètres depuis le pivot, aux axes du monde (voir « EdS/Facade » : loin de l'origine, positionWS grésille).
                output.lieu = mul((float3x3)UNITY_MATRIX_M, input.positionOS.xyz);
                half3 lumiere, venue;
                ObjetLampes(output.positionWS, output.normalWS, lumiere, venue);
                output.lampes = half4(lumiere, ComputeFogFactor(output.positionCS.z));
                output.venue = venue;
                output.matiere = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half3 geometrie = normalize(input.normalWS), tangente = normalize(input.tangentWS.xyz);
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), 1.25h - 0.6h * _Cristal);
                half3 normale = normalize(TransformTangentToWorld(normalTS, half3x3(tangente, input.tangentWS.w * cross(geometrie, tangente), geometrie)));
                half3 vue = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half3 cuite = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                cuite = lerp(dot(cuite, half3(0.3h, 0.59h, 0.11h)).xxx, cuite, _Vif) * _BaseColor.rgb;
                ObjetPoint p = ObjetCalcul(TEXTURE2D_ARGS(_Detail, sampler_Detail), cuite, input.matiere, _Code, half4(_Nuance, _Cristal, _Smoothness, _Humide), _Filon, input.lieu,
                    input.positionWS.y, geometrie, normale, vue, distance(input.positionWS, _WorldSpaceCameraPos), _Lueur.rgb, _Time.y);

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = p.normale;
                inputData.viewDirectionWS = vue;
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                BRDFData brdf;
                half alpha = 1.0h;
                InitializeBRDFData(p.couleur, p.metal, half3(0.0h, 0.0h, 0.0h), p.lisse, alpha, brdf);
                AmbientOcclusionFactor ecran = GetScreenSpaceAmbientOcclusion(inputData.normalizedScreenSpaceUV);
                half creux = min(p.creux, ecran.indirectAmbientOcclusion);

                Light fond = EdsSoleil(input.positionWS);
                half3 douce = ObjetFond(p.normale, fond.color, fond.shadowAttenuation) + max(SampleSH(p.normale), 0.0h) * OBJET_AMBIANCE;
                douce = (douce + ObjetLampesFin(input.lampes.rgb, input.venue, geometrie, p.normale)) * creux;
                half3 couleur = douce * brdf.diffuse;
                // Le fer et le mouillé renvoient les lampes : un éclat large du côté d'où elles viennent.
                half longueur = max(length(input.venue), 0.0001h);
                half eclat = pow(saturate(dot(p.normale, normalize(input.venue / longueur + vue))), exp2(p.lisse * 7.0h + 1.5h)) * (0.5h + 6.0h * p.lisse * p.lisse);
                couleur += brdf.specular * (douce * 0.35h + input.lampes.rgb * eclat * creux);

                #if defined(_ADDITIONAL_LIGHTS)
                uint nombre = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(nombre)
                    Light lampe = GetAdditionalLight(lightIndex, inputData.positionWS, inputData.shadowMask);
                    lampe.distanceAttenuation = min(lampe.distanceAttenuation, 1.0 / OBJET_PRES);
                    couleur += LightingPhysicallyBased(brdf, lampe, p.normale, vue) * creux;
                LIGHT_LOOP_END
                #endif

                couleur += p.lueur + _Etat.rgb * (0.75h + 0.5h * saturate(dot(p.normale, vue)));
                couleur = MixFog(couleur, input.lampes.w);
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
            // Ombre de la lumière de remplissage seulement.
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 Vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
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
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 Vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return TransformWorldToHClip(TransformObjectToWorld(input.positionOS.xyz));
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
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalWS : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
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
