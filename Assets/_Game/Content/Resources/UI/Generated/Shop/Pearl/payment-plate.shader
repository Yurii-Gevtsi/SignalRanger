Shader "Game/UI/Shop Payment Plate"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Cool ("Cool Palette", Range(0, 1)) = 0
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
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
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
            half4 _TextureSampleAdd;
            float4 _ClipRect;
            half _Cool;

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
                half4 source = tex2D(_MainTex, input.uv) + _TextureSampleAdd;
                half3 art = source.rgb;
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    art = LinearToGammaSpace(art);
                #endif
                half minChannel = min(art.r, min(art.g, art.b));
                half brightness = smoothstep(0.65, 0.975, dot(art, half3(0.213, 0.715, 0.072)));
                half3 gold = lerp(half3(1.0, 0.53, 0.14), half3(1.0, 0.83, 0.43), brightness);
                half3 blue = lerp(half3(0.07, 0.55, 0.98), half3(0.36, 0.82, 1.0), brightness);
                half3 trim = lerp(art, art.bgr, _Cool);
                half fill = smoothstep(0.49, 0.77, minChannel) * (1.0 - smoothstep(0.935, 0.99, minChannel));
                half3 palette = lerp(trim, lerp(gold, blue, _Cool), fill);
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    palette = GammaToLinearSpace(palette);
                #endif
                half4 color = half4(palette, source.a) * input.tint;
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
