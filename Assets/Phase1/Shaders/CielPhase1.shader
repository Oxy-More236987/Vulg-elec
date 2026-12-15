// Ciel de la phase 1 : le ciel de jour de la scene (cubemap) qui suit l'heure simulee.
// Jour -> crepuscule (teinte chaude, lueur cote soleil) -> nuit (degrade bleu nuit + etoiles procedurales).
// Pilote par Phase1World (_Nuit, _Crepuscule, _Nuageux, _DirectionSoleil). Aucune texture en plus du ciel de jour :
// les etoiles sont calculees (une cellule par etoile possible sur chaque face du cube), leger pour le Quest 2.
Shader "VulgElec/Ciel Phase 1"
{
    Properties
    {
        [NoScaleOffset] _Tex ("Ciel de jour (cubemap)", Cube) = "grey" {}
        _Tint ("Teinte", Color) = (0.5, 0.5, 0.5, 0.5)
        [Gamma] _Exposure ("Exposition", Range(0, 8)) = 1.0
        _Rotation ("Rotation", Range(0, 360)) = 0

        _Nuit ("Nuit", Range(0, 1)) = 0
        _Crepuscule ("Crepuscule", Range(0, 1)) = 0
        _Nuageux ("Nuageux", Range(0, 1)) = 0
        _DirectionSoleil ("Direction du soleil", Vector) = (0, 1, 0, 0)

        _CouleurZenithNuit ("Nuit : zenith", Color) = (0.01, 0.015, 0.05, 1)
        _CouleurHorizonNuit ("Nuit : horizon", Color) = (0.04, 0.06, 0.14, 1)
        _CouleurCrepuscule ("Crepuscule", Color) = (1, 0.5, 0.22, 1)
        _CouleurNuages ("Nuages", Color) = (0.62, 0.65, 0.7, 1)
        _DensiteEtoiles ("Etoiles par face (cellules)", Range(10, 120)) = 70
        _EclatEtoiles ("Eclat des etoiles", Range(0, 3)) = 1.6
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #include "UnityCG.cginc"

            samplerCUBE _Tex;
            half4 _Tex_HDR;
            half4 _Tint;
            half _Exposure;
            float _Rotation;
            half _Nuit, _Crepuscule, _Nuageux;
            float4 _DirectionSoleil;
            half4 _CouleurZenithNuit, _CouleurHorizonNuit, _CouleurCrepuscule, _CouleurNuages;
            float _DensiteEtoiles;
            half _EclatEtoiles;

            struct appdata
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float3 direction : TEXCOORD0;   // direction du monde (soleil, degrade, etoiles)
                float3 directionCube : TEXCOORD1; // direction tournee pour le ciel de jour
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float3 TournerY(float3 v, float degres)
            {
                float a = degres * UNITY_PI / 180.0;
                float s, c;
                sincos(a, s, c);
                return float3(c * v.x - s * v.z, v.y, s * v.x + c * v.z);
            }

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.direction = v.vertex.xyz;
                o.directionCube = TournerY(v.vertex.xyz, _Rotation);
                return o;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            // Une etoile possible par cellule d'une grille posee sur chaque face du cube.
            half Etoiles(float3 d)
            {
                float3 a = abs(d);
                float2 uv;
                float face;
                if (a.x >= a.y && a.x >= a.z) { uv = d.yz / a.x; face = d.x > 0 ? 0 : 1; }
                else if (a.y >= a.z)          { uv = d.xz / a.y; face = d.y > 0 ? 2 : 3; }
                else                          { uv = d.xy / a.z; face = d.z > 0 ? 4 : 5; }
                float2 g = (uv * 0.5 + 0.5) * _DensiteEtoiles;
                float2 cellule = floor(g) + face * 517.0;
                float h = Hash(cellule);
                if (h > 0.22) return 0;                          // ~1 cellule sur 5 porte une etoile
                float2 centre = 0.25 + 0.5 * float2(Hash(cellule + 7.1), Hash(cellule + 3.7));
                float dist = length(frac(g) - centre);
                float aa = max(fwidth(dist), 1e-4);              // bord adouci : pas de scintillement en VR
                float rayon = lerp(0.035, 0.09, Hash(cellule + 1.3));
                half eclat = lerp(0.35, 1.0, Hash(cellule + 9.2));
                return (1 - smoothstep(rayon - aa, rayon + aa, dist)) * eclat;
            }

            half4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.direction);

                // Jour : le ciel d'origine de la scene, avec ses reglages.
                half3 jour = DecodeHDR(texCUBE(_Tex, i.directionCube), _Tex_HDR);
                jour *= _Tint.rgb * unity_ColorSpaceDouble.rgb * _Exposure;

                // Nuageux : ciel gris, plus uniforme.
                half l = dot(jour, half3(0.3, 0.59, 0.11));
                jour = lerp(jour, _CouleurNuages.rgb * (0.55 + 0.6 * l), _Nuageux * 0.8);

                // Crepuscule : teinte chaude, bande claire a l'horizon et lueur du cote du soleil.
                float versSoleil = saturate(dot(d, normalize(_DirectionSoleil.xyz)));
                float horizon = 1 - saturate(abs(d.y) * 2.5);
                half3 lueur = _CouleurCrepuscule.rgb * (pow(versSoleil, 6) * 1.1 + horizon * 0.6) * (1 - _Nuageux * 0.6);
                jour = lerp(jour, jour * _CouleurCrepuscule.rgb * 0.65 + lueur, _Crepuscule);

                // Nuit : degrade horizon -> zenith, etoiles au-dessus de l'horizon (cachees par les nuages).
                half3 nuit = lerp(_CouleurHorizonNuit.rgb, _CouleurZenithNuit.rgb, saturate(d.y * 1.6));
                nuit += Etoiles(d) * _EclatEtoiles * saturate(d.y * 5) * (1 - _Nuageux);

                return half4(lerp(jour, nuit, _Nuit), 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
