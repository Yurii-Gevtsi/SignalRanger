Shader "Game/UI/Planet Contour Pulse"
{
    Properties
    {
        [PerRendererData] _MainTex ("Contour", 2D) = "white" {}
        _PeakGain ("Peak light multiplier", Float) = 1.5
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Vertex { float4 position : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            sampler2D _MainTex;
            half _PeakGain;
            int _UIVertexColorAlwaysGammaSpace;

            Varyings vert(Vertex v)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(v.position);
                o.uv = v.uv;
                o.color = v.color;
                #ifndef UNITY_COLORSPACE_GAMMA
                if (_UIVertexColorAlwaysGammaSpace)
                    o.color.rgb = GammaToLinearSpace(o.color.rgb);
                #endif
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 glow = i.color;
                glow.a *= tex2D(_MainTex, i.uv).a * .25h;
                // The UI pulse moves from 55% to 100% opacity; only its light gains energy.
                half phase = saturate((i.color.a - .55h) / .45h);
                glow.rgb *= glow.a * lerp(1.0h, _PeakGain, phase);
                return glow;
            }
            ENDCG
        }
    }
}
