// Shader glow pinggiran untuk power-up dan efek serap karakter (URP, Additive).
// Pass 1 (OuterHalo): cangkang backface yang memuai sedikit keluar untuk membuat aura glow lembut di tepi siluet.
// Pass 2 (InnerRim): sorotan Fresnel di pinggiran permukaan model 3D agar tepi objek ikut menyala.
Shader "Custom/PowerUpEdgeGlow"
{
    Properties
    {
        [HDR] _GlowColor ("Glow Color", Color) = (0.2, 0.85, 1.0, 1.0)
        _Expand ("Outer Halo Expand (World)", Float) = 0.022
        _UseNormalExtrude ("Extrude Mode (0=Radial, 1=Normal)", Range(0, 1)) = 0.0
        _MeshCenter ("Local Mesh Center", Vector) = (0, 0, 0, 0)
        _HaloIntensity ("Outer Halo Intensity", Float) = 0.42
        _HaloSoftness ("Outer Halo Softness", Range(0.5, 8)) = 3.2
        _RimIntensity ("Inner Rim Intensity", Float) = 0.4
        _RimPower ("Inner Rim Power", Range(0.5, 12)) = 5.0
        _PulseSpeed ("Pulse Speed", Float) = 3.5
        _PulseAmount ("Pulse Amount", Range(0, 0.8)) = 0.14
        _AlphaScale ("Global Alpha Scale", Range(0, 2)) = 1.0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _GlowColor;
            float _Expand;
            float _UseNormalExtrude;
            float4 _MeshCenter;
            float _HaloIntensity;
            float _HaloSoftness;
            float _RimIntensity;
            float _RimPower;
            float _PulseSpeed;
            float _PulseAmount;
            float _AlphaScale;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
        };
        ENDHLSL

        Pass
        {
            Name "OuterHalo"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha One

            HLSLPROGRAM
            #pragma vertex vertHalo
            #pragma fragment fragHalo

            Varyings vertHalo(Attributes input)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 centerWS = TransformObjectToWorld(_MeshCenter.xyz);
                float3 radialWS = posWS - centerWS;
                float radialLen = length(radialWS);
                float3 radialDir = radialLen > 1e-5 ? (radialWS / radialLen) : float3(0.0, 1.0, 0.0);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

                float3 extrudeDir = lerp(radialDir, normalWS, _UseNormalExtrude);
                float dirLen = length(extrudeDir);
                extrudeDir = dirLen > 1e-5 ? (extrudeDir / dirLen) : normalWS;

                float pulse = 1.0 + sin(_Time.y * _PulseSpeed) * _PulseAmount;
                posWS += extrudeDir * (_Expand * pulse);

                o.positionWS = posWS;
                o.normalWS = normalWS;
                o.positionCS = TransformWorldToHClip(posWS);
                return o;
            }

            half4 fragHalo(Varyings i) : SV_Target
            {
                clip(_AlphaScale - 0.0005);
                if (_Expand <= 0.0001 || _HaloIntensity <= 0.0001)
                    return half4(0, 0, 0, 0);

                float3 n = normalize(i.normalWS);
                float3 v = normalize(_WorldSpaceCameraPos.xyz - i.positionWS);
                half facing = saturate(abs(dot(n, v)));
                float pulse = 1.0 + sin(_Time.y * _PulseSpeed) * (_PulseAmount * 0.5);
                half alpha = pow(facing, _HaloSoftness) * _HaloIntensity * pulse * _AlphaScale * _GlowColor.a;
                return half4(_GlowColor.rgb, saturate(alpha));
            }
            ENDHLSL
        }

        Pass
        {
            Name "InnerRim"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha One

            HLSLPROGRAM
            #pragma vertex vertRim
            #pragma fragment fragRim

            Varyings vertRim(Attributes input)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                posWS += normalWS * 0.002;

                o.positionWS = posWS;
                o.normalWS = normalWS;
                o.positionCS = TransformWorldToHClip(posWS);
                return o;
            }

            half4 fragRim(Varyings i) : SV_Target
            {
                clip(_AlphaScale - 0.0005);
                if (_RimIntensity <= 0.0001)
                    return half4(0, 0, 0, 0);

                float3 n = normalize(i.normalWS);
                float3 v = normalize(_WorldSpaceCameraPos.xyz - i.positionWS);
                half ndotv = saturate(abs(dot(n, v)));
                half rim = pow(1.0 - ndotv, _RimPower);
                float pulse = 1.0 + sin(_Time.y * _PulseSpeed) * _PulseAmount;
                half intensity = rim * _RimIntensity * pulse * _AlphaScale * _GlowColor.a;
                return half4(_GlowColor.rgb, saturate(intensity));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
