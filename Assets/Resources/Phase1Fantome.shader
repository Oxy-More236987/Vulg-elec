// Fantome de pose (phase 1) : un seul shader non eclaire, trois usages selon les reglages du materiau.
//  - remplissage : voile tres leger qui ecrit la profondeur (masque l'interieur du contour) ;
//  - contour     : coque inversee (faces arriere gonflees le long des normales), seule la silhouette depasse ;
//  - onde        : anneau du LineRenderer joue a la pose (couleur de sommet).
// Charge par Resources.Load("Phase1Fantome") : aucune reference a assigner dans les scenes.
Shader "VulgElec/Phase1/Fantome"
{
    Properties
    {
        _BaseColor ("Couleur", Color) = (1, 1, 1, 1)
        _Epaisseur ("Epaisseur du contour (m)", Float) = 0
        _CouleurSommet ("Utiliser la couleur des sommets", Range(0, 1)) = 0        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
        [Enum(Off, 0, On, 1)] _ZWrite ("ZWrite", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+1" "IgnoreProjector"="True" }

        Pass
        {
            Name "Fantome"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite [_ZWrite]
            ZTest LEqual
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _Epaisseur;
                half _CouleurSommet;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                // Gonflement en metres dans le monde : meme epaisseur quelle que soit l'echelle du modele.
                float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(v.normalOS);
                positionWS += normalWS * _Epaisseur;
                o.positionCS = TransformWorldToHClip(positionWS);
                o.color = lerp(half4(1, 1, 1, 1), v.color, _CouleurSommet);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return _BaseColor * i.color;
            }
            ENDHLSL
        }
    }
}
