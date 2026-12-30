// Eau d'une crue (essai du 22 décembre 2026). Le calcul est dans Crue.hlsl (partagé avec le rendu de contrôle hors de Unity) ; ici, seulement le
// branchement à URP. Le maillage (EdS.Runtime/FloodCourse) donne la place dans le courant, la hauteur d'eau au-dessus du sol et le sens du
// courant : le bord suit donc le terrain sans lire l'image de profondeur (PC modeste et téléphone compris).
Shader "EdS/Crue"
{
    Properties
    {
        _Offset ("Niveau (m) ajouté : la crue monte ou descend", Float) = 0
        _StoneCount ("Pierres dans le courant", Float) = 0
    }

    SubShader
    {
        // Après l'eau ordinaire (Transparent) qu'elle recouvre, avant les particules.
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Crue"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "SoleilOmbre.hlsl"
            #if defined(SHADER_API_MOBILE)
                #define CRUE_LEGER
            #endif
            #include "Crue.hlsl"

            #define CRUE_PIERRES 12

            CBUFFER_START(UnityPerMaterial)
                float _Offset;
                float _StoneCount;
                float4 _Stones[CRUE_PIERRES];   // le long du courant, en travers, rayon (m)
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 flow : TEXCOORD0;    // le long, en travers (m), hauteur d'eau (m), force du courant
                float4 more : TEXCOORD1;    // part montrée, remous du gué, sens du courant (x, z)
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 flow : TEXCOORD1;
                float4 more : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                positionWS.y += _Offset;
                output.positionWS = positionWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.flow = float4(input.flow.xy, input.flow.z + _Offset, input.flow.w);
                output.more = input.more;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float t = _Time.y, fond = input.flow.z;
                clip(fond);
                float pierres = 0.0;
                int count = (int)min(_StoneCount, (float)CRUE_PIERRES);
                for (int i = 0; i < count; i++) pierres = max(pierres, CruePierre(input.flow.xy - _Stones[i].xy, max(0.05, _Stones[i].z), t));
                float pixel = max(length(ddx(input.flow.xy)), length(ddy(input.flow.xy)));
                CrueEau eau = CrueCalcul(input.flow.xy, fond, saturate(input.flow.w), saturate(input.more.y), pierres, t, pixel);
                float2 aval = normalize(input.more.zw + float2(1e-5, 0.0)), travers = float2(-aval.y, aval.x);
                float2 pente = eau.pente.x * aval + eau.pente.y * travers;
                float3 normale = normalize(float3(-pente.x, 1.0, -pente.y));
                float3 regard = GetWorldSpaceNormalizeViewDir(input.positionWS);
                Light sun = EdsSoleil(input.positionWS);
                float3 reflet = reflect(-regard, normale);
                reflet.y = abs(reflet.y);
                float3 couleur = CrueCouleur(eau, fond, normale, regard, sun.direction, sun.color * CrueOmbre(sun.shadowAttenuation), SampleSH(float3(0.0, 1.0, 0.0)), SampleSH(reflet));
                couleur = MixFog(couleur, input.fogFactor);
                return half4(couleur, saturate(eau.opacite * input.more.x));
            }
            ENDHLSL
        }
    }

    FallBack Off
}
