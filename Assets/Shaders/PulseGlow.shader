// PulsingLight's glow: drawn again over the object, additive - a bright rim (fresnel) plus a soft fill.
// _Pulse (0..1) is set per object by PulsingLight.
Shader "SRPG/Pulse Glow"
{
    Properties
    {
        _GlowColor ("Color", Color) = (1, 0.78, 0.35, 1)
        _Intensity ("Intensity", Float) = 1.5
        _RimPower ("Rim Power", Range(0.5, 8)) = 2.2
        _Fill ("Fill", Range(0, 1)) = 0.18
        _Grow ("Grow (m)", Float) = 0.004
        _Pulse ("Pulse", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "PulseGlow"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _GlowColor;
                half _Intensity;
                half _RimPower;
                half _Fill;
                float _Grow;
                half _Pulse;
            CBUFFER_END
            struct A { float4 pos : POSITION; float3 nrm : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 w : TEXCOORD1; };
            V vert (A i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                V o;
                float3 n = TransformObjectToWorldNormal(i.nrm);
                float3 w = TransformObjectToWorld(i.pos.xyz) + n * _Grow;
                o.pos = TransformWorldToHClip(w);
                o.n = n; o.w = w;
                return o;
            }
            half4 frag (V i) : SV_Target
            {
                float3 v = normalize(GetWorldSpaceViewDir(i.w));
                half rim = pow(1.0h - saturate(abs(dot(normalize(i.n), v))), _RimPower);
                half k = (rim + _Fill) * _Intensity * _Pulse;
                return half4(_GlowColor.rgb * k, 0);
            }
            ENDHLSL
        }
    }
}
