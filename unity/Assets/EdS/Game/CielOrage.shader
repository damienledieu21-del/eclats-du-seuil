// Nuages d'orage par-dessus le ciel du jeu (essai du 22 décembre 2026 : sous l'orage, le panorama de beau temps était seulement assombri). Le calcul est
// dans CielOrage.hlsl. Une demi-boule autour de la caméra, dessinée au plus loin : le décor, l'horizon peint et la pluie passent devant.
Shader "EdS/CielOrage"
{
    Properties
    {
        _Horizon ("Brume du moment", Color) = (0.5, 0.55, 0.6, 1)
        _Cover ("Couvert", Range(0, 1)) = 0
        _Dark ("Orage", Range(0, 1)) = 0
        _Flash ("Éclair", Range(0, 1)) = 0
        _FlashDirection ("Direction de l'éclair, graine de son trait", Vector) = (0, 0.4, 1, 0)
    }

    SubShader
    {
        // Avant la lune (2997) et l'horizon peint (2998, 2999), après le ciel de Unity.
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-480" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Orage"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "CielOrage.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Horizon;
                float4 _FlashDirection;
                float _Cover;
                float _Dark;
                float _Flash;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 direction : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.direction = positionWS - _WorldSpaceCameraPos;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.positionCS.z = UNITY_RAW_FAR_CLIP_VALUE * output.positionCS.w;   // au plus loin, comme le ciel
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                return OrageCiel(normalize(input.direction), _Time.y, _Horizon.rgb, _Cover, _Dark, _Flash, normalize(_FlashDirection.xyz + float3(0.0, 0.0001, 0.0)), _FlashDirection.w);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
