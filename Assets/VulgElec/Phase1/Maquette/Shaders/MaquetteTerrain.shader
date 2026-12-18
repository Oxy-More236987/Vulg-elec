Shader "Maquette/Terrain"
{
    Properties
    {
        [NoScaleOffset] _Splat ("Splat map (R herbe, G roche, B gravier, A terre)", 2D) = "red" {}
        [NoScaleOffset] _Grass ("Herbe", 2D) = "white" {}
        [NoScaleOffset] _GrassN ("Herbe normal", 2D) = "bump" {}
        [NoScaleOffset] _Rock ("Roche", 2D) = "white" {}
        [NoScaleOffset] _RockN ("Roche normal", 2D) = "bump" {}
        [NoScaleOffset] _Gravel ("Gravier", 2D) = "white" {}
        [NoScaleOffset] _GravelN ("Gravier normal", 2D) = "bump" {}
        [NoScaleOffset] _Dirt ("Terre", 2D) = "white" {}
        [NoScaleOffset] _DirtN ("Terre normal", 2D) = "bump" {}
        [NoScaleOffset] _Snow ("Neige", 2D) = "white" {}
        [NoScaleOffset] _SnowN ("Neige normal", 2D) = "bump" {}

        _Tiling ("Tuiles par metre : herbe, roche, gravier, terre", Vector) = (5, 3, 6, 5)
        _SnowTiling ("Tuiles par metre : neige", Float) = 5
        _NormalStrength ("Force des normal maps", Range(0, 2)) = 1
        _SnowMin ("Neige : seuil min (vertex color R)", Range(0, 1)) = 0.2
        _SnowMax ("Neige : seuil max", Range(0, 1)) = 0.8
        _AOStrength ("Force AO (vertex color G)", Range(0, 1)) = 1
        _WetDarken ("Assombrissement humide (vertex color B)", Range(0.3, 1)) = 0.65
        [Toggle(_USE_NORMALS)] _UseNormals ("Utiliser les normal maps", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_Splat);  SAMPLER(sampler_Splat);
        TEXTURE2D(_Grass);  SAMPLER(sampler_Grass);
        TEXTURE2D(_GrassN);
        TEXTURE2D(_Rock);   TEXTURE2D(_RockN);
        TEXTURE2D(_Gravel); TEXTURE2D(_GravelN);
        TEXTURE2D(_Dirt);   TEXTURE2D(_DirtN);
        TEXTURE2D(_Snow);   TEXTURE2D(_SnowN);

        CBUFFER_START(UnityPerMaterial)
            float4 _Tiling;
            float _SnowTiling;
            float _NormalStrength;
            float _SnowMin;
            float _SnowMax;
            float _AOStrength;
            float _WetDarken;
            float _UseNormals;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma shader_feature_local_fragment _USE_NORMALS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 posOS : POSITION;
                float3 nOS : NORMAL;
                float2 uv : TEXCOORD0;
                float4 col : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 posCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 nOS : TEXCOORD1;
                float2 posXZ : TEXCOORD2;
                float4 col : TEXCOORD3;
                half fogF : TEXCOORD4;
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
                OUT.posCS = vp.positionCS;
                OUT.uv = IN.uv;
                OUT.nOS = IN.nOS;
                OUT.posXZ = IN.posOS.xz;
                OUT.col = IN.col;
                OUT.fogF = ComputeFogFactor(vp.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                half4 s = SAMPLE_TEXTURE2D(_Splat, sampler_Splat, IN.uv);
                s /= max(dot(s, half4(1, 1, 1, 1)), 0.0001h);

                float2 uvG = IN.posXZ * _Tiling.x;
                float2 uvR = IN.posXZ * _Tiling.y;
                float2 uvV = IN.posXZ * _Tiling.z;
                float2 uvD = IN.posXZ * _Tiling.w;
                float2 uvS = IN.posXZ * _SnowTiling;

                half3 alb = SAMPLE_TEXTURE2D(_Grass, sampler_Grass, uvG).rgb * s.r
                          + SAMPLE_TEXTURE2D(_Rock, sampler_Grass, uvR).rgb * s.g
                          + SAMPLE_TEXTURE2D(_Gravel, sampler_Grass, uvV).rgb * s.b
                          + SAMPLE_TEXTURE2D(_Dirt, sampler_Grass, uvD).rgb * s.a;

                half2 tn = half2(0, 0);
                #if defined(_USE_NORMALS)
                tn = UnpackNormalScale(SAMPLE_TEXTURE2D(_GrassN, sampler_Grass, uvG), _NormalStrength).xy * s.r
                   + UnpackNormalScale(SAMPLE_TEXTURE2D(_RockN, sampler_Grass, uvR), _NormalStrength).xy * s.g
                   + UnpackNormalScale(SAMPLE_TEXTURE2D(_GravelN, sampler_Grass, uvV), _NormalStrength).xy * s.b
                   + UnpackNormalScale(SAMPLE_TEXTURE2D(_DirtN, sampler_Grass, uvD), _NormalStrength).xy * s.a;
                #endif

                half snow = smoothstep(_SnowMin, _SnowMax, IN.col.r);
                if (snow > 0.002h)
                {
                    half3 sa = SAMPLE_TEXTURE2D(_Snow, sampler_Grass, uvS).rgb;
                    alb = lerp(alb, sa, snow);
                    #if defined(_USE_NORMALS)
                    half2 sn = UnpackNormalScale(SAMPLE_TEXTURE2D(_SnowN, sampler_Grass, uvS), _NormalStrength).xy;
                    tn = lerp(tn, sn, snow);
                    #endif
                }

                alb *= lerp(1.0h, _WetDarken, IN.col.b * (1.0h - snow));

                // Projection planaire vue du dessus : melange "whiteout" des normales, en espace objet.
                float3 N = normalize(IN.nOS);
                float tz = sqrt(saturate(1.0 - dot(tn, tn)));
                float3 nOS = normalize(float3(tn.x + N.x, N.y * tz, tn.y + N.z));
                half3 nWS = TransformObjectToWorldNormal(nOS);

                Light l = GetMainLight();
                half ndl = saturate(dot(nWS, l.direction));
                half3 amb = SampleSH(nWS);
                half ao = lerp(1.0h, IN.col.g, _AOStrength);

                half3 c = alb * (l.color * ndl * lerp(1.0h, ao, 0.5h) + amb * ao);
                c = MixFog(c, IN.fogF);
                return half4(c, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vertD
            #pragma fragment fragD
            #pragma multi_compile_instancing

            struct AttributesD
            {
                float4 posOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct VaryingsD
            {
                float4 posCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            VaryingsD vertD(AttributesD IN)
            {
                VaryingsD OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.posCS = TransformObjectToHClip(IN.posOS.xyz);
                return OUT;
            }
            half fragD(VaryingsD IN) : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
