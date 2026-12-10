// Air kartun prosedural (URP, unlit). Tanpa tekstur: semua pola dihitung dari posisi dunia + waktu.
// - Warna bertingkat (toon) dari dangkal di tepi arena ke dalam menjauhi arena.
// - Riak: Voronoi yang titik-titiknya bergerak, diberi distorsi noise, lalu di-threshold jadi garis/bercak putih.
// - Busa: pita putih yang berdenyut di tepi arena + cincin busa yang bergerak menjauh dari arena.
// - Sisi badan air (muka tegak): gradasi dangkal→dalam dengan garis busa bergelombang di atasnya.
//   Dipakai pada mesh kubus; posisi vertikal dibaca dari object space (-0.5 bawah .. 0.5 atas).
// Tepi arena diberikan lewat _ArenaRect (x, z pusat; setengah lebar, setengah panjang) oleh ArenaGenerator.
Shader "Custom/ToonWater"
{
    Properties
    {
        [Header(Colors)]
        _ShallowColor ("Shallow Color", Color) = (0.30, 0.80, 0.95, 1)
        _DeepColor ("Deep Color", Color) = (0.10, 0.45, 0.80, 1)
        _RippleColor ("Ripple Color", Color) = (0.75, 0.95, 1.0, 0.8)
        _FoamColor ("Foam Color", Color) = (1, 1, 1, 1)
        _DepthDistance ("Depth Distance", Float) = 6
        _ColorBands ("Color Bands", Range(1, 6)) = 3

        [Header(Ripples)]
        _RippleScale ("Ripple Scale", Float) = 0.9
        _RippleSpeed ("Ripple Cell Speed", Float) = 0.8
        _RippleThreshold ("Ripple Threshold", Range(0, 1)) = 0.72
        _FlowDirection ("Flow Direction (xz)", Vector) = (0.25, 0.15, 0, 0)
        _DistortScale ("Distort Scale", Float) = 0.6
        _DistortStrength ("Distort Strength", Float) = 0.6

        [Header(Foam)]
        _FoamWidth ("Edge Foam Width", Float) = 0.35
        _FoamPulseSpeed ("Edge Foam Pulse Speed", Float) = 1.6
        _RingSpacing ("Foam Ring Spacing", Float) = 1.4
        _RingSpeed ("Foam Ring Speed", Float) = 0.35
        _RingThickness ("Foam Ring Thickness", Range(0.01, 0.5)) = 0.12
        _RingFadeDistance ("Foam Ring Fade Distance", Float) = 3

        [Header(Sides)]
        _SideRim ("Side Foam Rim (fraction of height)", Range(0, 0.5)) = 0.14
        _SideDarken ("Side Bottom Darken", Range(0, 1)) = 0.35

        [HideInInspector] _ArenaRect ("Arena Rect", Vector) = (0, 0, 6.5, 5.5)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _ShallowColor;
            half4 _DeepColor;
            half4 _RippleColor;
            half4 _FoamColor;
            float _DepthDistance;
            float _ColorBands;
            float _RippleScale;
            float _RippleSpeed;
            float _RippleThreshold;
            float4 _FlowDirection;
            float _DistortScale;
            float _DistortStrength;
            float _FoamWidth;
            float _FoamPulseSpeed;
            float _RingSpacing;
            float _RingSpeed;
            float _RingThickness;
            float _RingFadeDistance;
            float _SideRim;
            float _SideDarken;
            float4 _ArenaRect;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float fogFactor : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float sideV : TEXCOORD3; // 0 = atas badan air, 1 = bawah
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.sideV = 0.5 - v.positionOS.y;
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float Hash12(float2 p)
            {
                return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453);
            }

            float2 Hash22(float2 p)
            {
                p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
                return frac(sin(p) * 43758.5453);
            }

            // Value noise halus 0..1.
            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash12(i);
                float b = Hash12(i + float2(1, 0));
                float c = Hash12(i + float2(0, 1));
                float d = Hash12(i + float2(1, 1));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            // Jarak ke titik sel Voronoi terdekat (F1); titik sel berputar pelan → pola bergerak tanpa sambungan.
            float Voronoi(float2 p, float t)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float minDist = 8.0;
                [unroll] for (int y = -1; y <= 1; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    float2 g = float2(x, y);
                    float2 o = Hash22(i + g);
                    o = 0.5 + 0.5 * sin(t + 6.2831 * o);
                    float2 r = g + o - f;
                    minDist = min(minDist, dot(r, r));
                }
                return sqrt(minDist);
            }

            // Step dengan anti-aliasing selebar 1 piksel.
            float AAStep(float edge, float value)
            {
                float w = max(fwidth(value), 1e-4);
                return smoothstep(edge - w, edge + w, value);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.positionWS.xz;
                float t = _Time.y;

                // Sisi tegak badan air.
                if (abs(normalize(i.normalWS).y) < 0.5)
                {
                    float along = i.positionWS.x + i.positionWS.z;
                    float rim = _SideRim * (1.0 + 0.25 * sin(along * 4.0 + t * 2.0));
                    half3 side = lerp(_ShallowColor.rgb, _DeepColor.rgb, AAStep(0.45, i.sideV));
                    side *= 1.0 - _SideDarken * AAStep(0.8, i.sideV);
                    side = lerp(side, _FoamColor.rgb, (1.0 - AAStep(rim, i.sideV)) * _FoamColor.a);
                    return half4(MixFog(side, i.fogFactor), 1);
                }

                // Jarak bertanda ke persegi arena; di luar arena >= 0.
                float2 q = abs(p - _ArenaRect.xy) - _ArenaRect.zw;
                float d = max(length(max(q, 0.0)) + min(max(q.x, q.y), 0.0), 0.0);

                // Warna dasar bertingkat: dangkal dekat arena, dalam menjauh.
                float depthT = saturate(d / max(_DepthDistance, 1e-3));
                float bands = max(_ColorBands, 1.0);
                depthT = min(floor(depthT * bands) / max(bands - 1.0, 1.0), 1.0);
                half3 col = lerp(_ShallowColor.rgb, _DeepColor.rgb, depthT);

                // Riak: Voronoi bergerak + distorsi noise.
                float2 flow = _FlowDirection.xy * t;
                float2 distort = float2(ValueNoise(p * _DistortScale + t * 0.3),
                                        ValueNoise(p * _DistortScale + 17.3 - t * 0.3)) - 0.5;
                float v = Voronoi((p + distort * _DistortStrength + flow) * _RippleScale, t * _RippleSpeed);
                float ripple = AAStep(_RippleThreshold, v);
                col = lerp(col, _RippleColor.rgb, ripple * _RippleColor.a);

                // Busa tepi: pita yang berdenyut, tepinya digerigi noise.
                float n = ValueNoise(p * 1.7 + t * 0.4);
                float edge = _FoamWidth * (0.8 + 0.2 * sin(t * _FoamPulseSpeed)) + (n - 0.5) * 0.15;
                float foam = 1.0 - AAStep(edge, d);

                // Cincin busa yang bergerak menjauh dari arena, makin jauh makin tipis lalu hilang.
                float phase = frac(d / max(_RingSpacing, 1e-3) - t * _RingSpeed);
                float fade = saturate(1.0 - d / max(_RingFadeDistance, 1e-3));
                float ring = AAStep(1.0 - _RingThickness * fade, phase) * (1.0 - AAStep(0.999, phase));
                ring *= fade * AAStep(0.35, ValueNoise(p * 2.0 + t * 0.2));

                col = lerp(col, _FoamColor.rgb, saturate(foam + ring) * _FoamColor.a);
                col = MixFog(col, i.fogFactor);
                return half4(col, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            float4 vert(float4 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS.xyz);
            }

            half frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
