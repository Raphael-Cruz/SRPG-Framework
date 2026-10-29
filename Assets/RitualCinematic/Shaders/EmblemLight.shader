Shader "Ritual/UI/EmblemLight"
{
    // A light that runs along the outline of the emblem. The texture is baked from the artwork:
    //   R = how far along the outline this point is (0 at the bottom, 1 where the two lights meet)
    //   G = thin bright core of the outline    B = soft glow around it
    // Two lights start at the bottom of every outline and run up both sides, so "R" already encodes both directions.
    Properties
    {
        [PerRendererData] _MainTex ("Baked outline map", 2D) = "black" {}
        _Color ("Light colour", Color) = (1.0, 0.78, 0.36, 1)
        _Head ("Head position (0..1+)", Float) = -1
        _Tail ("Tail length", Float) = 0.12
        _Lead ("Leading edge", Float) = 0.02
        _Intensity ("Intensity", Float) = 3.0
        _GlowAmount ("Glow amount", Float) = 0.6
        _Flash ("Flash where the lights meet", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha One

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            sampler2D _MainTex;
            fixed4 _Color;
            float _Head, _Tail, _Lead, _Intensity, _GlowAmount, _Flash;

            v2f vert(appdata v)
            {
                v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; o.color = v.color; return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float4 m = tex2D(_MainTex, i.uv);
                float u = m.r;
                float outline = saturate(m.g + _GlowAmount * m.b);
                float d = _Head - u;                                   // how far behind the head this point is
                float tail = d >= 0 ? exp(-d / max(_Tail, 0.0001)) : 0;  // bright at the head, fading behind it
                float lead = smoothstep(0, _Lead, d);                  // soft leading edge
                float run = tail * lead;
                // where the two lights meet the outline flares up for a moment
                float meet = smoothstep(0.88, 1.0, u) * _Flash;
                float a = saturate(outline * (run + meet)) * i.color.a;
                // hotter white at the very head, gold in the tail
                float3 col = lerp(_Color.rgb, float3(1, 0.95, 0.8), saturate(run * run));
                return fixed4(col * _Intensity, a);
            }
            ENDCG
        }
    }
}
