Shader "UI/Selected Glow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        _GoldColor ("Gold Color", Color) = (1,0.72,0.18,1)
        _Intensity ("Intensity", Range(0,5)) = 2
        _PulseSpeed ("Pulse Speed", Range(0,10)) = 2
        _GlowWidth ("Glow Width", Range(0.001,0.2)) = 0.06

        // UI Mask / Stencil support
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]

        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM

            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            sampler2D _MainTex;

            float4 _Color;
            float4 _GoldColor;

            float _Intensity;
            float _PulseSpeed;
            float _GlowWidth;

            v2f vert(appdata_t v)
            {
                v2f o;

                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = v.texcoord;
                o.color = v.color * _Color;

                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.texcoord;

                fixed4 center = tex2D(_MainTex, uv);

                // Glow sampling distance
                float2 pixel = float2(_GlowWidth, _GlowWidth);

                // Sample surrounding pixels
                float a1 = tex2D(
                    _MainTex,
                    uv + float2(pixel.x, 0.0)
                ).a;

                float a2 = tex2D(
                    _MainTex,
                    uv - float2(pixel.x, 0.0)
                ).a;

                float a3 = tex2D(
                    _MainTex,
                    uv + float2(0.0, pixel.y)
                ).a;

                float a4 = tex2D(
                    _MainTex,
                    uv - float2(0.0, pixel.y)
                ).a;

                float a5 = tex2D(
                    _MainTex,
                    uv + pixel
                ).a;

                float a6 = tex2D(
                    _MainTex,
                    uv - pixel
                ).a;

                float a7 = tex2D(
                    _MainTex,
                    uv + float2(pixel.x, -pixel.y)
                ).a;

                float a8 = tex2D(
                    _MainTex,
                    uv + float2(-pixel.x, pixel.y)
                ).a;

                // Find the strongest surrounding alpha
                float surroundingAlpha = max(
                    max(max(a1, a2), max(a3, a4)),
                    max(max(a5, a6), max(a7, a8))
                );

                // Only generate glow outside the original image
                float outline = saturate(
                    surroundingAlpha - center.a
                );

                // Smooth pulse
                float pulseWave =
                    sin(_Time.y * _PulseSpeed);

                float pulse =
                    0.65 + 0.35 * ((pulseWave + 1.0) * 0.5);

                // Final glow strength
                float glow =
                    outline *
                    _Intensity *
                    pulse;

                fixed4 result = center;

                // Golden glow
                result.rgb +=
                    _GoldColor.rgb * glow;

                // Make the glow visible outside the sprite
                result.a = max(
                    center.a,
                    glow * _GoldColor.a
                );

                // UI vertex color
                result *= i.color;

                return result;
            }

            ENDCG
        }
    }
}