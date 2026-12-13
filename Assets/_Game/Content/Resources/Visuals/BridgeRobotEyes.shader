Shader "Game/UI/Bridge Robot Eyes"
{
    Properties { [PerRendererData] _MainTex ("Body", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Input { float4 position : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct Output { float4 position : SV_POSITION; float2 uv : TEXCOORD0; fixed alpha : TEXCOORD1; };
            sampler2D _MainTex;
            Output vert(Input v)
            {
                Output o;
                o.position = UnityObjectToClipPos(v.position);
                o.uv = v.uv;
                o.alpha = v.color.a;
                return o;
            }
            fixed4 frag(Output i) : SV_Target
            {
                float2 pixel = float2(i.uv.x * 465, (1-i.uv.y) * 431);
                clip(min(min(pixel.x-207,404-pixel.x),min(pixel.y-168,223-pixel.y)));
                fixed4 source = tex2D(_MainTex, i.uv);
                half emission = min(source.g,source.b)-source.r;
                half strength = smoothstep(.025,.19,emission) * source.a * i.alpha;
                return fixed4(min(1,source.g*1.2), source.r*.65+.04, source.r*.35+.025, strength);
            }
            ENDCG
        }
    }
}
