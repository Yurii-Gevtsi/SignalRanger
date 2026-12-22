Shader "Game/UI/Pioneer Sky"
{
    Properties
    {
        [PerRendererData] _MainTex ("Pioneer belt", 2D) = "white" {}
        _Sky ("Atlas sky", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _Sky, _MainTex;
            half4 frag(v2f_img i) : SV_Target
            {
                float2 uv = i.uv;
                half3 sky = tex2D(_Sky, uv).rgb * half3(.42,.44,.77);
                half3 belt = tex2D(_MainTex, uv).rgb;
                half asteroid = smoothstep(.20,.68,uv.x) * (1-smoothstep(.46,.61,uv.x))
                    * smoothstep(.78,.91,uv.y);
                sky = lerp(sky, belt, asteroid * saturate((belt.r-belt.b)*5));
                float h = uv.y - .84 - 1.35 * pow(max(uv.x-.52,0),2);
                float glow = exp(-abs(h)*46) + 1.6*exp(-abs(h)*380);
                sky += half3(1,.32,.065) * glow * smoothstep(.5,.84,uv.x);
                return half4(sky,1);
            }
            ENDCG
        }
    }
}
