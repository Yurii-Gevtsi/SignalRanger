Shader "Game/UI/Boss Map Glass"
{
    Properties
    {
        [PerRendererData] _MainTex ("Pearl Frame", 2D) = "white" {}
        _BackdropTex ("Territory", 2D) = "white" {}
        _BackdropRect ("Territory UV Rect", Vector) = (0, 0, 1, 1)
        _PearlOnly ("Pearl without territory", Float) = 0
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
            half _PearlOnly;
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
                float2 q = abs(input.uv - .5) - .405;
                float edge = .095 - length(max(q,0)) - min(max(q.x,q.y),0);
                half3 base, rim;
                if (_PearlOnly > .5)
                {
                    half2 d = (input.uv - float2(.5,.81)) * float2(1.25,1.12);
                    base = lerp(half3(.39,.56,.93),half3(.67,.78,.97),smoothstep(0,.66,input.uv.y));
                    base = lerp(base, half3(.92,.96,1), saturate(1 - length(d)));
                    half3 reflection = lerp(half3(.08,.81,1),half3(1,.62,.31),smoothstep(.4,.96,input.uv.x));
                    rim = lerp(reflection,half3(.84,.91,1),smoothstep(0,.084,input.uv.y));
                    base = lerp(base,reflection,.62 * (1 - smoothstep(0,.085,input.uv.y)));
                }
                else
                {
                    float2 mapUv = _BackdropRect.xy + input.uv * _BackdropRect.zw;
                    half3 softenedMap = tex2Dlod(_BackdropTex, float4(mapUv, 0.0, 1.8)).rgb;
                    half3 frost = lerp(half3(.52,.69,.94), half3(.88,.94,1), input.uv.y);
                    base = lerp(lerp(frost,frame.rgb,.32),softenedMap,.095);
                    rim = lerp(half3(.15,.67,1),half3(.62,.77,.95),smoothstep(0,.12,input.uv.y));
                }
                base = lerp(base, rim, .49 * (1 - smoothstep(.01,.047,edge)));
                base = lerp(rim, base, smoothstep(.004,.008,edge));
                frame.rgb = lerp(base,half3(1,1,1),.92 * (1 - smoothstep(.001,.004,abs(edge-.009))));
                frame.a = smoothstep(0,.0025,edge);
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
