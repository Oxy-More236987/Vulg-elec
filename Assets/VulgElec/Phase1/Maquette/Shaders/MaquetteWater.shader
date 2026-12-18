Shader "Maquette/Water"
{
    Properties
    {
        [NoScaleOffset] _WaterTex ("Eau (couleur)", 2D) = "white" {}
        [NoScaleOffset] _WaterN ("Eau (normal)", 2D) = "bump" {}
        _ShallowColor ("Riviere : couleur bords", Color) = (0.25, 0.55, 0.62, 1)
        _DeepColor ("Riviere : couleur centre", Color) = (0.08, 0.28, 0.45, 1)
        _SkyColor ("Reflet ciel (rasant)", Color) = (0.7, 0.85, 0.95, 1)
        _TexStrength ("Influence de la texture couleur", Range(0, 1)) = 0.5
        _Opacity ("Opacite", Range(0, 1)) = 0.8
        _FlowSpeed ("Riviere : vitesse du courant", Float) = 0.3
        _TileAcross ("Riviere : repetitions dans la largeur", Float) = 1
        _TileAlong ("Riviere : repetitions par unite de longueur", Float) = 8
        _NormalStrength ("Riviere : force des vaguelettes", Range(0, 2)) = 0.7
        [Toggle] _FlipY ("Inverser le vert de la normal (DirectX)", Float) = 0
        _SpecPower ("Brillance (nettete)", Range(8, 256)) = 80
        _SpecIntensity ("Brillance (intensite)", Range(0, 2)) = 0.6
        _FresnelPower ("Puissance reflet rasant", Range(1, 8)) = 3

        _FoamColor ("Courant : couleur de l'ecume", Color) = (0.92, 0.97, 1, 1)
        _FoamFlat ("Courant : ecume en plaine", Range(0, 1)) = 0.25
        _FoamSlope ("Courant : ecume dans la descente", Range(0, 1)) = 0.9
        _FoamSpeed ("Courant : vitesse de l'ecume (x vitesse du courant)", Float) = 2.5
        _SlopeNarrow ("Descente : largeur du filet d'eau (1 = inchangee)", Range(0.2, 1)) = 0.55

        _LakeColor ("Lac : couleur", Color) = (0.07, 0.25, 0.40, 1)
        _LakeNormalStrength ("Lac : force des vaguelettes", Range(0, 1)) = 0.08
        _LakeTile ("Lac : taille des vaguelettes (repetitions par m)", Float) = 8
        _LakeDrift ("Lac : derive tres lente", Float) = 0.01
        _LakeSpecPower ("Lac : brillance (nettete)", Range(8, 512)) = 200
        _LakeSkyMix ("Lac : reflet du ciel", Range(0, 1)) = 0.6

        // Niveau cote amont du barrage : pilote par le composant NiveauRiviere (0 = aucun effet).
        [HideInInspector] _Debit ("Débit turbiné", Range(0, 1)) = 0
        [HideInInspector] _DrainAmount ("Vidange (0 plein, 1 vide)", Range(0, 1)) = 0
        [HideInInspector] _DrainDepth ("Vidange : baisse a vide (m)", Float) = 0
        [HideInInspector] _DrainFade ("Vidange : transparence a vide", Range(0, 1)) = 0
        [HideInInspector] _DrainNarrow ("Vidange : retrecissement a vide", Range(0, 1)) = 0
        [HideInInspector] _DrainSoftness ("Vidange : largeur de transition (m)", Float) = 0.03
        [HideInInspector] _DrainOrigin ("Vidange : point du barrage (monde, xz)", Vector) = (0, 0, 0, 0)
        [HideInInspector] _DrainDir ("Vidange : direction amont (monde, xz)", Vector) = (0, 0, 1, 0)
        [HideInInspector] _DrainLake ("Vidange : lac (centre x z monde, rayon ; rayon 0 = pas de retrecissement)", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" }

        Pass
        {
            Name "Water"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_WaterTex);  SAMPLER(sampler_WaterTex);
            TEXTURE2D(_WaterN);

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _SkyColor;
                half _TexStrength;
                half _Opacity;
                float _FlowSpeed;
                float _TileAcross;
                float _TileAlong;
                half _NormalStrength;
                half _FlipY;
                half _SpecPower;
                half _SpecIntensity;
                half _FresnelPower;
                half4 _FoamColor;
                half _FoamFlat;
                half _FoamSlope;
                float _FoamSpeed;
                half _SlopeNarrow;
                half4 _LakeColor;
                half _LakeNormalStrength;
                float _LakeTile;
                float _LakeDrift;
                half _LakeSpecPower;
                half _LakeSkyMix;
                half _Debit;
                half _DrainAmount;
                float _DrainDepth;
                half _DrainFade;
                half _DrainNarrow;
                float _DrainSoftness;
                float4 _DrainOrigin;
                float4 _DrainDir;
                float4 _DrainLake;
            CBUFFER_END

            struct Attributes
            {
                float4 posOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float4 col : COLOR;      // R = 1 dans le lac, 0 dans la riviere
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 posCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 posWS : TEXCOORD1;
                float2 posXZ : TEXCOORD2;
                half lake : TEXCOORD3;
                half fogF : TEXCOORD4;
                half drain : TEXCOORD5;   // part de vidange appliquee a ce point (0 en aval, _DrainAmount en amont)
                half3 normalWS : TEXCOORD6; // normale reelle de la surface (pente de la descente)
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                VertexPositionInputs vp = GetVertexPositionInputs(IN.posOS.xyz);
                // Vidange : l'eau baisse du cote amont du barrage, avec une transition douce autour du barrage.
                float cote = dot(vp.positionWS.xz - _DrainOrigin.xz, _DrainDir.xz);
                half drain = _DrainAmount * smoothstep(-_DrainSoftness, _DrainSoftness, cote);
                vp.positionWS.y -= _DrainDepth * drain;
                OUT.drain = drain;
                OUT.posCS = TransformWorldToHClip(vp.positionWS);
                OUT.posWS = vp.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = IN.uv;
                OUT.posXZ = IN.posOS.xz;
                OUT.lake = saturate(IN.col.r);
                OUT.fogF = ComputeFogFactor(OUT.posCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                half lake = IN.lake;
                float t = _Time.y * _FlowSpeed;
                float edge = abs(IN.uv.x - 0.5) * 2.0;   // 0 au centre, 1 sur la berge (riviere)

                half2 n = half2(0, 0);
                half3 tex = half3(1, 1, 1);
                half ecume = 0.0h;

                // Pente reelle de la surface : 0 en plaine et sur le lac, 1 dans la descente de la montagne.
                half3 nS = normalize(IN.normalWS);
                half pente = smoothstep(0.02h, 0.2h, 1.0h - nS.y) * (1.0h - lake);

                // Riviere : deux couches qui defilent dans le sens du courant.
                if (lake < 0.999h)
                {
                    float2 uv1 = float2(IN.uv.x * _TileAcross, IN.uv.y * _TileAlong - t);
                    float2 uv2 = float2(IN.uv.x * _TileAcross * 1.7 + 0.37, IN.uv.y * _TileAlong * 1.3 - t * 1.4);
                    half2 n1 = UnpackNormalScale(SAMPLE_TEXTURE2D(_WaterN, sampler_WaterTex, uv1), 1.0h).xy;
                    half2 n2 = UnpackNormalScale(SAMPLE_TEXTURE2D(_WaterN, sampler_WaterTex, uv2), 1.0h).xy;
                    n = (n1 + n2) * 0.5h * _NormalStrength * (1.0h + pente); // eau plus agitee dans la descente
                    tex = SAMPLE_TEXTURE2D(_WaterTex, sampler_WaterTex, uv1).rgb;

                    // Ecume : trainees etirees dans le sens du courant, qui filent plus vite que l'eau.
                    // Une couche a part (pas une vitesse variable par endroit, qui deformerait la texture avec le temps).
                    float2 uvE = float2(IN.uv.x * _TileAcross * 2.3 + 0.11, IN.uv.y * _TileAlong * 0.35 - t * _FoamSpeed);
                    half lum = dot(SAMPLE_TEXTURE2D(_WaterTex, sampler_WaterTex, uvE).rgb, half3(0.3h, 0.59h, 0.11h));
                    ecume = smoothstep(0.35h, 0.6h, lum) * lerp(_FoamFlat, _FoamSlope, pente) * (1.0h - lake);
                }
                // Lac : projection vue du dessus, vaguelettes tres faibles, derive quasi imperceptible.
                if (lake > 0.001h)
                {
                    float2 l1 = IN.posXZ * _LakeTile + float2(_Time.y * _LakeDrift, _Time.y * _LakeDrift * 0.7);
                    float2 l2 = IN.posXZ * _LakeTile * 0.63 - float2(_Time.y * _LakeDrift * 0.6, 0.31);
                    half2 ln = (UnpackNormalScale(SAMPLE_TEXTURE2D(_WaterN, sampler_WaterTex, l1), 1.0h).xy
                              + UnpackNormalScale(SAMPLE_TEXTURE2D(_WaterN, sampler_WaterTex, l2), 1.0h).xy) * 0.5h * _LakeNormalStrength;
                    n = lerp(n, ln, lake);
                }

                n.y *= lerp(1.0h, -1.0h, _FlipY);
                // Vaguelettes autour de la vraie normale (identique a l'ancien calcul sur une eau horizontale :
                // tangente x, bitangente z). Sur la pente, reflets et reflet du ciel suivent enfin la surface.
                half3 tg = cross(nS, half3(0.0h, 0.0h, 1.0h));
                tg = dot(tg, tg) > 1e-4h ? normalize(tg) : half3(1.0h, 0.0h, 0.0h);
                half3 bt = cross(tg, nS);
                half3 nW = normalize(nS + tg * n.x + bt * n.y);

                half3 base = lerp(_DeepColor.rgb, _ShallowColor.rgb, smoothstep(0.0, 1.0, edge));
                half3 col = base * lerp(1.0h, tex * 1.6h, _TexStrength);
                col = lerp(col, _LakeColor.rgb, lake);

                half3 v = GetWorldSpaceNormalizeViewDir(IN.posWS);
                Light l = GetMainLight();
                half3 h = normalize(l.direction + v);
                half specPow = lerp(_SpecPower, _LakeSpecPower, lake);
                half spec = pow(saturate(dot(nW, h)), specPow) * _SpecIntensity;
                col += spec * l.color;

                half fres = pow(1.0h - saturate(dot(nW, v)), _FresnelPower);
                col = lerp(col, _SkyColor.rgb, fres * lerp(0.5h, _LakeSkyMix, lake));
                // La réserve pâlit en amont. L'écume suit le turbinage sans accélérer le temps du shader.
                col = lerp(col, _ShallowColor.rgb, 0.55h * IN.drain);
                ecume = saturate(ecume * (0.32h + 1.6h * _Debit));
                col = lerp(col, _FoamColor.rgb * (0.6h + 0.4h * l.color), ecume);

                col = MixFog(col, IN.fogF);
                // Vidange : la riviere se resserre vers son centre (les berges se decouvrent).
                // Descente : filet d'eau plus etroit que la nappe du maillage.
                half largeur = (1.0h - _DrainNarrow * IN.drain) * lerp(1.0h, _SlopeNarrow, pente);
                half a = _Opacity * (1.0h - smoothstep(0.75h * largeur, largeur, edge * (1.0h - lake)));
                a = saturate(a * (1.0h + ecume * 0.6h)); // l'ecume est plus opaque que l'eau
                // Vidange du lac : il se resserre vers son centre, la rive se decouvre (rayon 0 = desactive).
                if (_DrainLake.z > 0.0)
                {
                    float rayon = _DrainLake.z * (1.15 - _DrainNarrow * IN.drain);
                    half aLac = 1.0h - smoothstep(rayon - 0.15 * _DrainLake.z, rayon, distance(IN.posWS.xz, _DrainLake.xy));
                    a *= lerp(1.0h, aLac, lake);
                }
                a *= 1.0h - _DrainFade * IN.drain;   // eau plus fine (le fond apparait) quand la reserve baisse
                return half4(col, a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
