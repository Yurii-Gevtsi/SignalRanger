Shader "Game/UI/Bridge Console Display"
{
    Properties { [PerRendererData] _MainTex ("Radar artwork", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Vertex { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct Varying { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; };
            Varying vert(Vertex v)
            {
                Varying o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }
            sampler2D _MainTex;
            float segmentInk(float2 p, float2 a, float2 b)
            {
                float2 d = b-a;
                float dist = length(p-a-d*saturate(dot(p-a,d)/dot(d,d)));
                return 1-smoothstep(.48,1.45,dist);
            }
            float dotLight(float2 p, float radius) { return 1-smoothstep(radius-.6,radius+.6,length(p)); }

            fixed4 frag(Varying i) : SV_Target
            {
                float channel = floor(i.uv.x*4);
                float2 uv = float2(frac(i.uv.x*4),i.uv.y);
                float2 p = uv*float2(52,31);
                float t = _Time.y;
                fixed3 bg = fixed3(.035,.205,.25);
                fixed3 cyan = fixed3(.35,.91,.91);
                fixed3 amber = fixed3(1,.77,.32);
                #ifndef UNITY_COLORSPACE_GAMMA
                bg = GammaToLinearSpace(bg);
                cyan = GammaToLinearSpace(cyan);
                amber = GammaToLinearSpace(amber);
                #endif
                float ink=0, light=0;
                if (channel < .5)
                {
                    float2 a=float2(7,8), b=float2(23,22), c=float2(44,15);
                    ink=max(segmentInk(p,a,b),segmentInk(p,b,c));
                    ink=max(ink,max(dotLight(p-a,2),max(dotLight(p-b,2),dotLight(p-c,2))));
                    float f=frac(t*.27)*2;
                    light=dotLight(p-lerp(lerp(a,b,saturate(f)),c,saturate(f-1)),2.4);
                }
                else if (channel < 1.5)
                {
                    float wave = 15 + 8*sin(p.x*.17-t*2.6) + 2*sin(p.x*.36-t*4);
                    ink=(1-smoothstep(.6,1.9,abs(p.y-wave)))*step(4,p.x)*step(p.x,48);
                    light=dotLight(float2(p.x-44,p.y-(15+8*sin(44*.17-t*2.6)+2*sin(44*.36-t*4))),1.8);
                }
                else if (channel < 2.5)
                {
                    fixed4 radar=tex2D(_MainTex,lerp(float2(.12,.20),float2(.88,.82),uv));
                    bg=lerp(bg,radar.rgb,radar.a);
                    light=dotLight(p-float2(26+12*cos(t*1.75),15+5*sin(t*1.75)),1.6);
                }
                else
                {
                    float2 d=abs(p-float2(25,15))-float2(17,8);
                    ink=1-smoothstep(.4,1.3,abs(max(d.x,d.y)));
                    ink=max(ink,segmentInk(p,float2(44,13),float2(44,17)));
                    float bars=step(frac((p.x-11)/7),.71)*step(11,p.x)*step(p.x,37)*step(abs(p.y-15),4.8);
                    light=bars*step(floor((p.x-11)/7),floor(frac(t*.40)*4));
                }
                return fixed4(lerp(lerp(bg,cyan,ink),amber,light),1);
            }
            ENDCG
        }
    }
}
