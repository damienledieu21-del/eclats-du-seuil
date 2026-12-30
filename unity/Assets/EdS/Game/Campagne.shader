// V3.29.2 (mission « collines » du 30 décembre 2026) : la rase campagne, pour URP (Unity 6) : arbres, haies, murets, rochers et meules d'un carreau du monde en un seul
// dessin (CountryMesh, CountryView). Une matière pour tout : les feuilles viennent d'une image calculée au lancement (CountryImages), leur couleur d'une table par
// essence et par saison (CountryPalette), la pierre et l'écorce des images du sol. Tout le calcul est dans Campagne.hlsl et FeuilleLumiere.hlsl, lus aussi par le rendu
// de contrôle hors de Unity. Sans ce shader, et sur téléphone, il n'y a pas de campagne et les cases gardent leurs arbres simples (CellStreamView).
Shader "EdS/Campagne"
{
    Properties
    {
        // De près (0) ou de loin (1) : les deux finesses se relaient carte par carte.
        _Loin ("Vue de loin", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float _Loin;
        CBUFFER_END

        #include "Campagne.hlsl"

        struct Attributes
        {
            float4 positionOS : POSITION;
            float4 normalOS : NORMAL;       // normale du houppier ; balancement au vent
            half4 color : COLOR;            // teinte propre ; ouverture au ciel
            float4 carte : TEXCOORD0;       // place dans le rameau, genre, tirage
            float4 ecart : TEXCOORD1;       // écart au milieu de la carte, hauteur au-dessus du pied
        };

        // Le sommet, une fois la carte repliée ou non et balancée ; rend aussi où lire le rameau.
        float3 Sommet(Attributes input, float coupe, out float2 uv)
        {
            float3 place = TransformObjectToWorld(input.positionOS.xyz);
            float3 milieu = place - input.ecart.xyz;
            uv = input.carte.z > CAMPAGNE_PLEIN - 0.5 ? input.carte.xy : CampagneRameau(input.carte.xy, input.carte.z, input.carte.w);
            return milieu + input.ecart.xyz * CampagneTaille(milieu, input.carte.w, _Loin, coupe) + CampagneVent(milieu, input.normalOS.w, _Time.y);
        }

        // La découpe des feuilles ; une pièce pleine passe toujours.
        void Decoupe(float2 uv, float genre)
        {
            if (genre < CAMPAGNE_PLEIN - 0.5) clip(SAMPLE_TEXTURE2D(_EdsCampagneFeuilles, sampler_EdsCampagneFeuilles, uv).a - 0.5);
        }
        ENDHLSL

        Pass
        {
            Name "Campagne"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma exclude_renderers gles3
            #pragma vertex Vert
            #pragma fragment Frag
            // Le moins de variantes possible, celles du sol (Sol.shader).
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "SoleilOmbre.hlsl"
            #include "NeigeRouge.hlsl"

            // Neige (SeasonView) ; jamais posée, elle vaut 0.
            half _EdsSnow;
            float4 _EdsSnowPass;   // neige du col : quantité, limite (m), fondu (m)

            // Images du sol (GroundSkin) : bruit, pavés.
            TEXTURE2D(_EdsSolBruit); SAMPLER(sampler_EdsSolBruit);
            TEXTURE2D(_EdsSolPaves);

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 teinte : TEXCOORD2;
                float2 uv : TEXCOORD3;
                nointerpolation float genre : TEXCOORD4;
                half fogFactor : TEXCOORD5;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = Sommet(input, 1.0, output.uv);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = half3(input.normalOS.xyz);   // les carreaux ne sont ni tournés ni étirés
                output.teinte = input.color;
                output.genre = input.carte.z;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 normale = normalize(input.normalWS);
                half3 vue = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half3 teinte;
                half traverse = 0.0h, feuille = 1.0h;
                half4 image = SAMPLE_TEXTURE2D(_EdsCampagneFeuilles, sampler_EdsCampagneFeuilles, input.uv);
                float matiere = input.genre - CAMPAGNE_PLEIN;
                float2 dx = ddx(input.uv), dy = ddy(input.uv);   // les images de matière ne se lisent que pour les pièces pleines : pas pour les cartes, qui se recouvrent
                [branch] if (matiere < -0.5)
                {
                    clip(image.a - 0.5h);
                    int essence = int(input.genre - 16.0 * floor(input.genre / 16.0 + 0.001) + 0.5);
                    teinte = CampagneFeuille(image, half3(_EdsCampagneEssences[essence].rgb), input.teinte.rgb, essence == 8 || essence == 9 ? 1.0h : 0.0h);
                    traverse = image.b;
                }
                else
                {
                    // Le fil de l'écorce et celui du foin.
                    float2 fil = matiere < 0.5 ? float2(2.4, 0.55) : matiere > 2.5 ? float2(0.8, 3.0) : float2(1.0, 1.0), fin = fil / 0.9, large = fil / 4.3;
                    half4 grain = SAMPLE_TEXTURE2D_GRAD(_EdsSolBruit, sampler_EdsSolBruit, input.uv * fin, dx * fin, dy * fin);
                    half4 gros = SAMPLE_TEXTURE2D_GRAD(_EdsSolBruit, sampler_EdsSolBruit, input.uv * large + 0.2, dx * large, dy * large);
                    half4 pave = SAMPLE_TEXTURE2D_GRAD(_EdsSolPaves, sampler_EdsSolBruit, input.uv / 3.0, dx / 3.0, dy / 3.0);
                    teinte = CampagnePlein(input.teinte.rgb, matiere, grain, gros, pave, normale.y);
                    feuille = 0.0h;
                }

                half neigeCol = _EdsSnowPass.x * saturate((input.positionWS.y - (_EdsSnowPass.y - _EdsSnowPass.z)) / max(_EdsSnowPass.z, 0.01));
                half neige = max(_EdsSnow, neigeCol);
                teinte = CampagneNeige(teinte, normale.y, neige);

                Light soleil = EdsSoleil(input.positionWS);
                half ombre = soleil.shadowAttenuation, ouvert = input.teinte.a;
                float2 ecran = GetNormalizedScreenSpaceUV(input.positionCS);
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(ecran);
                    ombre *= ao.directAmbientOcclusion;
                    ouvert *= ao.indirectAmbientOcclusion;
                #endif
                half3 couleur = CampagneEclaire(teinte, normale, vue, soleil.direction, soleil.color, ombre, SampleSH(normale), ouvert, traverse, feuille);

                #if defined(_ADDITIONAL_LIGHTS)
                    // Lanternes et feux.
                    InputData inputData = (InputData)0;
                    inputData.positionWS = input.positionWS;
                    inputData.normalizedScreenSpaceUV = ecran;
                    uint lampes = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(lampes)
                        Light lampe = GetAdditionalLight(lightIndex, input.positionWS);
                        couleur += teinte * lampe.color * (lampe.distanceAttenuation * lerp(saturate(dot(normale, lampe.direction)), FeuilleFace(dot(normale, lampe.direction)), feuille));
                    LIGHT_LOOP_END
                #endif

                couleur = EdsNeigeRouge(couleur, neige * 1.54h);
                return half4(MixFog(couleur, input.fogFactor), 1.0h);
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
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma exclude_renderers gles3
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                nointerpolation float genre : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 place = Sommet(input, 0.0, output.uv);   // l'ombre reste entière quand la carte se replie devant le héros
                output.genre = input.carte.z;
                // La normale du houppier ne dit rien de la carte : le décalage ne suit que la lumière.
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(place, _LightDirection, _LightDirection));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                output.positionCS = positionCS;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                Decoupe(input.uv, input.genre);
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
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma exclude_renderers gles3
            #pragma vertex Vert
            #pragma fragment Frag

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                nointerpolation float genre : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformWorldToHClip(Sommet(input, 1.0, output.uv));
                output.genre = input.carte.z;
                return output;
            }

            half Frag(Varyings input) : SV_Target
            {
                Decoupe(input.uv, input.genre);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma exclude_renderers gles3
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                nointerpolation float genre : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformWorldToHClip(Sommet(input, 1.0, output.uv));
                output.genre = input.carte.z;
                output.normalWS = half3(input.normalOS.xyz);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                Decoupe(input.uv, input.genre);
                float3 normalWS = normalize(input.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
                    return half4(PackFloat2To888(saturate(octNormalWS * 0.5 + 0.5)), 0.0);
                #else
                    return half4(normalWS, 0.0);
                #endif
            }
            ENDHLSL
        }
    }

    FallBack Off
}
