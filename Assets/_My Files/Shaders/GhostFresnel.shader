Shader "WeaponSimulator/GhostFresnel"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.0, 0.9, 1.0, 0.35)
        _Color ("Color (Alias)", Color) = (0.0, 0.9, 1.0, 0.35)
        [HDR] _RimColor ("Rim Color", Color) = (0.65, 1.0, 1.0, 1.0)
        _RimPower ("Rim Power", Range(0.25, 8.0)) = 2.2
        _BaseAlpha ("Base Alpha", Range(0.0, 1.0)) = 0.35
        _PulseSpeed ("Pulse Speed", Float) = 2.5
        _PulseMin ("Pulse Min", Range(0.0, 1.0)) = 0.65
        _PulseMax ("Pulse Max", Range(0.0, 1.0)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
        }

        LOD 100

        Pass
        {
            Name "GhostFresnelForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _Color;
                half4 _RimColor;
                half _RimPower;
                half _BaseAlpha;
                half _PulseSpeed;
                half _PulseMin;
                half _PulseMax;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = normInputs.normalWS;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 normalWS = normalize(input.normalWS);
                float3 viewDirWS = normalize(GetWorldSpaceViewDir(input.positionWS));

                // abs() handles double-sided weapon ghost meshes consistently across GLES3/Vulkan/D3D11
                float ndotv = saturate(abs(dot(normalWS, viewDirWS)));
                float fresnel = pow(1.0 - ndotv, max(0.01, (float)_RimPower));

                float wave = 0.5 + 0.5 * sin(_Time.y * (float)_PulseSpeed);
                float pulse = lerp((float)_PulseMin, (float)_PulseMax, wave);

                // Derive rim hue from _BaseColor so WeaponSocket MPB green/red tints affect both fill and rim
                float3 baseRgb = _BaseColor.rgb;
                float3 rimRgb = baseRgb * 1.25 + _RimColor.rgb * 0.25;
                float3 finalRgb = lerp(baseRgb, rimRgb, fresnel);

                float coreAlpha = (float)_BaseAlpha * (float)_BaseColor.a;
                float alpha = saturate((coreAlpha + fresnel * (1.0 - coreAlpha) * (float)_RimColor.a) * pulse);

                return half4((half3)finalRgb, (half)alpha);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
