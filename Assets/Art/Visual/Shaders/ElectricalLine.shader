Shader "Custom/ElectricLightning"
{
    Properties
    {
        _Color ("Hot core", Color) = (0.93, 1, 1, 1)
        _GlowColor ("Corona", Color) = (0.11, 0.86, 1, 1)
        _Ink ("Outline", Color) = (0.16, 0.09, 0.48, 1)
        _CoreWidth ("Core width", Range(0.04, 0.15)) = 0.078
        _Distortion ("Arc height", Range(0, 0.68)) = 0.56
        _NoiseScale ("Bends per jump", Range(3, 12)) = 7
        _NoiseSpeed ("Drawings per second", Range(1, 20)) = 10
        _GlowStrength ("Halo opacity", Range(0, 1)) = 0.45
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            float4 _Color, _GlowColor, _Ink;
            float _CoreWidth, _Distortion, _NoiseScale, _NoiseSpeed, _GlowStrength;

            struct Varyings
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 tint : COLOR;
            };

            Varyings vert(appdata_full v)
            {
                Varyings o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.tint = v.color;
                return o;
            }

            // Straight strokes between seeded bends, redrawn in discrete frames.
            float hash(float n)
            {
                n = frac(n * 0.1031);
                n *= n + 33.33;
                return frac(n * (n + n)) * 2.0 - 1.0;
            }

            float stroke(float x, float seed)
            {
                float k = floor(x) + seed;
                return lerp(hash(k), hash(k + 1.0), frac(x));
            }

            float band(float distance, float width, float feather)
            {
                return 1.0 - smoothstep(width - feather, width + feather, distance);
            }

            fixed4 frag(Varyings i) : SV_Target
            {
                float x = i.uv.x;
                float link = floor(x);
                float u = frac(x);
                float y = i.uv.y * 2.0 - 1.0;
                float frame = fmod(floor(_Time.y * _NoiseSpeed), 257.0);
                float seed = frame * 17.0 + link * 41.0;
                float edge = min(u, 1.0 - u);
                float pins = saturate(edge * 8.0);
                float cell = u * _NoiseScale;
                float coarse = stroke(cell, seed);
                // Bias alternating corners to keep even short links readable.
                float tooth = 1.0 - 4.0 * abs(frac(cell * 0.5) - 0.5);
                coarse = 0.58 * coarse + 0.42 * tooth * sign(hash(seed + 47.0));
                float fine = stroke(u * _NoiseScale * 2.55, seed + 83.0);
                float axis = pins * _Distortion * (0.91 * coarse + 0.22 * fine);

                // A fork splits at one corner and thins down before it rejoins.
                float mid = 0.50 + hash(seed + 5.0) * 0.17;
                float fork = saturate(1.0 - abs(u - mid) * 4.25);
                float forkMask = saturate(fork * 3.8);
                float branch = lerp(axis, sign(hash(seed + 9.0)) * 0.65 - fine * 0.18, fork);

                // A moving spark shows which way the chain travels.
                float charge = abs(frac((x - _Time.y * 2.25) * 0.5 + 0.5) - 0.5);
                float spark = 1.0 - smoothstep(0.0, 0.072, charge);
                float d = abs(y - axis);
                float split = abs(y - branch);
                float aa = clamp(fwidth(y) * 0.55, 0.016, 0.09);
                float width = _CoreWidth * (1.0 + 0.7 * spark);
                float core = band(d, width, aa);
                float rim = max(band(d, width + 0.069, aa), forkMask * band(split, 0.052, aa));
                float outline = max(band(d, width + 0.136, aa), forkMask * band(split, 0.112, aa));
                core = max(core, forkMask * band(split, 0.023, aa) * 0.8);
                float halo = saturate(1.0 - d * 1.29);
                halo *= halo * saturate((1.0 - abs(y)) * 5.0);

                float3 color = lerp(_GlowColor.rgb, _Ink.rgb, outline);
                color = lerp(color, _GlowColor.rgb, rim);
                color = lerp(color, _Color.rgb, core);
                float alpha = max(outline, halo * _GlowStrength);
                return fixed4(color, alpha * _Color.a) * i.tint;
            }
            ENDCG
        }
    }
}
