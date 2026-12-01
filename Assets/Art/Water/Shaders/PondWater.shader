Shader "Pond/Water"
{
    Properties
    {
        [MainTexture] [NoScaleOffset] _BaseMap ("Pond artwork", 2D) = "black" {}
        [NoScaleOffset] _DepthMap ("Pond height and boundary", 2D) = "white" {}
        [NoScaleOffset] _FoamMap ("Caustic pattern", 2D) = "black" {}
        _WaterLevel ("Water level", Range(0, 1)) = 0.6
        _ShallowColor ("Shallow water", Color) = (0.39, 0.75, 0.67, 1)
        _DeepColor ("Deep water", Color) = (0.12, 0.44, 0.50, 1)
        _ShoreWidth ("Shoreline width", Range(0.004, 0.2)) = 0.052
        _FoamScale ("Foam ripple frequency", Range(0.5, 8)) = 2.4
        _FoamStrength ("Foam strength", Range(0, 1)) = 1
        _FoamSpeed ("Caustic drift speed", Range(0, 2)) = 0.18
        _FoamColor ("Foam color", Color) = (1, 1, 1, 1)
        _PaleColor ("Shallow rim color", Color) = (0.74, 0.93, 0.98, 1)
        _CausticStrength ("Caustic strength", Range(0, 1)) = 0.72
        _CausticScale ("Caustic tiling", Range(0.5, 6)) = 1.05
        _WaveAmplitude ("Wave amplitude", Range(0, 0.8)) = 0.32
        _WaveSpeed ("Wave speed", Range(0, 2)) = 0.36
        _WaveFrequency ("Wave frequency", Range(4, 60)) = 14
        [ToggleUI] _UseArtwork ("Draw pond artwork", Range(0, 1)) = 1
        _ShoreOpacity ("Shallow water opacity", Range(0, 1)) = 0.60
        _WaterOpacity ("Deep water opacity", Range(0.2, 1)) = 0.92
        _OpenWaterGradient ("Open water depth gradient", Range(0, 1)) = 0
        [PerRendererData] _ToolRipple ("Tool ripple (center, progress, strength)", Vector) = (0.5, 0.5, 0, 0)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "Water"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_DepthMap);
            SAMPLER(sampler_DepthMap);
            TEXTURE2D(_FoamMap);
            SAMPLER(sampler_FoamMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _ShallowColor;
                float4 _DeepColor;
                float4 _FoamColor;
                float4 _PaleColor;
                float4 _ToolRipple;
                float _WaterLevel;
                float _ShoreWidth;
                float _FoamScale;
                float _FoamStrength;
                float _FoamSpeed;
                float _CausticStrength;
                float _CausticScale;
                float _WaveAmplitude;
                float _WaveSpeed;
                float _WaveFrequency;
                float _UseArtwork;
                float _ShoreOpacity;
                float _WaterOpacity;
                float _OpenWaterGradient;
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
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            float ShorelineMask(float2 uv, float2 radius)
            {
                float leftBottom = SAMPLE_TEXTURE2D_LOD(_DepthMap, sampler_DepthMap, uv - radius, 0).a;
                float rightTop = SAMPLE_TEXTURE2D_LOD(_DepthMap, sampler_DepthMap, uv + radius, 0).a;
                float leftTop = SAMPLE_TEXTURE2D_LOD(_DepthMap, sampler_DepthMap, uv + float2(-radius.x, radius.y), 0).a;
                float rightBottom = SAMPLE_TEXTURE2D_LOD(_DepthMap, sampler_DepthMap, uv + float2(radius.x, -radius.y), 0).a;
                return 1.0 - min(min(leftBottom, rightTop), min(leftTop, rightBottom));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float4 depthMap = SAMPLE_TEXTURE2D(_DepthMap, sampler_DepthMap, uv);

                // R contains the ten reference bands. GB preserves the height between them.
                float groundHeight = dot(depthMap.gb, float2(256.0 / 257.0, 1.0 / 257.0));
                float depth = _WaterLevel - groundHeight;

                float edge = max(0.0015, fwidth(depth) * 1.15);
                float coverage = smoothstep(-edge, edge, depth);
                float fullWater = smoothstep(0.995, 1.0, _WaterLevel);
                coverage = lerp(coverage, 1.0, fullWater);
                coverage *= depthMap.a * smoothstep(0.0, 0.009, _WaterLevel);

                // Daily mode's height map is flat offshore. Shade optical depth independently of coverage.
                float offshore = _OpenWaterGradient * smoothstep(0.05, 0.88, 1.0 - uv.y);
                float opticalDepth = depth + offshore * smoothstep(0.04, 0.28, depth);
                float depthMix = smoothstep(0.01, 0.86, opticalDepth);
                half3 water = lerp(_ShallowColor.rgb, _DeepColor.rgb, depthMix);

                float phase = _Time.y * _WaveSpeed;
                float2 waves = sin(float2(dot(uv, float2(0.85, 0.48)), dot(uv, float2(-0.24, 0.97)))
                    * _WaveFrequency + phase * float2(0.85, -0.63));
                half3 deepWash = lerp(_DeepColor.rgb * half3(0.78, 0.80, 0.98), water, 0.38);
                float wash = smoothstep(0.04, 0.42, waves.x * 0.48 + waves.y * 0.52);
                water = lerp(water, deepWash, wash * 0.66);

                // A single distorted pattern keeps the wide cyan ribbons connected.
                float2 drift = _Time.y * _FoamSpeed * float2(0.06, -0.035);
                float2 causticUv = (uv - 0.5) * _CausticScale + 0.5 + waves * 0.065 + drift;
                float pattern = SAMPLE_TEXTURE2D(_FoamMap, sampler_FoamMap, causticUv).r;
                float patternEdge = min(0.25, fwidth(pattern) * 0.65);
                float caustic = smoothstep(0.28 - patternEdge, 0.72 + patternEdge, pattern);
                float causticFade = smoothstep(0.025, 0.13, depth) * lerp(1.0, 0.65, depthMix);
                water = lerp(water, _PaleColor.rgb, caustic * causticFade * _CausticStrength);

                // Animate the width of the continuous crest and the cyan band beneath it.
                float ripple = sin(dot(uv, float2(21.0, -17.0)) * _FoamScale + waves.y * 1.6 - phase);
                float swell = waves.x * 0.4 + ripple * 0.6;
                float crestWidth = _ShoreWidth * (0.69 + swell * _WaveAmplitude);
                float crestEdge = max(0.003, min(edge, crestWidth * 0.45));
                float crest = 1.0 - smoothstep(crestWidth - crestEdge, crestWidth + crestEdge, depth);

                // At full water the alpha contour can meet deep texels directly beside some rocks.
                float2 uvPerPixel = fwidth(uv);
                float2 radius = float2(1.0, uvPerPixel.y / max(uvPerPixel.x, 0.00001));
                radius *= crestWidth * 0.28;
                if (fullWater > 0.0 && coverage > 0.0)
                    crest = max(crest, fullWater * ShorelineMask(uv, radius));

                float rimWidth = crestWidth + _ShoreWidth * (0.90 + swell * 0.2);
                float rim = 1.0 - smoothstep(rimWidth * 0.72, rimWidth * 1.3, depth);
                water = lerp(water, _PaleColor.rgb, rim * 0.88);
                float foam = crest * _FoamStrength;
                if (_ToolRipple.w > 0.0)
                {
                    float aspect = uvPerPixel.x / max(uvPerPixel.y, 0.00001);
                    float rippleDistance = length((uv - _ToolRipple.xy) * float2(1.0, aspect));
                    float progress = _ToolRipple.z;
                    float waveRadius = lerp(0.025, 0.79, progress);
                    float front = 1.0 - smoothstep(0.006, 0.028, abs(rippleDistance - waveRadius));
                    float trail = 1.0 - smoothstep(0.004, 0.019, abs(rippleDistance - waveRadius + 0.064));
                    float envelope = smoothstep(0.0, 0.16, progress) * (1.0 - smoothstep(0.27, 1.0, progress));
                    float highlight = saturate(front + trail * 0.45) * envelope * _ToolRipple.w;
                    water = lerp(water, _PaleColor.rgb, highlight * 0.84);
                    foam = max(foam, highlight * 0.6);
                }

                float bottomWarp = coverage * smoothstep(0.025, 0.13, depth) * (1.0 - depthMix * 0.65);
                half4 artwork = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap,
                    uv + waves * (0.008 * _WaveAmplitude * bottomWarp));
                half artworkAlpha = artwork.a * _UseArtwork;
                float waterOpacity = lerp(_ShoreOpacity, _WaterOpacity, smoothstep(0.01, 0.46, opticalDepth));
                waterOpacity = lerp(waterOpacity, 1.0, rim * 0.64);
                half waterAlpha = coverage * lerp(waterOpacity, 1.0, foam);
                half3 waterRgb = coverage * lerp(water * waterOpacity, _FoamColor.rgb, foam);
                half retainedArtwork = artworkAlpha * (1.0 - waterAlpha);
                return half4(waterRgb + artwork.rgb * retainedArtwork, waterAlpha + retainedArtwork);
            }
            ENDHLSL
        }
    }
}
