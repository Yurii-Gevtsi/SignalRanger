Shader "Game/UI/Outer Sector Grade"
{
    Properties { _Muted ("Muted landmark", Range(0,1)) = 0
         [PerRendererData] _MainTex ("Panorama", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct Input { float4 position : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Output { float4 position : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            sampler2D _MainTex;
            half _Muted;

            Output vert(Input vertex)
            {
                Output output;
                output.position = UnityObjectToClipPos(vertex.position);
                output.uv = vertex.uv;
                output.color = vertex.color;
                return output;
            }

            half4 frag(Output input) : SV_Target
            {
                half4 source = tex2D(_MainTex, input.uv);
                half3 color = source.rgb;
                #if !defined(UNITY_COLORSPACE_GAMMA)
                color = LinearToGammaSpace(color);
                #endif
                half luma = dot(color, half3(.213, .715, .072));
                half3 muted = lerp(color, luma.xxx, .81) * half3(.58,.70,.84) + half3(.01,.04,.10);
                half lime = smoothstep(.04, .46, color.g - color.b);
                half magenta = smoothstep(.12, .52, min(color.r, color.b) - color.g);
                color = lerp(color, luma.xxx, .03 + .14 * lime + .11 * magenta);
                color *= 1 - .12 * smoothstep(.13, .89, luma);
                color = lerp(color, muted, _Muted);
                #if !defined(UNITY_COLORSPACE_GAMMA)
                color = GammaToLinearSpace(color);
                #endif
                return half4(color, source.a) * input.color;
            }
            ENDCG
        }
    }
}
