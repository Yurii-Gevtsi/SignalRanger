Shader "Game/Fighter Exposure"
{
    Properties { [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
                 _Exposure ("Poison, contact, contact age and time", Vector) = (0,0,0,0) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            float4 _Exposure;

            float segmentDistance(float2 p, float2 a, float2 b)
            {
                float2 ab = b-a;
                return length(p-a-ab*saturate(dot(p-a,ab)/dot(ab,ab)));
            }

            half4 frag(v2f_img i) : SV_Target
            {
                float2 p = i.uv * 2-1;
                float3 color = 0;
                float alpha = 0;
                if (_Exposure.x > 0)
                {
                    // Staggered bubbles rise beside the silhouette, with a dark lip and a wet highlight.
                    for (int n=0; n<6; n++)
                    {
                        float rise = frac(_Exposure.w * (0.78 + 0.04*n) + n*0.382);
                        float side = (n%2 == 0) ? -1 : 1;
                        float2 at = float2(side*(0.52+0.19*sin(rise*2.6+n)), -0.64+1.32*rise);
                        float radius = (0.047+0.027*frac(n*0.67+0.2)) * (0.75+0.45*rise);
                        float2 q = (p-at)/radius;
                        float d = length(q);
                        float opacity = (1-smoothstep(0.80,1.08,d)) * smoothstep(0,0.14,rise)
                                      * (1-smoothstep(0.65,1,rise)) * _Exposure.x;
                        float3 bead = lerp(float3(.57,.92,.15),float3(.11,.37,.16),smoothstep(.40,.88,d));
                        bead = lerp(bead,float3(.92,1,.66),1-smoothstep(.15,.36,length(q-float2(-.26,.28))));
                        color = lerp(color,bead,opacity/max(.001,max(alpha,opacity)));
                        alpha = max(alpha,opacity);
                    }
                }
                if (_Exposure.y > 0)
                {
                    float age = _Exposure.z;
                    float stepId = floor(age*18);
                    float side = p.x < 0 ? -1 : 1;
                    float jitter = sin(stepId*2.43+side)*.10;
                    float2 q = float2(abs(p.x),p.y-jitter);
                    float2 a = float2(.49,-.57), b = float2(.78,-.12+jitter);
                    float2 c = float2(.62,-.17), d = float2(.73,.28), e = float2(.51,.58-jitter);
                    float wire = min(min(segmentDistance(q,a,b),segmentDistance(q,b,c)),
                                     min(segmentDistance(q,c,d),segmentDistance(q,d,e)));
                    wire = min(wire,segmentDistance(q,d,float2(.94,.39+jitter)));
                    float pulse = (.68+.32*cos(age*40+side))*(1-smoothstep(.24,.74,age));
                    float glow = (1-smoothstep(.012,.070,wire)) * pulse;
                    float core = 1-smoothstep(.009,.030,wire);
                    color = lerp(color,lerp(float3(.12,.62,1),float3(.91,1,1),core),glow/max(.001,max(alpha,glow)));
                    alpha = max(alpha,glow);
                }
                #ifndef UNITY_COLORSPACE_GAMMA
                color = GammaToLinearSpace(color);
                #endif
                return half4(color,alpha);
            }
            ENDHLSL
        }
    }
}
