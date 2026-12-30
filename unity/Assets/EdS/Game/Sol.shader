// V3.26.5 (« place vitrine », accord de Damien du 29 décembre 2026) : le sol du dehors sur ordinateur, pour URP (Unity 6) : le terrain peint de la zone et le terrain de
// la région au loin. Un seul passage : les cinq couches de la peinture (le terrain d'URP en demandait deux, l'un par-dessus l'autre), les pavés de la place, l'eau de
// pluie et la neige. Tout le calcul est dans Sol.hlsl, lu aussi par le rendu de contrôle hors de Unity.
//
// Aucun mot-clé à nous : ce qui change (neige, pluie, terrain proche ou lointain) est une valeur. Sans ce shader, et sur téléphone, l'ancien sol reste (GroundSkin).
Shader "EdS/Sol"
{
    Properties
    {
        [NoScaleOffset] _Terre ("Terre", 2D) = "gray" {}
        [NoScaleOffset] _Roche ("Roche", 2D) = "gray" {}
        [NoScaleOffset] _Herbe ("Herbe", 2D) = "gray" {}
        [NoScaleOffset] _Chemin ("Chemin", 2D) = "gray" {}
        [NoScaleOffset] _Champ ("Champ", 2D) = "gray" {}
        [NoScaleOffset] [Normal] _TerreRelief ("Terre, relief", 2D) = "bump" {}
        [NoScaleOffset] [Normal] _RocheRelief ("Roche, relief", 2D) = "bump" {}
        [NoScaleOffset] [Normal] _HerbeRelief ("Herbe, relief", 2D) = "bump" {}
        [NoScaleOffset] [Normal] _CheminRelief ("Chemin, relief", 2D) = "bump" {}
        [NoScaleOffset] [Normal] _ChampRelief ("Champ, relief", 2D) = "bump" {}
        _Tailles ("Répétition (m) : terre et roche, herbe, chemin, champ", Vector) = (5, 5, 4, 3)
        [HideInInspector] [NoScaleOffset] _Melange ("Peinture : terre, roche, herbe, chemin", 2D) = "black" {}
        [HideInInspector] [NoScaleOffset] _Melange2 ("Peinture : champ", 2D) = "black" {}
        [HideInInspector] [NoScaleOffset] _Plan ("Plan de la place", 2D) = "black" {}
        [HideInInspector] _PlanPlace ("Plan : coin (x, z), 1 / côté, présent", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Terrain ("Terrain : taille (x, z), coin du terrain moins coin du plan (x, z)", Vector) = (1, 1, 0, 0)
        [HideInInspector] _Genre ("Terrain peint (0) ou terrain de la région (1) ; champs et chemins peints (0 ou 1)", Vector) = (0, 1, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry-100" "RenderPipeline" = "UniversalPipeline" "TerrainCompatible" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _Tailles;
            float4 _PlanPlace;
            float4 _Terrain;
            float4 _Genre;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Sol"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma exclude_renderers gles3
            #pragma vertex Vert
            #pragma fragment Frag
            // Le moins de variantes possible : celles de la lumière d'URP, sans instances.
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "SoleilOmbre.hlsl"
            #include "NeigeRouge.hlsl"

            // Saisons (SeasonView) ; jamais posées, elles valent 0.
            half4 _EdsSeasonTint;
            half _EdsSnow;
            float4 _EdsSnowPass;   // neige du col : quantité, limite (m), fondu (m)

            #include "Sol.hlsl"

            TEXTURE2D(_Terre); SAMPLER(sampler_Terre);   // un seul filtre pour les dix images (seize filtres au plus par shader)
            TEXTURE2D(_Roche); TEXTURE2D(_Herbe); TEXTURE2D(_Chemin); TEXTURE2D(_Champ);
            TEXTURE2D(_TerreRelief); TEXTURE2D(_RocheRelief); TEXTURE2D(_HerbeRelief); TEXTURE2D(_CheminRelief); TEXTURE2D(_ChampRelief);
            TEXTURE2D(_Melange); SAMPLER(sampler_Melange);
            TEXTURE2D(_Melange2);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float4 lieu : TEXCOORD2;    // m depuis le coin du terrain, puis depuis le coin du plan
                half fogFactor : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                // Le Bourg est à plus de 1 100 m de l'origine : le détail part du coin du terrain (coordonnées de Unity), jamais de positionWS, dont l'arrondi
                // ferait grésiller les pavés. Au loin (terrain de la région), l'arrondi ne se voit pas.
                float2 lieu = input.uv * _Terrain.xy;
                output.lieu = _Genre.x < 0.5 ? float4(lieu, lieu + _Terrain.zw) : output.positionWS.xzxz;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            // Couleur et pente d'une couche, lues seulement là où elle compte (les pentes de lecture sont prises avant le branchement).
            #define SOL_COUCHE(part, image, relief, taille) \
                UNITY_BRANCH if (part > 0.004h) \
                { \
                    float2 u = lieu / taille; \
                    image##Photo = SAMPLE_TEXTURE2D_GRAD(image, sampler_Terre, u, dx / taille, dy / taille).rgb; \
                    pente += UnpackNormal(SAMPLE_TEXTURE2D_GRAD(relief, sampler_Terre, u, dx / taille, dy / taille)).xy * part * fort; \
                }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 sol = normalize(input.normalWS);
                float2 lieu = input.lieu.xy, dx = ddx(lieu), dy = ddy(lieu);
                float loin = distance(input.positionWS, _WorldSpaceCameraPos);
                half4 couches;
                half champ = 0.0h;
                if (_Genre.x < 0.5)
                {
                    float2 uv = lieu / _Terrain.xy;
                    couches = SAMPLE_TEXTURE2D_LOD(_Melange, sampler_Melange, uv, 0);
                    couches.a *= (half)_Genre.y;
                    champ = SAMPLE_TEXTURE2D_LOD(_Melange2, sampler_Melange, uv, 0).r * (half)_Genre.y;
                }
                else
                {
                    // Le terrain de la région n'a pas de peinture : de l'herbe, et la roche des pentes raides, comme sur le terrain peint (GroundCompute).
                    half raide = saturate((sqrt(saturate(1.0h - sol.y * sol.y)) / max(sol.y, 0.05h) - 0.6h) * 2.0h);
                    couches = half4(0.0h, raide, 1.0h - raide, 0.0h);
                }

                half fort = (half)saturate(1.4 - loin / 45.0);   // le relief des photos ne se lit que de près
                half2 pente = half2(0.0h, 0.0h);
                half3 _TerrePhoto = half3(0.1h, 0.08h, 0.06h), _RochePhoto = half3(0.2h, 0.2h, 0.2h), _HerbePhoto = half3(1.0h, 1.0h, 1.0h), _CheminPhoto = _TerrePhoto, _ChampPhoto = _TerrePhoto;
                // La terre se lit aussi sous l'herbe usée et au bord des pavés : partout sur le terrain peint proche.
                half dessous = _Genre.x < 0.5 ? max(couches.r, 0.3h * (half)step(loin, 90.0) * couches.b) : 0.0h;
                SOL_COUCHE(dessous, _Terre, _TerreRelief, _Tailles.x)
                SOL_COUCHE(couches.g, _Roche, _RocheRelief, _Tailles.x)
                SOL_COUCHE(couches.a, _Chemin, _CheminRelief, _Tailles.z)
                SOL_COUCHE(champ, _Champ, _ChampRelief, _Tailles.w)
                SOL_COUCHE(couches.b, _Herbe, _HerbeRelief, _Tailles.y)
                // De la photo d'herbe, le grain seulement : sa couleur moyenne (sa plus petite réduction) est retirée, celle du pré vient de SolHerbe, comme pour
                // les touffes.
                if (couches.b > 0.004h)
                    _HerbePhoto = clamp(_HerbePhoto / max(SAMPLE_TEXTURE2D_LOD(_Herbe, sampler_Terre, float2(0.5, 0.5), 16.0).rgb, 0.004h), 0.0h, 2.6h);

                half colSnow = _EdsSnowPass.x * saturate((input.positionWS.y - (_EdsSnowPass.y - _EdsSnowPass.z)) / max(_EdsSnowPass.z, 0.01));
                // La neige ne tient ni sur les pentes raides, ni au ras de l'eau (le lit est à -1 m ; le fossé du Bourg, plus profond, est à sec).
                half tient = smoothstep(0.42h, 0.72h, sol.y) * (half)max(smoothstep(-0.30, -0.12, input.positionWS.y), 1.0 - smoothstep(-1.15, -1.02, input.positionWS.y));
                half neige = max(_EdsSnow, colSnow) * tient;

                SolPoint s = SolCalcul(input.positionWS.xz, input.lieu.zw, couches, champ, _TerrePhoto, _RochePhoto, _HerbePhoto, _CheminPhoto, _ChampPhoto, pente, loin, neige,
                    smoothstep(0.955h, 0.99h, sol.y));
                half3 normale = normalize(sol + half3(-s.pente.x, 0.0h, -s.pente.y));
                half3 vue = GetWorldSpaceNormalizeViewDir(input.positionWS);
                UNITY_BRANCH
                if (s.eau > 0.01h)
                {
                    half2 rides = SolRides(input.lieu.zw, loin) * s.eau;
                    normale = normalize(half3(sol.x * (1.0h - s.eau), 1.0h, sol.z * (1.0h - s.eau)) + half3(rides.x, 0.0h, rides.y) + (normale - sol) * (1.0h - s.eau));
                }

                Light soleil = EdsSoleil(input.positionWS);
                half directe = 1.0h, abri = 1.0h;
                float2 ecran = GetNormalizedScreenSpaceUV(input.positionCS);
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(ecran);
                    directe = ao.directAmbientOcclusion;
                    abri = ao.indirectAmbientOcclusion;
                #endif
                half3 lueur = soleil.color * (soleil.shadowAttenuation * directe);
                half3 reflet = half3(0.0h, 0.0h, 0.0h);
                UNITY_BRANCH
                if (s.eau > 0.01h || (loin < 60.0 && _EdsGroundShine.a > 0.2h && s.neige < 0.9h))
                {
                    half3 renvoi = reflect(-vue, normale);
                    renvoi.y = abs(renvoi.y);
                    reflet = SolReflet(input.positionWS.xz, input.lieu.zw, renvoi, _EdsGroundShine.rgb, SampleSH(half3(0.0h, 1.0h, 0.0h)));
                }
                half3 couleur = SolEclaire(s, normale, vue, soleil.direction, lueur, SampleSH(normale), reflet, abri);

                #if defined(_ADDITIONAL_LIGHTS)
                    // Les lanternes : leur lumière, et leur éclat sur l'eau et la pierre mouillée.
                    InputData inputData = (InputData)0;
                    inputData.positionWS = input.positionWS;
                    inputData.normalizedScreenSpaceUV = ecran;
                    uint lampes = GetAdditionalLightsCount();
                    half lisse = lerp(s.lisse, 0.93h, s.eau);
                    LIGHT_LOOP_BEGIN(lampes)
                        Light lampe = GetAdditionalLight(lightIndex, input.positionWS);
                        half3 force = lampe.color * (lampe.distanceAttenuation * saturate(dot(normale, lampe.direction)));
                        couleur += force * (s.teinte * s.creux + SolEclat(normale, vue, lampe.direction, lisse));
                    LIGHT_LOOP_END
                #endif

                couleur = EdsNeigeRouge(couleur, s.neige);
                couleur *= lerp(1.0h, min(1.0h, 2.0h / max(max(couleur.r, max(couleur.g, couleur.b)), 0.001h)), s.neige);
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
            Cull Back

            HLSLPROGRAM
            #pragma exclude_renderers gles3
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
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(input.positionOS.xyz), TransformObjectToWorldNormal(input.normalOS), _LightDirection));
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
            #pragma exclude_renderers gles3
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
            #pragma exclude_renderers gles3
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
