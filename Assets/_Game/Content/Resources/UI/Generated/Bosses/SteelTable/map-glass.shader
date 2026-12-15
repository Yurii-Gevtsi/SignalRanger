Shader "Game/UI/Boss Map Glass"
{
    Properties
    {
        [PerRendererData] _MainTex ("Pearl Frame", 2D) = "white" {}
        _BackdropTex ("Territory", 2D) = "white" {}
        _BackdropRect ("Territory UV Rect", Vector) = (0, 0, 1, 1)
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct Vertex
            {
                float4 position : POSITION;
                float2 uv : TEXCOORD0;
                half4 tint : COLOR;
            };

            struct Fragment
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 localPosition : TEXCOORD1;
                half4 tint : COLOR;
            };

            sampler2D _MainTex;
            sampler2D _BackdropTex;
            float4 _BackdropRect;
            float4 _ClipRect;

            Fragment vert(Vertex input)
            {
                Fragment output;
                output.position = UnityObjectToClipPos(input.position);
                output.localPosition = input.position.xy;
                output.uv = input.uv;
                output.tint = input.tint;
                return output;
            }

            half4 frag(Fragment input) : SV_Target
            {
                half4 frame = tex2D(_MainTex, input.uv);
                // These transitions follow the inner bevel of the 608 by 714 pearl frame.
                float2 edge = min(input.uv, 1.0 - input.uv) * float2(608.0, 714.0);
                half pane = smoothstep(23.0, 32.0, edge.x) * smoothstep(29.0, 42.0, edge.y)
                    * smoothstep(78.0, 93.0, edge.x + edge.y);
                if (pane > 0.0)
                {
                    float2 mapUv = _BackdropRect.xy + input.uv * _BackdropRect.zw;
                    half3 softenedMap = tex2Dlod(_BackdropTex, float4(mapUv, 0.0, 1.8)).rgb;
                    half frost = lerp(0.47, 0.15, smoothstep(0.15, 0.92, input.uv.y));
                    frame.rgb = lerp(frame.rgb, softenedMap, pane * frost);
                }
                half4 color = frame * input.tint;
                #ifdef UNITY_UI_CLIP_RECT
                    color.a *= UnityGet2DClipping(input.localPosition, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                    clip(color.a - 0.001);
                #endif
                return color;
            }
            ENDCG
        }
    }
}
