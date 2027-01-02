// V3.28.1 : tout ce qui brille et flotte dans un dessous (flammes, halos, braises, fumée fine, poussière, gouttes, rais de jour, scintillement des cristaux, brume
// basse) : un seul maillage, une seule matière, donc un seul dessin par image, et rien à calculer pour le processeur (i5-760). Additif : rien à trier.
// Aucune texture. Maillage : DungeonGlints (EdS.Runtime), posé par DungeonMood.
Shader "EdS/Lueurs"
{
    Properties { }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+50" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Lueurs.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;   // centre de l'élément
                float4 coin : TEXCOORD0;        // coin (x, y), genre, tirage
                float4 taille : TEXCOORD1;      // largeur, hauteur, course
                float4 axe : TEXCOORD2;         // rai de jour
                float4 couleur : TEXCOORD3;     // couleur linéaire, force comprise
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 coin : TEXCOORD0;
                float3 couleur : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 droite = UNITY_MATRIX_V[0].xyz, haut = UNITY_MATRIX_V[1].xyz, centre = TransformObjectToWorld(input.positionOS.xyz);
                float force;
                float3 place = LueurPlace(centre, input.coin.xy, input.coin.z, input.coin.w, input.taille, input.axe.xyz, _WorldSpaceCameraPos, droite, haut, _Time.y, force);
                output.positionCS = TransformWorldToHClip(place);
                output.coin = input.coin;
                // La brume du lieu éteint ce qui est loin (additif : vers le noir, pas vers sa couleur), un peu après les murs.
                output.couleur = input.couleur.rgb * (force * _EdsLueurs.w * (1.0 - smoothstep(16.0, 48.0, distance(centre, _WorldSpaceCameraPos))));
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                return half4(LueurForme(input.coin.xy, input.coin.z, input.coin.w, input.couleur, _Time.y), 0.0);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
