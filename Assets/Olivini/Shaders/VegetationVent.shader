// PB06 - Vegetation au vent (haie, arbustes, massifs fleuris du jardin PB05.6)
// Shader URP tres leger pour le Quest 2 :
//   - les sommets ondulent au vent (rafales lentes + frisson rapide), calcule sur la position monde :
//     deux objets voisins bougent ensemble, comme sous une vraie rafale ;
//   - le pied de la plante reste fixe : le mouvement grandit avec la hauteur au-dessus de l'origine
//     de l'objet (la haie et les buissons ont leur origine au sol) ;
//   - eclairage calcule par sommet (soleil + lumiere ambiante), "enveloppant" pour imiter le feuillage
//     traverse par la lumiere ; une seule lecture de texture par pixel, brouillard URP gere.
// Reprend les proprietes _BaseMap / _BaseColor de Simple Lit : on peut changer le shader d'un materiau
// existant sans perdre sa texture.
// A NE PAS utiliser sur des objets "Batching Static" (le batching statique fusionne les maillages et
// l'origine de l'objet est perdue) : l'outil PB06 retire ce drapeau sur la vegetation.
Shader "Olivini/Vegetation au vent"
{
    Properties
    {
        [MainTexture] _BaseMap ("Texture", 2D) = "white" {}
        [MainColor] _BaseColor ("Teinte", Color) = (1, 1, 1, 1)
        _Enveloppe ("Lumiere enveloppante (feuillage)", Range(0, 1)) = 0.4

        [Header(Vent)]
        _AmplitudeVent ("Amplitude (m)", Range(0, 0.2)) = 0.04
        _VitesseVent ("Vitesse", Range(0, 5)) = 1.2
        _EchelleRafales ("Taille des rafales (m)", Range(0.5, 20)) = 6
        _HauteurRef ("Hauteur ou le vent est plein (m)", Range(0.05, 5)) = 1.5
        _DirectionVent ("Direction (x, z)", Vector) = (1, 0, 0.4, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _Enveloppe;
            float _AmplitudeVent;
            float _VitesseVent;
            float _EchelleRafales;
            float _HauteurRef;
            float4 _DirectionVent;
        CBUFFER_END

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        // Decalage du sommet (en metres, dans le plan horizontal)
        float3 DecalageVent(float3 posWS)
        {
            float3 origine = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
            float poids = saturate((posWS.y - origine.y) / _HauteurRef);

            float2 dir = normalize(_DirectionVent.xz + float2(1e-4, 0.0));
            float t = _Time.y * _VitesseVent;
            float phase = dot(posWS.xz, dir) * (6.2831853 / _EchelleRafales);

            float rafale = sin(t * 0.7 - phase) * 0.5 + 0.5;                       // houle lente, 0..1
            float ondule = sin(t * 2.3 - phase * 3.1 + posWS.y * 1.7);             // balancement
            float frisson = sin(t * 6.1 + dot(posWS, float3(3.7, 2.9, 4.3)));     // feuilles qui tremblent

            float2 d = dir * (rafale * 0.75 + ondule * 0.25) + float2(-dir.y, dir.x) * (frisson * 0.15);
            return float3(d.x, 0.0, d.y) * (_AmplitudeVent * poids);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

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
                float2 uv : TEXCOORD0;
                half3 lumiere : TEXCOORD1;
                half brouillard : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                posWS += DecalageVent(posWS);
                o.positionCS = TransformWorldToHClip(posWS);

                half3 n = normalize(TransformObjectToWorldNormal(v.normalOS));
                Light soleil = GetMainLight();
                half diffus = saturate((dot(n, soleil.direction) + _Enveloppe) / (1.0h + _Enveloppe));
                o.lumiere = soleil.color * (diffus * soleil.distanceAttenuation) + SampleSH(n);

                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.brouillard = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                c *= i.lumiere;
                c = MixFog(c, i.brouillard);
                return half4(c, 1.0h);
            }
            ENDHLSL
        }

        // Profondeur (texture de profondeur de la camera), avec le meme vent
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex VertProf
            #pragma fragment FragProf
            #pragma multi_compile_instancing

            struct AttributesProf
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VaryingsProf
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            VaryingsProf VertProf(AttributesProf v)
            {
                VaryingsProf o = (VaryingsProf)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                posWS += DecalageVent(posWS);
                o.positionCS = TransformWorldToHClip(posWS);
                return o;
            }

            half FragProf(VaryingsProf i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return i.positionCS.z;
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
