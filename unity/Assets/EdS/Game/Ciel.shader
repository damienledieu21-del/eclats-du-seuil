// V3.26.2 : le ciel du dehors, accordé à l'heure et au temps (couleurs de EdS.Runtime, LightTable, posées par StyleWorld). Il lit le même panorama que
// « Skybox/Panoramic » et garde ses noms de réglages (_MainTex, _Rotation, _Tint, _Exposure) ; le calcul est dans Ciel.hlsl. « Part du panorama » à 1 :
// le panorama seul, comme avant (l'Envers). Affichage seulement.
Shader "EdS/Ciel"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Panorama", 2D) = "grey" {}
        _Tint ("Teinte du panorama", Color) = (0.5, 0.5, 0.5, 0.5)
        _Exposure ("Clarté du panorama", Float) = 1
        _Rotation ("Rotation", Range(0, 360)) = 0
        _Panorama ("Part du panorama", Range(0, 1)) = 1
        _Photo ("Clarté d'origine du panorama", Float) = 1
        _Horizon ("Bas du ciel", Color) = (0.8, 0.87, 0.96, 1)
        _Haut ("Haut du ciel", Color) = (0.24, 0.45, 0.78, 1)
        _Clair ("Nuages au soleil", Color) = (1, 1, 1, 1)
        _Sombre ("Nuages à l'ombre", Color) = (0.68, 0.75, 0.85, 1)
        _Lueur ("Lueur du soleil", Color) = (1, 0.93, 0.78, 1)
        _LueurForce ("Force de la lueur", Range(0, 1)) = 0
        _Couvert ("Couvert", Range(0, 1)) = 0
        _Etoiles ("Étoiles", Range(0, 1)) = 0
        [HideInInspector] _Soleil ("Direction du soleil", Vector) = (0, 1, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Background" "Queue" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Ciel"
            Cull Off
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/EntityLighting.hlsl"
            #include "Ciel.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_HDR;
                float4 _Tint;
                float4 _Horizon;
                float4 _Haut;
                float4 _Clair;
                float4 _Sombre;
                float4 _Lueur;
                float4 _Soleil;
                float _Exposure;
                float _Rotation;
                float _Panorama;
                float _Photo;
                float _LueurForce;
                float _Couvert;
                float _Etoiles;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 vers : TEXCOORD0; float3 photo : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                // Même rotation que Skybox/Panoramic : le ciel tourne, la lecture du panorama garde la direction d'origine.
                float angle = _Rotation * PI / 180.0, s = sin(angle), c = cos(angle);
                float3 p = input.positionOS.xyz;
                float3 tourne = float3(c * p.x - s * p.z, p.y, s * p.x + c * p.z);
                output.vers = tourne;
                output.photo = p;
                output.positionCS = TransformObjectToHClip(tourne);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = normalize(input.photo);
                float2 uv = float2(0.5 - atan2(p.z, p.x) * (0.5 / PI), 1.0 - acos(clamp(p.y, -1.0, 1.0)) / PI);
                float3 photo = DecodeHDREnvironment(SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 0), _MainTex_HDR);
                // Le double de Skybox/Panoramic en espace Linéaire (unity_ColorSpaceDouble) : une teinte (0,5 ; 0,5 ; 0,5) ne change rien.
                float3 panorama = photo * _Tint.rgb * 4.59479 * _Exposure;
                float3 ciel = CielCouleur(normalize(input.vers), min(photo * _Photo, 8.0), _Soleil.xyz, _Horizon.rgb, _Haut.rgb, _Clair.rgb, _Sombre.rgb,
                    _Lueur.rgb, _LueurForce, _Couvert, _Etoiles, _Time.y);
                // Le ras du ciel garde la couleur de la brume ; à 1 (l'Envers), le panorama seul, jusqu'en bas.
                float part = _Panorama < 0.999 ? _Panorama * smoothstep(0.0, 0.16, normalize(input.vers).y) : 1.0;
                return half4(lerp(ciel, panorama, part), 1.0);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
