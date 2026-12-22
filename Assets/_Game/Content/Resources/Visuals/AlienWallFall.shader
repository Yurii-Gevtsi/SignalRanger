Shader "Game/Alien Wall Fall"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor ("Renderer Color", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
        [PerRendererData] _AlphaTex ("External Alpha", 2D) = "white" {}
        [PerRendererData] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }
        Cull Off ZWrite Off Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex SpriteVert
            #pragma fragment FallFragment
            #pragma target 3.0
            #pragma multi_compile_instancing
            #pragma multi_compile _ ETC1_EXTERNAL_ALPHA
            #include "UnitySprites.cginc"

            half4 FallFragment(v2f input) : SV_Target
            {
                // Coordinates in Species/alien/body.png, independent of import resolution.
                float2 p = float2(input.texcoord.x, 1-input.texcoord.y) * float2(696,680);
                // Lift each painted lid along its own slope, keeping the original reflections.
                float left = 1-smoothstep(.68,1.0,length((p-float2(335,298))/float2(182,105)));
                float right = 1-smoothstep(.68,1.0,length((p-float2(570,300))/float2(68,94)));
                float lift = left * (4-.18*(p.y-298-(p.x-335)*.27))
                           + right * (4-.18*(p.y-303+(p.x-570)*.70));
                half4 skin = SampleSpriteTexture(input.texcoord - float2(0,lift/680));

                // Interpolate adjacent cheek colours across the closed mouth.
                float2 delta = p-float2(476,429);
                float smile = (1-smoothstep(52,62,abs(delta.x))) * (1-smoothstep(8,16,abs(p.y-427)));
                float2 mouth = delta/float2(21,23);
                float distanceToLip = length(mouth);
                float aa = max(.045,.55*fwidth(distanceToLip));
                if (abs(delta.x)<63 && abs(delta.y)<32)
                {
                    half3 above = SampleSpriteTexture(float2(input.texcoord.x,1-410.0/680)).rgb;
                    half3 below = SampleSpriteTexture(float2(input.texcoord.x,1-446.0/680)).rgb;
                    skin.rgb = lerp(skin.rgb,lerp(above,below,saturate((p.y-410)/36)),smile);
                    half tongue = 1-smoothstep(.39,.54,length(mouth-float2(0,.86)));
                    half3 inside = lerp(half3(.066,.07,.105),half3(.53,.245,.31),tongue);
                    #ifndef UNITY_COLORSPACE_GAMMA
                        inside = GammaToLinearSpace(inside);
                    #endif
                    skin.rgb = lerp(skin.rgb,inside,1-smoothstep(1-aa,1+aa,distanceToLip));
                }
                skin *= input.color;
                skin.rgb *= skin.a;
                return skin;
            }
            ENDCG
        }
    }
}
