Shader "Game/Battle/Defeat Spirit"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        [NoScaleOffset] _SpiritTexture ("Pose Texture", 2D) = "white" {}
        [HideInInspector] _UseSpiritTexture ("Use Pose Texture", Float) = 0
        _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor ("Renderer Color", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
        [PerRendererData] _AlphaTex ("External Alpha", 2D) = "white" {}
        [PerRendererData] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off ZWrite Off Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex SpriteVert
            #pragma fragment SpiritFragment
            #pragma multi_compile_instancing
            #pragma multi_compile _ ETC1_EXTERNAL_ALPHA
            #include "UnitySprites.cginc"
            sampler2D _SpiritTexture;
            half _UseSpiritTexture;

            half4 SpiritFragment(v2f input) : SV_Target
            {
                half4 source = SampleSpriteTexture(input.texcoord);
                if (_UseSpiritTexture > .5h)
                    source = tex2D(_SpiritTexture, input.texcoord);
                half detail = dot(source.rgb, half3(.26h, .52h, .22h));
                half3 light = lerp(half3(.18h, .62h, .81h), half3(.82h, 1.17h, 1.24h), detail);
                half alpha = source.a * input.color.a;
                return half4(light * input.color.rgb * alpha, alpha);
            }
            ENDCG
        }
    }
}
