// Shader cincin glow prosedural pada quad (URP, Additive) untuk aura lantai power-up dan efek serap karakter.
Shader "Custom/PowerUpRingGlow"
{
    Properties
    {
        [HDR] _GlowColor ("Glow Color", Color) = (0.2, 0.85, 1.0, 1.0)
        _RingRadius ("Ring Radius", Range(0.05, 0.48)) = 0.36
        _RingWidth ("Ring Width", Range(0.01, 0.25)) = 0.065
        _InnerGlow ("Center Soft Glow", Range(0, 1)) = 0.22
        _Intensity ("Intensity", Float) = 1.25
        _PulseSpeed ("Pulse Speed", Float) = 3.5
        _SpinSpeed ("Pattern Spin Speed", Float) = 2.4
        _AlphaScale ("Alpha Scale", Range(0, 2)) = 1.0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }

        Pass
        {
            Name "RingGlow"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha One

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _GlowColor;
                float _RingRadius;
                float _RingWidth;
                float _InnerGlow;
                float _Intensity;
                float _PulseSpeed;
                float _SpinSpeed;
                float _AlphaScale;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = input.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.uv - 0.5;
                float r = length(p);
                float angle = atan2(p.y, p.x);

                float pulse = 0.85 + 0.15 * sin(_Time.y * _PulseSpeed);
                float dist = (r - _RingRadius) / max(_RingWidth, 0.005);
                float ring = exp(-dist * dist * 2.8);
                float shimmer = 0.82 + 0.18 * sin(angle * 4.0 + _Time.y * _SpinSpeed);

                float center = pow(saturate(1.0 - r * 2.1), 2.2) * _InnerGlow;
                float fadeEdge = 1.0 - smoothstep(0.42, 0.5, r);

                half alpha = saturate((ring * shimmer + center) * fadeEdge * _Intensity * pulse * _AlphaScale * _GlowColor.a);
                return half4(_GlowColor.rgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
