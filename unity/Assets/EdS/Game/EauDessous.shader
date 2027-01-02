// V3.28.1 (photos des dessous du 29 décembre 2026 : « un carré bleu vif qui déborde de la margelle ») : l'eau des dessous, pour URP. « EdS/Eau », faite pour la
// rivière, reflète le ciel de jour du catalogue : sous terre, elle était bleu vif. Celle-ci est sombre, transparente à son bord, aux couleurs du lieu
// (DungeonWaters) ; elle renvoie les lampes, se ride, et des gouttes y font des ronds. Ni texture nouvelle, ni sonde de reflets, ni profondeur à lire.
Shader "EdS/EauDessous"
{
    Properties
    {
        _Bord ("Au bord (linéaire)", Vector) = (0.2, 0.28, 0.28, 1)
        _Large ("Au large (linéaire)", Vector) = (0.03, 0.12, 0.15, 1)
        _Ecume ("Ce qui flotte (linéaire ; w : part)", Vector) = (0.36, 0.4, 0.4, 0.12)
        _Courant ("Courant (x, z, m/s)", Vector) = (0, 0, 0, 0)
        [NoScaleOffset] _Detail ("Détail (bois, enduit, pierre, tuile)", 2D) = "gray" {}
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Detail); SAMPLER(sampler_Detail);

            CBUFFER_START(UnityPerMaterial)
                half4 _Bord;
                half4 _Large;
                half4 _Ecume;
                float4 _Courant;
            CBUFFER_END

            #include "Objet.hlsl"
            #include "EauDessous.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half2 fond : TEXCOORD1;   // profondeur, brume
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.fond = half2(input.color.r, ComputeFogFactor(output.positionCS.z));
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 vue = GetWorldSpaceNormalizeViewDir(input.positionWS), haut = half3(0.0h, 1.0h, 0.0h);
                half3 fond = ObjetFond(haut, GetMainLight().color, 1.0h) + max(SampleSH(haut), 0.0h) * OBJET_AMBIANCE;
                half4 c = EauCalcul(TEXTURE2D_ARGS(_Detail, sampler_Detail), input.positionWS, input.fond.x, vue, fond, _Bord.rgb, _Large.rgb, _Ecume, _Courant.xy, _Time.y);
                #if defined(_ADDITIONAL_LIGHTS)
                    // La lanterne du héros et les sorts.
                    half2 pente = EauPente(input.positionWS.xz, _Courant.xy, _Time.y, 1.0h);
                    half3 normale = normalize(half3(-pente.x, 1.0h, -pente.y));
                    InputData inputData = (InputData)0;
                    inputData.positionWS = input.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                    uint nombre = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(nombre)
                        Light lampe = GetAdditionalLight(lightIndex, input.positionWS);
                        half3 force = lampe.color * min(lampe.distanceAttenuation, 1.0 / OBJET_PRES);
                        half miroir = saturate(dot(normale, normalize(lampe.direction + vue)));
                        c.rgb += force * (lerp(_Bord.rgb, _Large.rgb, input.fond.x) * saturate(lampe.direction.y) + pow(miroir, 300.0h) * 3.0h);
                    LIGHT_LOOP_END
                #endif
                return half4(MixFog(c.rgb, input.fond.y), c.a);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
