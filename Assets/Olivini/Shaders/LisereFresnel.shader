// PB06 - Lisere lumineux (fresnel) des objets saisissables
// Passe additive ajoutee par-dessus le materiau normal de l'objet (composant LisereSaisissable) :
// les bords de l'objet s'eclairent, plus fort quand la main le survole. On voit ce qu'on peut prendre.
// Leger pour le Quest 2 : une seule passe additive, pas de texture, pas d'ecriture de profondeur.
// _Intensite est pilote a l'execution par LisereSaisissable (repos / survol / tenu).
Shader "Olivini/Lisere fresnel"
{
    Properties
    {
        _Couleur ("Couleur", Color) = (1, 0.82, 0.3, 1)
        _Intensite ("Intensite", Range(0, 3)) = 0.35
        _Puissance ("Finesse du lisere", Range(0.5, 8)) = 3
        _Pulsation ("Pulsation", Range(0, 1)) = 0.25
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Lisere"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Couleur;
                half _Intensite;
                half _Puissance;
                half _Pulsation;
            CBUFFER_END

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
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 v = normalize(GetWorldSpaceViewDir(i.positionWS)); // par oeil en VR
                half nv = saturate(dot(normalize(i.normalWS), v));
                half fresnel = pow(1.0h - nv, _Puissance);
                half pulse = 1.0h + _Pulsation * sin(_Time.y * 3.0);
                return half4(_Couleur.rgb * (fresnel * _Intensite * pulse), 0.0h);
            }
            ENDHLSL
        }
    }
}
