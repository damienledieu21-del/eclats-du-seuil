// V2.44.3 (décision de Damien du 20 novembre 2026 : toits enneigés par shader sur tous les bâtiments, sans crédit) : couche de neige posée
// par-dessus le décor (toits, rochers, sol, murets, objets), pour URP. Le jeu (SnowCover) double chaque modèle du décor d'un rendu de
// cette couche ; elle ne dessine que les faces tournées vers le haut, d'autant plus qu'il neige (neige de la plaine, ou du col au-dessus de
// sa limite), avec un bord irrégulier. Transparente, sans écriture de profondeur, légèrement avancée vers la caméra. Affichage seulement.
Shader "EdS/Neige"
{
    Properties
    {
        _SnowColor ("Couleur de la neige", Color) = (0.93, 0.94, 0.95, 1)
        _Slope ("Pente qui garde la neige (normale y)", Range(0, 1)) = 0.45
        [HideInInspector] _Sol ("Nappe du sol : hauteur (m), écart au loin (pixels, m au plus), chemins (0 ou 1)", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Chemins ("Peinture du sol (chemins dans l'alpha)", 2D) = "black" {}
        [HideInInspector] _CheminsPlace ("Coin (x, z) et côtés inverses du sol", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-50" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Neige"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            // V3.26.5 : une seule couche de neige par point de l'image. Sur la place (téléphone, ancien sol), la nappe du sol et la neige des pavés se superposaient :
            // deux couches à demi transparentes au-dessus des pavés, une à côté, d'où une ligne droite au bord de la place.
            Stencil { Ref 2 ReadMask 2 WriteMask 2 Comp NotEqual Pass Replace }
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "SoleilOmbre.hlsl"
            #include "NeigeRouge.hlsl"
            #include "NeigeLumiere.hlsl"
            #include "NeigeSol.hlsl"

            TEXTURE2D(_Chemins); SAMPLER(sampler_Chemins);

            CBUFFER_START(UnityPerMaterial)
                half4 _SnowColor;
                half _Slope;
                float4 _Sol;
                float4 _CheminsPlace;
            CBUFFER_END

            // Posées par SeasonView (globales ; jamais posées, elles valent 0 et rien n'est dessiné).
            half _EdsSnow;
            float4 _EdsSnowPass;   // neige du col : quantité, limite (m), fondu (m)

            half EdsSnowAt(float y)
            {
                half colSnow = _EdsSnowPass.x * saturate((y - (_EdsSnowPass.y - _EdsSnowPass.z)) / max(_EdsSnowPass.z, 0.01));
                return max(_EdsSnow, colSnow);
            }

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
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half fogFactor : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                if (_Sol.x > 0.0)
                {
                    float pixel = 2.0 / max(1.0, abs(UNITY_MATRIX_P._m11) * _ScaledScreenParams.y);
                    positionWS.y += NeigeHauteur(_Sol.x, _Sol.y, distance(positionWS, _WorldSpaceCameraPos), pixel, _Sol.z, positionWS.y);
                }
                output.positionCS = TransformWorldToHClip(positionWS);
                output.positionWS = positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half snow = EdsSnowAt(input.positionWS.y);
                half3 normal = normalize(input.normalWS);
                // Faces tournées vers le haut : de la pente réglée à l'horizontale ; bord irrégulier (bruit), plus de neige au faîte.
                float2 p = input.positionWS.xz;
                half n = (half)(Noise(p * 0.7) * 0.6 + Noise(p * 3.1) * 0.4);
                half up = smoothstep(_Slope, _Slope + 0.3h, normal.y + (n - 0.5h) * 0.2h);
                half alpha = saturate(snow * 1.3h * up * (0.75h + 0.5h * n));
                if (_Sol.w > 0.5)
                {
                    float2 place = (p - _CheminsPlace.xy) * _CheminsPlace.zw;
                    alpha *= (half)NeigeTassee(p, SAMPLE_TEXTURE2D_LOD(_Chemins, sampler_Chemins, place, 0).a);
                }
                clip(alpha - 0.01h);

                Light sun = EdsSoleil(input.positionWS);
                // V3.16 (défaut 6 de l'essai complet du 10 décembre 2026 : « neige des hauteurs : sol blanc uniforme, surexposé, sans relief ») :
                // moins de lumière renvoyée (la neige était plus claire que le blanc de l'écran au soleil), des ombres bleutées, le relief
                // marqué par la pente (plus sombre sur les faces moins à plat) et un grain doux (congères, traces du vent).
                // V3.26.2 (espace Linéaire) : blanche au soleil, bleutée à l'ombre, rosée le soir (NeigeLumiere.hlsl) ; les lanternes proches l'éclairent.
                half direct = EdsNeigeFace(dot(normal, sun.direction)) * sun.shadowAttenuation;
                half3 light = EdsNeigeOmbre(SampleSH(normal)) + EdsNeigeSoleil(sun.color) * direct * 0.85h;
                #if defined(_ADDITIONAL_LIGHTS)
                    uint lampes = min((uint)GetAdditionalLightsCount(), 4u);
                    for (uint i = 0u; i < lampes; i++)
                    {
                        Light lampe = GetAdditionalLight(i, input.positionWS);
                        light += lampe.color * (lampe.distanceAttenuation * saturate(dot(normal, lampe.direction)));
                    }
                #endif
                half relief = lerp(0.72h, 1.0h, smoothstep(_Slope, 1.0h, normal.y));
                half grain = 0.9h + 0.1h * (half)Noise(p * 0.23) + 0.04h * (half)Noise(p * 9.7);
                half3 color = _SnowColor.rgb * light * relief * grain;
                // Éclat discret des cristaux au soleil.
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half miroir = saturate(dot(normal, normalize(sun.direction + view)));
                color += sun.color * (pow(miroir, 80.0h) * 0.15h + pow(miroir, 16.0h) * 0.12h * _EdsGroundShine.a) * sun.shadowAttenuation;
                // V3.26.2 : le soir et sur un sol mouillé, vue de biais, la neige tassée renvoie un peu du bas du ciel.
                half rasant = 1.0h - saturate(dot(normal, view));
                color = lerp(color, _EdsGroundShine.rgb, rasant * rasant * rasant * rasant * 0.55h * _EdsGroundShine.a);
                // Essai du 22 décembre 2026 (« la neige vire au rose bonbon ») : le blanc renvoyait à la fois la lune rouge et l'ombre bleue de la nuit.
                // La Nuit Rouge, elle garde sa clarté et son relief, dans un rouge sombre et terne (MoonLooks.SnowTint).
                color = EdsNeigeRouge(color, 1.0h);
                // V3.26.2 : bornée en lumière (le rendu des tons la porte au blanc de l'écran sans l'écraser), sans changer de teinte.
                color *= min(1.0h, 2.0h / max(max(color.r, max(color.g, color.b)), 0.001h));
                color = MixFog(color, input.fogFactor);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
