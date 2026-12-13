Shader "Game/Fighter Frost"
{
    Properties
    {
        [PerRendererData] _MainTex ("Skin silhouette", 2D) = "white" {}
        _FrostZone ("Body origin, inverse height and frost height", Vector) = (0,0,1,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" "DisableBatching"="True" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _FrostZone;
            struct Varyings { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; float2 skin : TEXCOORD1; };
            Varyings vert(appdata_base v)
            {
                Varyings o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.skin = (mul(unity_ObjectToWorld, v.vertex).xy - _FrostZone.xy) * _FrostZone.z;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half4 skin = tex2D(_MainTex, i.uv);
                float2 p = i.skin;
                float edge = _FrostZone.w - p.y + 0.027*sin(25*p.x + 0.4) + 0.018*sin(54*p.x + 9*p.y);
                float cover = smoothstep(-0.016, 0.047, edge);
                // Broad translucent planes and intermittent glints leave the underlying artwork visible.
                float slope = p.x*3.7 + p.y*2.5 + 0.13*sin(p.y*15.0);
                float cut = frac(slope);
                float plane = 0.5 + 0.5*sin(floor(slope)*4.7 + p.y*5.0);
                float glint = (1-smoothstep(0.008,0.055,abs(cut-0.38)))
                            * smoothstep(0.2,0.9,sin(p.y*18.0 + floor(slope)*2.8));
                float relief = sqrt(saturate(dot(skin.rgb, float3(0.25,0.6,0.15))));
                float3 blue = lerp(float3(0.16,0.44,0.61),float3(0.66,0.89,0.94), saturate(0.28*plane + 0.9*relief));
                float frostRim = 1-smoothstep(0.011,0.050, abs(edge-0.015));
                blue = lerp(blue,float3(0.90,0.99,1.0), max(0.52*glint, 0.84*frostRim));
                #ifndef UNITY_COLORSPACE_GAMMA
                blue = GammaToLinearSpace(blue);
                #endif
                return half4(blue,skin.a * cover * (0.57+0.26*max(glint,frostRim)));
            }
            ENDHLSL
        }
    }
}
