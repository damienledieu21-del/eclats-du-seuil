// Essai réaliste 4 (demande de Damien du 27 octobre 2026 : « le maximum de réalisme ») : herbe en brins pour URP, dessinée par milliers
// de touffes (une seule géométrie répétée par la carte graphique, StyleGrass). Couleur du pied à la pointe, nuance différente d'une touffe
// à l'autre, vent qui couche les pointes, ombres et brume reçues. Pas de texture à fournir. Affichage seulement.
Shader "EdS/Herbe"
{
    Properties
    {
        _BaseColor ("Couleur du pied", Color) = (0.2, 0.28, 0.09, 1)
        _TipColor ("Couleur de la pointe", Color) = (0.52, 0.62, 0.27, 1)
        _DryColor ("Couleur des brins secs", Color) = (0.62, 0.56, 0.33, 1)
        _Dryness ("Part de brins secs", Range(0, 1)) = 0.18
        _DryPatches ("Plaques d'herbe sèche", Range(0, 1)) = 0.35
        _Sheen ("Reflet des brins", Range(0, 1)) = 0.25
        _FadeStart ("Début de l'abaissement au loin (m)", Float) = 32
        _FadeEnd ("Fin de l'herbe (m)", Float) = 45
        [HideInInspector] _Reglages ("Version des réglages (posée par le menu)", Float) = 0
        _Wind ("Force du vent", Range(0, 2)) = 0.6
        _WindSpeed ("Vitesse du vent", Range(0, 5)) = 1.6
        _Translucency ("Lumière à travers les brins", Range(0, 2)) = 0.5
        [HideInInspector] _SolPart ("Couleur du pré à son pied (1) ou couleurs d'ici (0 : blé, roseaux, ancien sol)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _TipColor;
            half4 _DryColor;
            half _Dryness;
            half _DryPatches;
            half _Sheen;
            float _FadeStart;
            float _FadeEnd;
            float _Reglages;
            float _Wind;
            float _WindSpeed;
            half _Translucency;
            half _SolPart;
        CBUFFER_END

        #include "SolTeinte.hlsl"   // V3.26.5 : la couleur du pré, la même que sous la touffe
        #include "CampagneSol.hlsl"   // V3.29.2 : et celle de la parcelle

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


        float Hash(float2 p)
        {
            return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
        }

        // V3.27.0 (essai joué du 29 décembre 2026 : « touffes noires et serrées sur la neige ») : ce qui dépasse d'une touffe du pré quand la neige couvre le
        // sol. Sept sur dix sont enfouies, les autres montrent le bout de leurs brins. Le blé, les roseaux et les cailloux gardent leur taille.
        float EdsEnfoui(float3 pivot, float2 uv)
        {
            if (_SolPart < 0.5 || uv.y < -0.5) return 1.0;
            // Par plaques, comme le vent balaie la neige : beaucoup ici, rien là.
            float vent = SAMPLE_TEXTURE2D_LOD(_EdsSolBruit, sampler_EdsSolBruit, pivot.xz / SOL_MOYEN, 0.0).r;
            float sort = saturate(Hash(pivot.xz * 1.37 + 5.1) * 0.8 + (vent - 0.5) * 1.1 + 0.08);
            return lerp(1.0, sort < 0.6 ? 0.0 : 0.35 + (sort - 0.6), saturate(EdsSnowAt(pivot.y) * 1.7 - 0.1));
        }

        // Brin couché par le vent : rafales qui traversent le pré, plus un léger frémissement propre à chaque brin. Le même dans toutes
        // les passes, pour que la profondeur (occlusion ambiante, préparation de la profondeur) colle à l'image.
        float3 Bent(float3 positionOS, float2 uv, out float3 pivot)
        {
            pivot = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
            float3 positionWS = TransformObjectToWorld(positionOS);
            // Essai réaliste 5 : au loin, la touffe s'abaisse en douceur jusqu'à disparaître à la limite de dessin.
            float fade = saturate((_FadeEnd - distance(pivot, _WorldSpaceCameraPos)) / max(0.01, _FadeEnd - _FadeStart));
            float hors = EdsEnfoui(pivot, uv), large = hors > 0.02 ? lerp(0.6, 1.0, hors) : 0.0;   // enfouie : un point, rien à dessiner
            positionWS = pivot + (positionWS - pivot) * float3(large, fade * hors, large);
            float h = saturate(uv.y);   // les têtes de fleurs (uv.y = 2) bougent comme les pointes ; les cailloux (-1) ne bougent pas
            float t = _Time.y * _WindSpeed;
            float gust = sin(t + pivot.x * 0.21 + pivot.z * 0.17) * 0.5 + 0.5;
            float shiver = sin(t * 4.1 + uv.x * 6.2831 + pivot.x * 1.3) * 0.15;
            float bend = (gust * 0.8 + shiver) * _Wind * h * h * 0.25 * hors;
            positionWS.xz += float2(0.8, 0.6) * bend;
            positionWS.y -= bend * bend * 0.5;
            return positionWS;
        }
        ENDHLSL

        Pass
        {
            Name "Herbe"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "SoleilOmbre.hlsl"
            #include "NeigeRouge.hlsl"
            #include "NeigeLumiere.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;      // x : brin (0 à 1), y : hauteur sur le brin (0 au pied, 1 à la pointe)
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half3 color : TEXCOORD2;
                half height : TEXCOORD3;
                half fogFactor : TEXCOORD4;
                half3 sol : TEXCOORD5;      // V3.26.5 : normale du sol au pied de la touffe
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 pivot;
                float3 positionWS = Bent(input.positionOS.xyz, input.uv, pivot);
                float h = saturate(input.uv.y);
                float tint = Hash(pivot.xz);
                half3 green = lerp(_BaseColor.rgb, _TipColor.rgb, h) * (0.85 + 0.3 * tint);
                // Essai réaliste 5 : des plaques plus sèches (bruit doux sur le pré), en plus des brins secs épars.
                float2 cell = floor(pivot.xz * 0.12);
                float2 f = frac(pivot.xz * 0.12);
                f = f * f * (3.0 - 2.0 * f);
                float patch = lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), f.x), lerp(Hash(cell + float2(0, 1)), Hash(cell + float2(1, 1)), f.x), f.y);
                green = lerp(green, lerp(green, _DryColor.rgb * lerp(0.7, 1.0, h), 0.55), saturate((patch - 0.55) * 3.0) * _DryPatches);
                half dry = step(1.0 - _Dryness, Hash(pivot.xz + input.uv.x * 17.0));
                output.color = lerp(green, _DryColor.rgb * lerp(0.6, 1.0, h), dry);
                // V3.26.5 : la touffe prend la couleur du pré à son pied (Sol.shader), un peu plus sombre en bas, plus claire à la pointe ; un brin sur sept a
                // jauni, dans la même clarté.
                if (_SolPart > 0.5)
                {
                    half4 grand = SAMPLE_TEXTURE2D_LOD(_EdsSolBruit, sampler_EdsSolBruit, pivot.xz / SOL_GRAND, 0.0), moyen = SAMPLE_TEXTURE2D_LOD(_EdsSolBruit, sampler_EdsSolBruit, pivot.xz / SOL_MOYEN, 0.0);
                    half3 pre = SolHerbe(grand, moyen, 0.0h) * lerp(0.80, 1.45, h) * (0.88 + 0.24 * tint);
                    pre *= CampagneSol(pivot.xz).rgb;
                    half jauni = step(0.86, Hash(pivot.xz + input.uv.x * 17.0));
                    output.color = lerp(pre, dot(pre, half3(0.3h, 0.59h, 0.11h)) * half3(1.55h, 1.25h, 0.62h) * lerp(0.8, 1.25, h), jauni);
                }
                // Têtes de fleurs : blanc, jaune, violet ou bleu selon la tige.
                if (input.uv.y > 1.5)
                {
                    float pick = Hash(pivot.xz * 3.1 + input.uv.x * 41.0);
                    output.color = pick < 0.4 ? half3(0.85, 0.83, 0.71) : pick < 0.7 ? half3(0.91, 0.6, 0.04) : pick < 0.88 ? half3(0.32, 0.15, 0.64) : half3(0.12, 0.23, 0.83);
                }
                // V3.26.5 : les cailloux du pied des murs et du bord des pavés (StyleGrass.Pebbles).
                bool caillou = input.uv.y < -0.5;
                if (caillou) output.color = half3(0.190, 0.170, 0.145) * (0.6 + 0.8 * Hash(pivot.xz + floor(input.uv.x * 6.0)));
                output.height = caillou ? -1.0 : h;
                output.sol = normalize(TransformObjectToWorldDir(float3(0.0, 1.0, 0.0), false));
                output.positionWS = positionWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half3 normalWS = normalize(IS_FRONT_VFACE(facing, true, false) ? input.normalWS : -input.normalWS);
                // Les brins sont fins : leur normale penche vers le haut, pour une lumière douce comme celle d'un pré.
                // V3.26.5 : vers celle du sol, pas vers le ciel : sur une pente, la touffe a la lumière du pré. Un caillou garde la sienne.
                half caillou = step(input.height, -0.5h), haut = lerp(input.height, 1.0h, caillou);
                normalWS = normalize(lerp(normalWS.y < 0.0h && caillou > 0.5h ? -normalWS : normalWS, input.sol, lerp(0.6h, 0.72h, _SolPart) * (1.0h - caillou)));
                Light sun = EdsSoleil(input.positionWS);
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half diffuse = saturate(dot(normalWS, sun.direction)) * lerp(0.8h, 0.9h, _SolPart) + lerp(0.2h, 0.1h, _SolPart) * (1.0h - caillou);
                half back = pow(saturate(dot(-view, sun.direction)), 3.0h) * _Translucency * haut * (1.0h - caillou);
                // V3.26.2 : l'herbe givrée prend la même lumière que la neige du sol (ni jaune au soleil, ni grise à l'ombre).
                half givre = saturate(EdsSnowAt(input.positionWS.y) * 1.3h);
                half3 ambiance = SampleSH(normalWS);
                half3 light = lerp(sun.color, EdsNeigeSoleil(sun.color), givre) * sun.shadowAttenuation * (diffuse + back) + lerp(ambiance, EdsNeigeOmbre(ambiance), givre);
                // Essai réaliste 5 : léger reflet du soleil sur les brins ; le pied des touffes, à l'ombre des autres brins, plus sombre
                // (moins noir qu'avant).
                half3 halfDir = normalize(sun.direction + view);
                half sheen = pow(saturate(dot(normalWS, halfDir)), 24.0h) * _Sheen * haut * lerp(1.0h, 0.5h, max(_SolPart, caillou));
                half3 brin = EdsSeason(input.color, normalWS.y * haut, input.positionWS.y);
                // V3.27.0 : les brins qui dépassent de la neige sont de la paille pâle, givrée au pied, pas du vert noirci.
                brin = lerp(brin, lerp(half3(0.66h, 0.66h, 0.66h), half3(0.52h, 0.41h, 0.24h), haut) * lerp(0.85h, 1.15h, saturate(dot(input.color, half3(3.0h, 3.0h, 3.0h)))),
                    saturate(givre * 1.2h) * _SolPart * (1.0h - caillou));
                half3 color = brin * light * lerp(0.62h, 1.0h, haut) + sun.color * sun.shadowAttenuation * sheen * 0.35h;
                color = EdsNeigeRouge(color, EdsSnowAt(input.positionWS.y) * 1.54h);   // essai du 22 décembre 2026 : le givre ne reste pas rose la Nuit Rouge
                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        // Profondeur seule (préparation de la profondeur d'URP) : sans elle, l'herbe disparaîtrait quand URP prépare la profondeur.
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 Vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 pivot;
                return TransformWorldToHClip(Bent(input.positionOS.xyz, input.uv, pivot));
            }

            half Frag(float4 positionCS : SV_POSITION) : SV_Target
            {
                return positionCS.z;
            }
            ENDHLSL
        }

        // Profondeur et normales (occlusion ambiante de l'écran).
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling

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
                half3 normalWS : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 pivot;
                output.positionCS = TransformWorldToHClip(Bent(input.positionOS.xyz, input.uv, pivot));
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Frag(Varyings input, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float3 normalWS = normalize(IS_FRONT_VFACE(facing, true, false) ? input.normalWS : -input.normalWS);
                normalWS = normalize(lerp(normalWS, float3(0, 1, 0), 0.6));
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
