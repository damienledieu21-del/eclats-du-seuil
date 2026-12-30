// Essai réaliste 4 (demande de Damien du 27 octobre 2026 : « le maximum de réalisme ») : feuillages, arbres, arbustes et plantes pour URP,
// avec le vent. Éclairage physique d'URP (ombres reçues et projetées, occlusion ambiante de l'écran, brume), transparence découpée
// (feuilles, brins), vu des deux côtés, lumière qui traverse les feuilles à contre-jour. Le vent balance le modèle d'autant plus qu'on
// monte au-dessus de son pied, et fait frémir les feuilles. Affichage seulement.
Shader "EdS/Feuillage"
{
    Properties
    {
        _BaseMap ("Couleur", 2D) = "white" {}
        _BaseColor ("Teinte", Color) = (1, 1, 1, 1)
        _BumpMap ("Relief", 2D) = "bump" {}
        _BumpScale ("Force du relief", Float) = 1
        _Cutoff ("Seuil de transparence", Range(0, 1)) = 0.45
        _Smoothness ("Lissé", Range(0, 1)) = 0.15
        _Wind ("Force du vent", Range(0, 3)) = 0.3
        _WindSpeed ("Vitesse du vent", Range(0, 5)) = 1.2
        _Flutter ("Frémissement des feuilles", Range(0, 1)) = 1
        _Translucency ("Lumière à travers les feuilles", Range(0, 2)) = 0.6
        // V2.25.4 (arbres de l'atelier) : couleur de sommet des cartes × 1,1 (variation de teinte ; 0 : ignorée, comme avant), veines
        // lumineuses de l'arbre corrompu (noir par défaut : rien), faces éliminées réglables (_FaceCull, propre à ce shader pour ne pas
        // reprendre le _Cull d'URP d'une matière convertie : 0 aucune, comme avant ; 2 l'arrière, pour l'écorce).
        _VertexTint ("Couleur de sommet × 1,1", Range(0, 1)) = 0
        _GlowMap ("Émission", 2D) = "black" {}
        [HDR] _GlowColor ("Couleur d'émission", Color) = (0, 0, 0, 1)
        [Enum(UnityEngine.Rendering.CullMode)] _FaceCull ("Faces éliminées", Float) = 0
        // V2.44.3 : feuillage de la saison d'avant (posé par le jeu pendant la transition de 7 jours) et sa part (0 : aucun, 1 : en fondu).
        [HideInInspector] _PrevMap ("Feuillage de la saison d'avant", 2D) = "white" {}
        [HideInInspector] _HasPrev ("Fondu de saison", Float) = 0
        [HideInInspector] _Cull ("__cull", Float) = 0
        // V3.23.25 : fondu devant le héros (copie posée par SpaceView quand l'arbre cache le héros) : opacité de la passe éclairée et son
        // mélange (propres à ce shader, comme _FaceCull). Par défaut : plein, sans mélange, profondeur écrite, comme avant.
        [HideInInspector] _Fade ("Fondu devant le héros", Range(0, 1)) = 1
        [HideInInspector] _FadeSrc ("__fadesrc", Float) = 1
        [HideInInspector] _FadeDst ("__fadedst", Float) = 0
        [HideInInspector] _FadeZWrite ("__fadezwrite", Float) = 1
        // V3.29.2 : imposteur (posé par SpaceView.Trees) : correction de la couleur peinte vers celle de l'arbre proche (rgb), 1 ou 2 dans a (FeuilleImposteur) ; 0 : un arbre.
        [HideInInspector] _Imposteur ("Imposteur", Vector) = (1, 1, 1, 0)
        [HideInInspector] _PrevColor ("Teinte de la saison d'avant", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);
        SAMPLER(sampler_BumpMap);
        TEXTURE2D(_GlowMap);
        SAMPLER(sampler_GlowMap);
        TEXTURE2D(_PrevMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _BumpMap_ST;
            half4 _BaseColor;
            half _BumpScale;
            half _Cutoff;
            half _Smoothness;
            float _Wind;
            float _WindSpeed;
            float _Flutter;
            half _Translucency;
            float _Cull;
            half _VertexTint;
            half4 _GlowColor;
            half _HasPrev;
            half _Fade;
            half4 _Imposteur;
            half4 _PrevColor;
        CBUFFER_END

        // V2.44.3 : progression de la transition (y de _EdsSeason, adoucie, 0 à 1), posée par SeasonView.
        float4 _EdsSeason;

        // V2.44.3 : feuillage de la saison montrée, fondu depuis celui de la saison d'avant pendant la transition (les feuilles roussissent
        // puis tombent une à une : l'alpha suit le mélange, le seuil découpe). Sans saison d'avant posée : la texture seule, comme avant.
        half4 Leaf(float2 uv)
        {
            half4 now = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv) * _BaseColor;
            if (_HasPrev < 0.5h) return now;
            half4 before = SAMPLE_TEXTURE2D(_PrevMap, sampler_BaseMap, uv) * _PrevColor;   // V3.29.2 : chaque saison a sa teinte, fondue avec son image
            return lerp(before, now, (half)saturate(_EdsSeason.y));
        }

        // Saisons : teinte de saison et neige posées par SeasonView (globales ; jamais posées, elles valent 0 et rien ne change).
        half4 _EdsSeasonTint;
        half _EdsSnow;
        float4 _EdsSnowPass;   // V2.44.3 : neige du col (quantité, limite en m, fondu en m)

        // V2.44.3 : neige au point de hauteur y : celle de la plaine, ou celle du col au-dessus de sa limite (fondu en dessous).
        half EdsSnowAt(float y)
        {
            half colSnow = _EdsSnowPass.x * saturate((y - (_EdsSnowPass.y - _EdsSnowPass.z)) / max(_EdsSnowPass.z, 0.01));
            return max(_EdsSnow, colSnow);
        }

        half3 EdsSeason(half3 albedo, half up, float y)
        {
            albedo = lerp(albedo, albedo * _EdsSeasonTint.rgb * 2.0h, _EdsSeasonTint.a);
            half snow = EdsSnowAt(y);   // V3.26.2 : givre et neige en lumière (espace Linéaire), plus en couleurs d'écran
            // V3.16 (défaut 6 de l'essai complet du 10 décembre 2026 : « fougères et touffes d'herbe vert vif posées sur la neige ») : sous la
            // neige, tout le végétal est givré, terne et pâli, même ses faces dressées (avant : seules les faces tournées vers le haut
            // blanchissaient, et les brins droits restaient d'un vert vif sur la neige).
            half luma = dot(albedo, half3(0.3h, 0.59h, 0.11h));
            half3 frost = lerp(albedo, half3(luma, luma, luma) * half3(0.64h, 0.7h, 0.78h) + 0.16h, saturate(snow * 0.85h));
            return lerp(frost, half3(0.78h, 0.8h, 0.82h), saturate(snow * saturate(up * 1.5h - 0.3h)));
        }


        // Vent : balancement de tout le modèle (croît avec la hauteur au-dessus de son pied) et frémissement des feuilles.
        float3 Windy(float3 positionWS)
        {
            float3 pivot = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
            float h = max(0.0, positionWS.y - pivot.y);
            float phase = dot(pivot.xz, float2(0.131, 0.217));
            float t = _Time.y * _WindSpeed;
            float sway = sin(t + phase) * 0.6 + sin(t * 2.3 + phase * 1.7 + positionWS.x * 0.35) * 0.25;
            float bend = _Wind * sway * (h * 0.08 + h * h * 0.01);
            float flutter = sin(t * 7.0 + dot(positionWS, float3(1.7, 2.3, 1.1))) * 0.02 * _Flutter * saturate(h * 2.0);
            positionWS.xz += float2(0.8, 0.6) * bend + flutter;
            positionWS.y += flutter * 0.5;
            return positionWS;
        }
        ENDHLSL

        Pass
        {
            Name "Feuillage"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_FaceCull]
            Blend [_FadeSrc] [_FadeDst]
            ZWrite [_FadeZWrite]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            // Rendu Forward+ (Unity 6.0 : _FORWARD_PLUS ; 6.1 et après : _CLUSTER_LIGHT_LOOP) : sans lui, le feu de la forge n'éclairerait
            // pas les feuillages.
            #pragma multi_compile _ _FORWARD_PLUS _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #define _SPECULAR_SETUP 1   // V3.29.2 : l'éclat se règle à part (SurfaceData.specular) : celui de l'écorce, presque rien pour les feuilles
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "NeigeRouge.hlsl"
            #include "FeuilleLumiere.hlsl"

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
                half fogFactor : TEXCOORD4;
                half3 tint : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                float3 positionWS = Windy(TransformObjectToWorld(input.positionOS.xyz));
                VertexNormalInputs normals = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                output.positionWS = positionWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.normalWS = normals.normalWS;
                output.tangentWS = half4(normals.tangentWS, input.tangentOS.w * GetOddNegativeScale());
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                output.tint = lerp(half3(1.0h, 1.0h, 1.0h), input.color.rgb * 1.1h, _VertexTint);
                return output;
            }

            half4 Frag(Varyings input, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half4 albedo = Leaf(input.uv);
                clip(albedo.a - _Cutoff);
                albedo.rgb *= input.tint;

                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);
                half3 normalWS = normalize(input.normalWS);
                half3 tangentWS = normalize(input.tangentWS.xyz);
                half3 bitangentWS = input.tangentWS.w * cross(normalWS, tangentWS);
                half3 houppier = normalWS;
                normalWS = normalize(TransformTangentToWorld(normalTS, half3x3(tangentWS, bitangentWS, normalWS)));
                // V3.29.2 : les cartes des arbres de l'atelier portent la normale de leur houppier (vers le dehors), et montrent presque toutes leur dos : retournée, elle
                // regardait le cœur de l'arbre : feuilles sans soleil, et tout le reflet rasant du ciel par-dessus, d'où leur gris-bleu. Une feuille garde sa normale.
                half feuille = step(0.01h, _Translucency);
                normalWS = feuille > 0.5h || IS_FRONT_VFACE(facing, true, false) ? normalWS : -normalWS;
                // L'imposteur, un simple panneau : le volume de l'arbre, retrouvé dans sa cellule (8 angles × 4 saisons).
                if (_Imposteur.a > 0.5h)
                {
                    float2 cellule = frac(input.uv * float2(8.0, 4.0)) * 2.0 - 1.0;
                    half3 vers = GetWorldSpaceNormalizeViewDir(input.positionWS);
                    half3 cote = normalize(cross(half3(0.0h, 1.0h, 0.0h), vers));
                    cote *= dot(cote, tangentWS) < 0.0h ? -1.0h : 1.0h;
                    normalWS = normalize(cote * half(cellule.x) * 1.3h + half3(0.0h, 1.0h, 0.0h) * half(cellule.y * 1.1 + 0.25) + vers * 0.55h);
                    albedo.rgb = FeuilleImposteur(albedo.rgb, _Imposteur);
                }

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.fogCoord = input.fogFactor;
                inputData.bakedGI = SampleSH(normalWS);
                inputData.bakedGI = lerp(inputData.bakedGI, FeuilleCiel(inputData.bakedGI), feuille);   // V3.29.2 : à l'ombre, un vert, pas un turquoise
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = EdsSeason(albedo.rgb, normalWS.y, input.positionWS.y);   // saisons : teinte et neige sur le dessus
                surface.alpha = 1.0h;
                surface.metallic = 0.0h;
                surface.smoothness = _Smoothness * (1.0h - feuille);   // V3.29.2 : plus de reflet du ciel sur les feuilles
                surface.specular = lerp(half3(0.04h, 0.04h, 0.04h), half3(0.012h, 0.012h, 0.012h), feuille);
                surface.normalTS = normalTS;
                surface.occlusion = 1.0h;

                half4 color = UniversalFragmentPBR(inputData, surface);

                // Contre-jour : la lumière du soleil traverse les feuilles vues face au soleil. V3.29.2 : et celles qu'une ou deux autres cachent (l'ombre est lue
                // un peu plus près du soleil) ; d'un vert jaune, comme une vraie feuille (FeuilleLumiere.hlsl).
                Light sun = GetMainLight(inputData.shadowCoord);
                half back = saturate(dot(-inputData.viewDirectionWS, sun.direction));
                half through = max(sun.shadowAttenuation, 0.6h * GetMainLight(TransformWorldToShadowCoord(input.positionWS + sun.direction * 1.1)).shadowAttenuation);
                color.rgb += FeuilleTraverse(surface.albedo, back, dot(houppier, sun.direction)) * sun.color * (_Translucency * 1.3h * through);
                // Essai du 21 décembre 2026 (« de grandes taches vert pâle presque blanches » sur les arbres d'été) : le revers clair des feuilles,
                // peint dans les textures d'été, montait au blanc au soleil de midi. Une feuille verte très éclairée est adoucie sans changer de
                // teinte, en été seulement (MeteoLooks.LeafRolloff et LeafSummer, mêmes nombres) ; ni l'ombre, ni l'écorce, ni la neige ne changent.
                half peak = max(color.r, max(color.g, color.b));
                half blend = (half)saturate(_EdsSeason.y);
                half summer = abs(_EdsSeason.x - 1.0) < 0.5 ? blend : abs(_EdsSeason.x - 2.0) < 0.5 ? 1.0h - blend : 0.0h;
                if (peak > 0.22h && summer > 0.0h)
                {
                    half soft = (0.22h + 0.2h * (1.0h - exp(-(peak - 0.22h) / 0.2h))) / peak;
                    half leaf = saturate((albedo.g - albedo.r) * 25.0h) * (1.0h - saturate(EdsSnowAt(input.positionWS.y) * 4.0h)) * summer;
                    color.rgb *= lerp(1.0h, soft, leaf);
                }
                color.rgb = EdsNeigeRouge(color.rgb, EdsSnowAt(input.positionWS.y) * 1.54h);   // essai du 22 décembre 2026 : le givre ne reste pas rose la Nuit Rouge
                color.rgb += SAMPLE_TEXTURE2D(_GlowMap, sampler_GlowMap, input.uv).rgb * _GlowColor.rgb;

                color.rgb = MixFog(color.rgb, input.fogFactor);
                // V3.23.25 : la découpe garde la forme des feuilles ; l'opacité du fondu ne sert qu'au mélange de la copie transparente.
                return half4(color.rgb, saturate(_Fade));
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
            Cull [_FaceCull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = Windy(TransformObjectToWorld(input.positionOS.xyz));
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                output.positionCS = positionCS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                clip(Leaf(input.uv).a - _Cutoff);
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
            Cull [_FaceCull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionCS = TransformWorldToHClip(Windy(TransformObjectToWorld(input.positionOS.xyz)));
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half Frag(Varyings input) : SV_Target
            {
                clip(Leaf(input.uv).a - _Cutoff);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_FaceCull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionCS = TransformWorldToHClip(Windy(TransformObjectToWorld(input.positionOS.xyz)));
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Frag(Varyings input, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                clip(Leaf(input.uv).a - _Cutoff);
                float3 normalWS = normalize(IS_FRONT_VFACE(facing, true, false) ? input.normalWS : -input.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
                    float2 remappedOctNormalWS = saturate(octNormalWS * 0.5 + 0.5);
                    return half4(PackFloat2To888(remappedOctNormalWS), 0.0);
                #else
                    return half4(normalWS, 0.0);
                #endif
            }
            ENDHLSL
        }
    }

    FallBack Off
}
