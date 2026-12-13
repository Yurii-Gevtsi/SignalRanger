Shader "Game/Molten Flow"
{
    Properties
    {
        _Finish ("Molten finish", Float) = 3
        _FlowTime ("Flow time", Float) = 0
        _FlameAtlas ("Contact flame", 2D) = "black" {}
        _SmolderAtlas ("Contact smolder", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            struct Attributes
            {
                float4 vertex : POSITION;
                float2 flow : TEXCOORD0;     // longitudinal distance, signed cross-section
                float2 thermal : TEXCOORD1;  // heat/contact for lava, strength/phase band for smoke
            };
            struct Varyings
            {
                float4 vertex : SV_POSITION;
                float2 flow : TEXCOORD0;
                float2 thermal : TEXCOORD1;
            };
            float _FlowTime, _Finish;
            sampler2D _FlameAtlas, _SmolderAtlas;

            half4 paintedColour(float3 ink, float alpha)
            {
                #ifndef UNITY_COLORSPACE_GAMMA
                ink = GammaToLinearSpace(ink);
                #endif
                return half4(ink, alpha);
            }

            half4 surfaceFuel(float2 uv, float contact)
            {
                float grounded = saturate(contact);
                float x = uv.x * lerp(2.2, 3.0, grounded) - _FlowTime * lerp(3.3, 0.55, grounded);
                float y = uv.y;
                float aa = clamp(fwidth(y), 0.02, 0.18);
                // The lit face breaks into irregular painted wedges along the jet and the thin film.
                float fold = y - 0.13 - 0.34 * sin(x + 0.28 * sin(x * 2.3)) - 0.17 * sin(x * 3.1);
                float width = lerp(0.42, 0.26, grounded) + 0.22 * sin(x * 1.8 + 0.5);
                float lit = 1.0 - smoothstep(width - aa, width + aa, abs(fold));
                float rim = smoothstep(0.53 - aa, 0.75 + aa, abs(y + 0.06));
                float3 ink = lerp(float3(0.69,0.155,0.060), float3(0.49,0.105,0.045), rim);
                ink = lerp(ink, lerp(float3(1.22,0.34,0.035), float3(1.08,0.255,0.04), grounded), lit);
                if (contact < -0.5)
                    ink = lerp(float3(0.28,0.105,0.070), float3(0.54,0.16,0.075), (1.0 - rim) * (0.64 + 0.23 * sin(uv.x * 4.4)));
                return paintedColour(ink, 1.0 - smoothstep(1.0-aa, 1.0, abs(y)));
            }

            half4 contactLoop(float2 uv, float seed, bool smolder)
            {
                // Both 6x4 atlases run top-left first. Flame frames last 40 ms, smoke frames 80 ms.
                float frame = floor(frac(_FlowTime / (smolder ? 1.92 : 0.96) + seed) * 24.0);
                float2 tile = float2(fmod(frame, 6.0), 3.0 - floor(frame / 6.0));
                float2 atlasUV = (tile + clamp(uv, 0.002, 0.998)) / float2(6.0, 4.0);
                if (!smolder) return tex2D(_FlameAtlas, atlasUV);
                half4 ash = tex2D(_SmolderAtlas, atlasUV);
                ash.a *= 0.70;
                return ash;
            }

            half4 emberCrust(float2 uv, float contact)
            {
                bool smolder = contact < -0.5;
                float pool = smolder ? 1.0 : saturate(contact);
                float x = uv.x * 3.7 - _FlowTime * (smolder ? 0.18 : lerp(5.2, 0.72, pool));
                float fold = 0.23 * sin(x + 0.60 * sin(x * 0.7)) + 0.10 * sin(x * 2.2 + 1.1);
                float distance = abs(uv.y - fold);
                float opening = smoothstep(-0.55, 0.78, sin(x * 1.13 + 0.64 * sin(x * 0.47)));
                float width = (smolder ? 0.27 : lerp(0.51, 0.58, pool)) * lerp(0.31, 1.0, opening);
                float edge = clamp(fwidth(uv.y), 0.035, 0.18);
                float bed = 1.0 - smoothstep(0.63 - edge, 0.76 + edge, distance);
                float seam = 1.0 - smoothstep(width - edge, width + edge, distance);
                float inner = (1.0 - smoothstep(width * 0.25, width * 0.65 + edge, distance))
                    * lerp(0.30, 1.0, opening);
                float3 dark = float3(0.23, 0.083, 0.072);
                float3 warm = smolder ? float3(0.34, 0.12, 0.105) : float3(0.59, 0.17, 0.115);
                float3 colour = lerp(dark, warm, bed);
                colour = lerp(colour, smolder ? float3(0.68,0.18,0.08) : float3(0.91,0.255,0.07), seam);
                colour = lerp(colour, smolder ? float3(0.89,0.31,0.105) : float3(1.0,0.46,0.10), inner);
                #ifndef UNITY_COLORSPACE_GAMMA
                colour = GammaToLinearSpace(colour);
                #endif
                return half4(colour, 1.0 - smoothstep(1.0 - edge, 1.0, abs(uv.y)));
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.flow = v.flow;
                o.thermal = v.thermal;
                return o;
            }

            half4 smoke(float2 uv, float strength, float seed)
            {
                float h = saturate(uv.y);
                float phase = seed * 6.283 + _FlowTime * 2.65;
                float bend = (0.11 + 0.44 * h) * sin(h * 7.0 - phase)
                           + 0.17 * h * sin(h * 11.0 - phase * 0.62);
                float width = 0.21 + 0.52 * h + 0.12 * sin(h * 8.0 - phase);
                float radial = (uv.x - bend) / width;
                float pulse = 0.40 + 0.60 * smoothstep(-0.8, 0.8, cos(h * 8.2 - phase));
                float density = exp2(-2.4 * radial * radial) * pulse
                    * smoothstep(0.0, 0.12, h) * (1.0 - smoothstep(0.46, 1.0, h));
                float3 mist = lerp(float3(0.30,0.33,0.38),float3(0.54,0.58,0.63), h);
                #ifndef UNITY_COLORSPACE_GAMMA
                mist = GammaToLinearSpace(mist);
                #endif
                return half4(mist, 0.34 * strength * density);
            }

            float3 pooledGlass(float distance, float y, float heat)
            {
                // A broad upper face rolls over a darker contact edge. The optical folds drift slowly.
                float x = distance * 1.38 - _FlowTime * 0.115;
                float warp = 0.10 * sin(x * 4.9 + 1.3 * y) + 0.045 * sin(x * 9.3 - y);
                float cell = x + warp;
                float seed = frac(sin(floor(cell) * 41.73 + 2.01) * 138.57);
                float dx = (frac(cell) - 0.5 + 0.08 * (seed - 0.5)) / (0.31 + 0.09 * seed);
                float dy = (y - 0.12 - 0.4 * seed - 0.20 * sin(x * 6.1)) / (0.31 + 0.17 * seed);
                float island = sqrt(dx * dx + dy * dy);
                float aa = clamp(fwidth(island), 0.025, 0.18);
                float shell = 1.0 - smoothstep(0.65 - aa, 0.84 + aa, island);
                float lip = -0.28 + 0.12 * sin(x * 4.1) + warp;
                float face = smoothstep(lip - 0.17, lip + 0.12, y);
                float glow = 0.47 + 0.29 * sin(x * 4.5 + y * 1.4) + 0.18 * cos(x * 7.9 - y * 1.7);
                float3 front = lerp(float3(0.17,0.027,0.075),float3(0.69,0.075,0.085),
                    smoothstep(-1.0, lip, y));
                float3 melt = lerp(float3(0.80,0.115,0.065),float3(1.0,0.53,0.13),saturate(glow));
                float3 glass = lerp(float3(0.38,0.055,0.095),float3(0.78,0.19,0.12),
                    saturate(0.22 + island * 0.50 + dy * 0.32));
                // Short internal reflections follow the glass folds instead of tracing the entire rim.
                float fold = dy + 0.34 + dx * (dx + 0.32) * 0.54;
                float bounce = exp2(-17.0 * fold * fold) * saturate(1.0 - abs(dx) * 1.7);
                glass = lerp(glass, float3(0.92,0.32,0.17), 0.64 * bounce);
                float seam = (1.0 - smoothstep(0.08, 0.22 + aa, abs(island - 0.97)))
                    * smoothstep(-0.5, 0.75, dy - dx * 0.45);
                melt = lerp(lerp(melt, glass, shell), float3(1.0,0.78,0.42), seam * 0.93);
                float rim = smoothstep(0.78,0.9,y) * (1.0 - smoothstep(0.92,1.0,y))
                    * smoothstep(0.26,0.88,cos(x * 5.2 + warp));
                return lerp(lerp(front, melt, face),float3(1.0,0.82,0.55),rim * heat * 0.74);
            }

            // Three tapering tongues share a round foot. Each fire animates in its own phase.
            float tongue(float2 p, float center, float width, float height, float phase)
            {
                float y = saturate(p.y / height);
                float bend = y * (0.16 * sin(phase + 5.7 * y) + 0.09 * sin(phase * 0.7 + 2.0 * y));
                float radius = width * sqrt(saturate(1.0 - pow(1.0 - y, 8.0))) * (1.0 - y);
                return min(radius - abs(p.x - center - bend), min(p.y, height - p.y));
            }

            half4 uprightFlame(float2 uv, float seed, float heat)
            {
                float2 p = float2(uv.x - 0.5, uv.y);
                float phase = _FlowTime * 9.0 + seed * 47.0;
                float d = max(tongue(p, 0.00, 0.46, 0.87 + 0.09*sin(phase), phase),
                    max(tongue(p, -0.19, 0.23, 0.55 + 0.13*sin(phase + 2.2), phase+2.0),
                        tongue(p, 0.17, 0.26, 0.62 + 0.12*sin(phase + 4.5), phase-2.0)));
                float2 core = float2(p.x + 0.014, p.y - 0.032);
                float inner = max(tongue(core, 0.0, 0.28, 0.64, phase + 0.3),
                    tongue(core, -0.13, 0.12, 0.40, phase + 1.3));
                // A rounded ember anchors the separate, swaying tips to the ground.
                float bulb = (1.0 - length((p - float2(0.0,0.20)) / float2(0.37,0.195))) * 0.195;
                d = max(d, bulb);
                inner = max(inner, (1.0 - length((p - float2(-0.025,0.19)) / float2(0.25,0.14))) * 0.14);
                float aa = max(0.007, fwidth(d));
                float3 col = lerp(float3(0.96,0.26,0.05), float3(1,0.61,0.06), smoothstep(0.01,0.06,d));
                col = lerp(col, float3(1,0.88,0.20), smoothstep(-aa,aa,inner));
                col = lerp(col, float3(1,0.98,0.62), smoothstep(0.075,0.14,inner));
                return paintedColour(col, smoothstep(-aa,aa,d)*heat);
            }

            half4 frag(Varyings i) : SV_Target
            {
                if (i.thermal.y >= 9.0) return uprightFlame(i.flow, i.thermal.x, saturate(i.thermal.y - 9.0));
                if (i.thermal.y >= 7.0)
                {
                    if (_Finish > 2.5)
                    {
                        float along = i.flow.y;
                        float breadth = sin(3.14159 * pow(saturate(along), 1.9));
                        float across = abs(i.flow.x - 0.5 + 0.06 * sin(6.0 * along + 9.0*i.thermal.x));
                        float edge = 0.43 * breadth - across;
                        float aa = max(0.012, fwidth(edge));
                        float3 col = lerp(float3(1.0,0.48,0.06), float3(1.0,0.94,0.53), smoothstep(0.0,0.19,edge));
                        return paintedColour(col, smoothstep(-aa,aa,edge) * saturate(8.0 * along) * saturate(i.thermal.y - 7.0));
                    }
                    half4 flame = contactLoop(i.flow, i.thermal.x, false);
                    flame.a *= saturate(i.thermal.y - 7.0);
                    return flame;
                }
                if (_Finish > 2.5)
                {
                    if (i.thermal.y >= 4.0) return contactLoop(i.flow, i.thermal.x, i.thermal.y > 4.5);
                    if (i.thermal.y >= 2.0) return smoke(i.flow, i.thermal.x, i.thermal.y - 2.0);
                    return surfaceFuel(i.flow, i.thermal.y);
                }
                if (_Finish > 1.5)
                {
                    if (i.thermal.y >= 4.0) return contactLoop(i.flow, i.thermal.x, i.thermal.y > 4.5);
                    return emberCrust(i.flow, i.thermal.y);
                }
                if (i.thermal.y >= 2.0)
                    return smoke(i.flow, i.thermal.x, i.thermal.y - 2.0);
                float y = i.flow.y;
                float heat = saturate(i.thermal.x);
                float settled = saturate(i.thermal.y);
                // The wake slows as it sticks to the ground. Both surfaces share the same material.
                float x = i.flow.x * 3.2 - _FlowTime * lerp(4.2, 0.72, settled);
                float curl = sin(x * 1.9 + 0.78 * sin(x * 0.72));
                float fold = y - 0.26 * curl - 0.14 * sin(x * 3.8 + 2.3 * y);
                float body = saturate(1.0 - abs(y));
                float core = smoothstep(0.09, 0.86, body + 0.20 * curl);
                float3 rind = lerp(float3(0.11,0.035,0.075), float3(0.32,0.031,0.083), heat);
                float3 colour = lerp(rind, float3(0.94,0.17,0.075), core * heat);
                float vein = (1.0 - smoothstep(0.06,0.48,abs(fold))) * (0.68 + 0.32 * sin(x * 1.2 + y));
                colour = lerp(colour, float3(1.0,0.59,0.20), vein * heat);
                // A broken specular reflection rides the lit shoulder of the convex liquid.
                float shoulder = y - 0.44 - 0.16 * sin(x * 1.5 + 0.7) - 0.10 * curl;
                float glint = (1.0 - smoothstep(0.045,0.16,abs(shoulder))) * smoothstep(-0.45,0.48,cos(x * 1.32));
                colour = lerp(colour, float3(1.0,0.89,0.68), glint * heat * 0.94);

                // The second finish has large cooling plates with branching, incandescent seams.
                float diagonal = x * 0.91 + y * 2.75 + curl * 0.24;
                float fissure = min(abs(sin(diagonal)), abs(sin(x * 1.21 - y * 1.85 + 1.2)));
                float crack = 1.0 - smoothstep(0.065,0.30,fissure);
                float3 plate = lerp(float3(0.12,0.04,0.12), float3(0.46,0.10,0.17), body * (0.66 + curl * 0.22));
                plate += float3(0.21,0.09,0.16) * glint;
                float3 seam = lerp(float3(0.99,0.20,0.055),float3(1.0,0.82,0.41),1.0-smoothstep(0.02,0.13,fissure));
                plate = lerp(plate,seam,crack * heat);
                colour = lerp(colour, plate, _Finish);
                if (settled > 0.0 && _Finish < 0.5)
                    colour = lerp(colour, pooledGlass(i.flow.x, y, heat), smoothstep(0.35, 0.98, settled));
                colour = lerp(float3(0.13,0.045,0.065),colour,smoothstep(0.0,0.70,heat));

                #ifndef UNITY_COLORSPACE_GAMMA
                colour = GammaToLinearSpace(colour);
                #endif
                float edge = 1.0 - smoothstep(1.0 - min(fwidth(y),0.32), 1.0, abs(y));
                return half4(colour, edge * smoothstep(0.0,0.35,heat));
            }
            ENDHLSL
        }
    }
}
