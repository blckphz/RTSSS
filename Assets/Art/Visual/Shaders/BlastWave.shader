// Blast wave: a see-through shock ring that bends what is behind it, with
// a heat-haze shimmer inside it, like air over something very hot.
//
// It reads the picture behind it from the 2D renderer's Camera Sorting
// Layer Texture, so:
//   - Renderer2D asset: Camera Sorting Layer Texture on, bound to Default.
//   - The ring draws on the "Distortion" sorting layer (above Default).
// BlastWave.cs spawns and animates it (_Progress and _Fade).
Shader "Custom/BlastWave"
{
    Properties
    {
        _Progress ("Ring position (0 centre, 1 edge)", Range(0, 1)) = 0.5
        _Fade ("Fade (1 fresh, 0 gone)", Range(0, 1)) = 1
        _Strength ("Strength", Range(0, 3)) = 1
        _RingDistortion ("Ring bend", Range(0, 0.05)) = 0.014
        _RingWidth ("Ring width", Range(0.02, 0.5)) = 0.16
        _HazeDistortion ("Heat haze", Range(0, 0.01)) = 0.0025
        _HazeScale ("Haze ripples", Range(5, 120)) = 42
        _HazeSpeed ("Haze speed", Range(0, 30)) = 11
        _EdgeTint ("Ring glow (alpha = amount)", Color) = (1, 0.86, 0.62, 0.18)
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_CameraSortingLayerTexture);
            SAMPLER(sampler_CameraSortingLayerTexture);

            CBUFFER_START(UnityPerMaterial)
                float _Progress;
                float _Fade;
                float _Strength;
                float _RingDistortion;
                float _RingWidth;
                float _HazeDistortion;
                float _HazeScale;
                float _HazeSpeed;
                float4 _EdgeTint;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.screenPos = ComputeScreenPos(output.positionCS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float2 fromCentre = input.uv - 0.5;
                float len = length(fromCentre);
                float d = len * 2.0;                 // 0 centre, 1 quad edge

                clip(1.0 - d);

                float2 dir = fromCentre / max(len, 1e-4);
                float edgeFade = saturate((1.0 - d) * 6.0);
                float fade = _Fade * _Fade;

                // The ring: a smooth bump around the wave front that bends
                // the picture outward, like a lens.
                float ring = saturate(1.0 - abs(d - _Progress) / _RingWidth);
                ring = ring * ring * (3.0 - 2.0 * ring);

                float2 offset = -dir * ring * _RingDistortion * _Strength * fade;

                // Heat haze behind the front: a fine moving wobble.
                float inside = saturate(1.0 - d / max(_Progress, 1e-3));
                float t = _Time.y * _HazeSpeed;
                float2 haze = float2(
                    sin(input.uv.y * _HazeScale + t),
                    cos(input.uv.x * _HazeScale * 0.8 - t * 1.3));

                offset += haze * _HazeDistortion * _Strength * inside * _Fade;
                offset *= edgeFade;

                float2 screenUV = input.screenPos.xy / input.screenPos.w + offset;

                half4 colour = SAMPLE_TEXTURE2D(
                    _CameraSortingLayerTexture,
                    sampler_CameraSortingLayerTexture,
                    screenUV);

                colour.rgb += _EdgeTint.rgb * _EdgeTint.a * ring * fade;

                // Only where it bends something: no visible square.
                float mask = saturate(ring * 3.0 + inside) * edgeFade * saturate(_Fade * 4.0);

                return half4(colour.rgb, mask);
            }
            ENDHLSL
        }
    }
}
