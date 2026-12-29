// V3.26.3 (« place vitrine », accord de Damien du 29 décembre 2026) : façades des bâtiments de l'atelier, pour URP (Unity 6). La couleur et le relief cuits
// (une image pour toute la maison) gardent les grandes formes. De près (rien au-delà de 25 m), les bords du bois, des pierres et des vitres redeviennent
// nets et un détail répété (bois, enduit, pierre, tuile) est posé d'après la matière du point, à l'échelle du monde. Les vitres renvoient un peu du ciel le
// jour et s'allument le soir, chacune à son tour (part des fenêtres allumées, _EdsFenetres).
//
// Un matériau par bâtiment, fait par le jeu à partir de l'ancien (FacadeLook) : sans ce shader ou sans ses images, l'ancien (« Lit ») reste.
// Le fondu d'un bâtiment qui cache le héros ne demande aucune variante (mélange réglé par propriétés). La neige reste la couche à part « EdS/Neige ».
// Palier bas (téléphone) : _EdsFacade.x vaut 0, tout le calcul de près est sauté par un branchement ; les fenêtres restent.
Shader "EdS/Facade"
{
    Properties
    {
        [MainTexture] _BaseMap ("Couleur cuite", 2D) = "white" {}
        [MainColor] _BaseColor ("Teinte", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap ("Relief cuit", 2D) = "bump" {}
        _Smoothness ("Brillant", Range(0, 1)) = 0.15
        [NoScaleOffset] _Masque ("Masque (lueur, vitres, reliefs)", 2D) = "black" {}
        [NoScaleOffset] _Matieres ("Matières et rangs des fenêtres", 2D) = "black" {}
        [NoScaleOffset] _Detail ("Détail (bois, enduit, pierre, tuile)", 2D) = "gray" {}
        _Plancher ("Part des fenêtres toujours allumées la nuit", Range(0, 1)) = 0
        // Fondu (SpaceView.Transparent) : les mêmes propriétés que « Lit », sans mot-clé.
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
            half _Smoothness;
            half _Plancher;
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
            // Le moins de variantes possible (docs/UNITY.md, V3.26.3) : URP retire à la construction ce que le projet n'emploie pas (rendu par grappes,
            // instances, brouillards). Pas d'ombre des lanternes (elles n'en ont pas), pas de lumières cuites.
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            // Reflet du ciel dans les vitres : leur part de miroir est donnée directement (0,04 pour tout le reste).
            #define _SPECULAR_SETUP 1
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_Masque); SAMPLER(sampler_Masque);
            TEXTURE2D(_Detail); SAMPLER(sampler_Detail);
            TEXTURE2D(_Matieres);

            #include "Facade.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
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
                float3 lieu : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                VertexNormalInputs normals = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                // Le point, en mètres depuis le pivot du bâtiment, aux axes du monde. Jamais tiré de positionWS : le Bourg est à plus de 1 100 m de
                // l'origine, et l'arrondi de cette grande distance faisait grésiller le détail des murs tournés vers l'est ou l'ouest.
                output.lieu = mul((float3x3)UNITY_MATRIX_M, input.positionOS.xyz);
                output.normalWS = normals.normalWS;
                output.tangentWS = half4(normals.tangentWS, input.tangentOS.w * GetOddNegativeScale());
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float2 uv = input.uv;
                float2 uvx = ddx(uv), uvy = ddy(uv);
                half3 normale = normalize(input.normalWS);

                half4 masque = SAMPLE_TEXTURE2D(_Masque, sampler_Masque, uv);
                half bord = max(fwidth(masque.g), 0.02h);
                half vitre = saturate((masque.g - 0.5h) / bord + 0.5h) * (1.0h - masque.b);

                // --- De près : bords nets et détail de la matière ---
                float loin = distance(input.positionWS, _WorldSpaceCameraPos);
                half pres = (half)saturate((_EdsFacade.z - loin) / max(_EdsFacade.z - _EdsFacade.y, 0.01));
                pres *= pres * (3.0h - 2.0h * pres);
                half force = pres * (half)_EdsFacade.x;
                float2 uvCouleur = uv;
                half2 ombre = half2(0.0h, 0.0h);
                half2 pente = half2(0.0h, 0.0h);
                half grain = 0.0h, bosse = 0.0h, joint = 0.0h;
                float3 lieu = input.lieu;
                float3 lieuX = ddx(lieu), lieuY = ddy(lieu);
                // La netteté des bords se règle à part du détail ; les deux à 0 (téléphone) : rien n'est lu.
                UNITY_BRANCH
                if (pres * max((half)_EdsFacade.x, (half)_EdsFacade.w) > 0.002h)
                {
                    float pixel = max(length(uvx), length(uvy));
                    FacadeBord b = FacadeNet(TEXTURE2D_ARGS(_Masque, sampler_Masque), uv, SAMPLE_TEXTURE2D_LOD(_Masque, sampler_Masque, uv, 0).a, pixel, _EdsFlou, pres * (half)_EdsFacade.w);
                    uvCouleur = b.uv;
                    pente = b.pente;
                    ombre = half2(b.creux, b.arete) * force;
                    int2 ou = int2(saturate(uv) * (FACADE_CASES - 0.001));
                    uint code = (uint)(LOAD_TEXTURE2D(_Matieres, ou).r * 255.0 + 0.5);
                    float3 droite, montant;
                    FacadeRepere(normalize(cross(lieuY, lieuX) + float3(0, 1e-12, 0)), normale, droite, montant);
                    half3 d = FacadeDetail(TEXTURE2D_ARGS(_Detail, sampler_Detail), code, b.dedans, float2(dot(lieu, droite), dot(lieu, montant)),
                        float2(dot(lieuX, droite), dot(lieuX, montant)), float2(dot(lieuY, droite), dot(lieuY, montant)));
                    d.yz *= force * (1.0h - vitre);
                    grain = d.x * d.y;
                    bosse = d.x * d.z;
                    joint = ((code >> 2) & 3u) == 1u ? (1.0h - b.dedans) * pres * (half)saturate(_EdsFlou * 1024.0 - 0.6) : 0.0h;
                }

                half4 couleur = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, uvCouleur, uvx, uvy);
                half3 albedo = lerp(couleur.rgb, FACADE_MORTIER, joint);
                albedo *= (1.0h + 2.0h * grain) * (1.0h - 0.34h * ombre.x) * (1.0h + 0.10h * ombre.y);
                albedo = lerp(albedo, FACADE_VERRE, vitre * saturate(pres + 0.4h)) * _BaseColor.rgb;

                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv), 1.0h);
                normalTS.xy -= pente * (ombre.y * 0.35h);
                normalTS = lerp(normalTS, half3(0.0h, 0.0h, 1.0h), vitre);
                half3 tangente = normalize(input.tangentWS.xyz);
                half3 normalWS = normalize(TransformTangentToWorld(normalTS, half3x3(tangente, input.tangentWS.w * cross(normale, tangente), normale)));
                half3 bossee = FacadeBosse(normalWS, lieu, bosse);
                normalWS = force > 0.002h ? bossee : normalWS;

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                inputData.fogCoord = input.fogFactor;
                inputData.bakedGI = SampleSH(normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.alpha = 1.0h;
                surface.specular = lerp(half3(0.04h, 0.04h, 0.04h), half3(0.070h, 0.078h, 0.090h), vitre);
                surface.smoothness = lerp(saturate(_Smoothness + grain * 0.25h), 0.86h, vitre);
                surface.normalTS = normalTS;
                surface.occlusion = 1.0h - 0.35h * ombre.x;

                // --- Fenêtres du soir ---
                UNITY_BRANCH
                if (masque.r > 0.004h && _EdsFenetres.r > 0.0005h)
                {
                    int2 ou = int2(saturate(uv) * (FACADE_CASES - 0.001));
                    half3 feu = FacadeFenetre(LOAD_TEXTURE2D(_Matieres, ou + int2(0, FACADE_CASES)).r, _Plancher);
                    // Dans la vitre, la lampe ; autour, sa lumière sur le cadre et le mur ; dans une vitrine ouverte, sur les étoffes (V3.26.4).
                    surface.emission = feu * (vitre * FacadeCoeur(masque.r) + (1.0h - vitre) * albedo * (min(masque.r, 0.5h) * 0.9h + FacadeVitrine(masque)));
                }

                half4 color = UniversalFragmentPBR(inputData, surface);
                color.rgb = MixFog(color.rgb, input.fogFactor);
                return half4(color.rgb, _BaseColor.a);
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
            // Ombre du soleil seulement : les lanternes n'en portent pas (une variante de moins).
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
