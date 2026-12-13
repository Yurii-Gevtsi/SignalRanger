Shader "Game/UI/Bridge Face Blend"
{
    Properties { [PerRendererData] _MainTex ("Face atlas", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct Vertex { float4 position : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            sampler2D _MainTex;
            float4 _NextFrame;

            Varyings vert(Vertex v)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(v.position);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            fixed4 frag(Varyings i) : SV_Target
            {
                fixed4 first = tex2D(_MainTex, i.uv);
                fixed4 next = tex2D(_MainTex, i.uv + _NextFrame.xy);
                first.rgb *= first.a;
                next.rgb *= next.a;
                fixed4 pixel = lerp(first, next, _NextFrame.z);
                pixel.rgb *= i.color.rgb;
                return pixel * i.color.a;
            }
            ENDCG
        }
    }
}
