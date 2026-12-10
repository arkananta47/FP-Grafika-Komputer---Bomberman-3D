// Shader toon prosedural untuk obstacle (pohon, semak, batang, tanah). Tidak butuh UV / tekstur:
// pola dibuat dari Voronoi 3D di object space (gumpalan daun, serat kayu, bintik tanah),
// warna bergradasi gelap→terang menurut tinggi dunia, pencahayaan bertingkat (toon), rim light,
// kilau kartun opsional (buah), menerima & memberi bayangan, ikut diterangi cahaya tambahan (kilat ledakan).
Shader "Custom/ToonFoliage"
{
    Properties
    {
        [Header(Color)]
        _BaseColor ("Bottom Color", Color) = (0.1, 0.42, 0.2, 1)
        _TopColor ("Top Color", Color) = (0.3, 0.66, 0.24, 1)
        _GradientRange ("Gradient World Y (min, max)", Vector) = (0.1, 0.95, 0, 0)

        [Header(Pattern)]
        _PatternScale ("Pattern Scale", Float) = 12
        _PatternStretch ("Pattern Stretch (xyz)", Vector) = (1, 1, 1, 0)
        _EdgeWidth ("Edge Width", Range(0.01, 0.6)) = 0.07
        _EdgeDarken ("Edge Darken", Range(0, 1)) = 0.2
        _CellVariation ("Cell Brightness Variation", Range(0, 0.5)) = 0.15
        _CellHighlight ("Cell Center Highlight", Range(0, 1)) = 0.4

        [Header(Toon Lighting)]
        _ShadowTint ("Shadow Tint", Color) = (0.42, 0.5, 0.68, 1)
        _ShadeThreshold ("Shade Threshold", Range(0, 1)) = 0.5
        _ShadeSoftness ("Shade Softness", Range(0.001, 0.5)) = 0.06
        _AmbientStrength ("Ambient Strength", Range(0, 2)) = 0.55

        [Header(Rim and Specular)]
        _RimColor ("Rim Color", Color) = (1, 1, 0.85, 1)
        _RimPower ("Rim Power", Range(0.5, 8)) = 3
        _RimStrength ("Rim Strength", Range(0, 1)) = 0.3
        _SpecStrength ("Toon Specular Strength", Range(0, 1)) = 0
        _SpecSize ("Toon Specular Size", Range(0.001, 0.3)) = 0.06
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _TopColor;
            float4 _GradientRange;
            float _PatternScale;
            float4 _PatternStretch;
            half _EdgeWidth;
            half _EdgeDarken;
            half _CellVariation;
            half _CellHighlight;
            half4 _ShadowTint;
            half _ShadeThreshold;
            half _ShadeSoftness;
            half _AmbientStrength;
            half4 _RimColor;
            half _RimPower;
            half _RimStrength;
            half _SpecStrength;
            half _SpecSize;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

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
                float3 positionOS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float fogFactor : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float3 Hash33(float3 p)
            {
                p = float3(dot(p, float3(127.1, 311.7, 74.7)), dot(p, float3(269.5, 183.3, 246.1)), dot(p, float3(113.5, 271.9, 124.6)));
                return frac(sin(p) * 43758.5453);
            }

            // Voronoi 3D: F1 (jarak ke titik terdekat), F2 - F1 (lebar ke tepi sel), dan acak per sel.
            void Voronoi(float3 p, out float f1, out float edge, out float cellRand)
            {
                float3 cell = floor(p);
                float3 f = frac(p);
                f1 = 8; float f2 = 8; cellRand = 0;
                [unroll] for (int z = -1; z <= 1; z++)
                [unroll] for (int y = -1; y <= 1; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    float3 o = float3(x, y, z);
                    float3 h = Hash33(cell + o);
                    float d = length(o + h - f);
                    if (d < f1) { f2 = f1; f1 = d; cellRand = h.x; }
                    else if (d < f2) { f2 = d; }
                }
                edge = f2 - f1;
            }

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.positionOS = input.positionOS.xyz;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            half Toon(half ndl)
            {
                return smoothstep(_ShadeThreshold - _ShadeSoftness, _ShadeThreshold + _ShadeSoftness, ndl);
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 n = normalize(i.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);

                // ---- Albedo: gradasi tinggi + pola Voronoi.
                half h = smoothstep(_GradientRange.x, _GradientRange.y, i.positionWS.y);
                half3 albedo = lerp(_BaseColor.rgb, _TopColor.rgb, h);

                float f1, edge, cellRand;
                Voronoi(i.positionOS * _PatternScale * _PatternStretch.xyz, f1, edge, cellRand);
                half edgeMask = 1 - smoothstep(0, _EdgeWidth, edge);
                half pattern = 1 + (cellRand - 0.5) * 2 * _CellVariation;
                pattern += (1 - saturate(f1 * 1.4)) * _CellHighlight;
                pattern *= 1 - edgeMask * _EdgeDarken;
                albedo *= pattern;

                // ---- Cahaya utama (toon 2 tingkat) + bayangan.
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half ndl = dot(n, mainLight.direction) * 0.5 + 0.5;
                half lit = Toon(ndl * mainLight.shadowAttenuation);
                half3 shade = lerp(_ShadowTint.rgb, 1, lit);
                half3 color = albedo * mainLight.color * shade;
                color += albedo * SampleSH(n) * _AmbientStrength;

                // Kilau kartun (bulatan tegas) untuk buah dsb.
                float3 hv = normalize(mainLight.direction + v);
                half spec = smoothstep(1 - _SpecSize, 1 - _SpecSize * 0.6, saturate(dot(n, hv)));
                color += mainLight.color * spec * _SpecStrength * lit;

                // ---- Cahaya tambahan (mis. kilat ledakan), juga dibuat bertingkat.
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light l = GetAdditionalLight(lightIndex, i.positionWS, half4(1, 1, 1, 1));
                    half a = l.distanceAttenuation * l.shadowAttenuation;
                    half d = smoothstep(0.0, 0.25, dot(n, l.direction));
                    color += albedo * l.color * a * d;
                LIGHT_LOOP_END
                #endif

                // ---- Rim light di sisi yang terkena cahaya.
                half rim = pow(1 - saturate(dot(n, v)), _RimPower);
                color += _RimColor.rgb * rim * _RimStrength * (0.35 + 0.65 * lit);

                color = MixFog(color, i.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDir = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDir = _LightDirection;
                #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDir));
                #if UNITY_REVERSED_Z
                    cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = cs;
                return o;
            }

            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return o;
            }

            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target { return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
