Shader "Pond/Fish Surface"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite texture", 2D) = "white" {}
        [HideInInspector] _Color ("Tint", Color) = (1, 1, 1, 1)
        [HideInInspector] _RendererColor ("Renderer tint", Color) = (1, 1, 1, 1)
        [PerRendererData] _FishSurface ("Body size, phase and outer reflection", Vector) = (1, 0, 0, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "CanUseSpriteAtlas" = "True"
            "DisableBatching" = "True"
        }
        Blend One OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _RendererColor;
                float4 _FishSurface;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 surfacePosition : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.color = input.color * _Color * _RendererColor;
                output.uv = input.uv;

                // The contact line keeps its world direction when the fish turns.
                float3x3 objectToWorld = (float3x3)GetObjectToWorldMatrix();
                float bodySize = length(mul(objectToWorld, float3(1.0, 0.0, 0.0))) * _FishSurface.x;
                output.surfacePosition = mul(objectToWorld, input.positionOS).xy / max(0.001, bodySize);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 sprite = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                half4 fish = sprite * input.color;
                float seed = _FishSurface.y;
                float phase = _Time.y * 1.1 + seed * TWO_PI;
                float slope = (frac(seed * 3.73) - 0.5) * 0.78;
                float2 direction = normalize(float2(1.0, slope));
                float x = dot(input.surfacePosition, direction);
                float y = dot(input.surfacePosition, float2(-direction.y, direction.x));
                float waterline = 0.26 * x * x + sin(x * 11.0 + phase) * 0.027
                    + (frac(seed * 6.91) - 0.5) * 0.13;
                float distanceToSurface = y - waterline;

                // Blend the water tint gradually through the body to preserve its painted shading.
                float submerged = 1.0 - smoothstep(-0.22, 0.12, distanceToSurface);
                half3 submergedColor = lerp(fish.rgb * half3(0.83, 0.92, 0.97), half3(0.18, 0.52, 0.58), 0.09);
                fish.rgb = lerp(fish.rgb, submergedColor, submerged);

                // Follow the silhouette where the fish meets the water.
                float outline = saturate(fwidth(sprite.a) * 1.7) * smoothstep(0.14, 0.72, sprite.a);
                float contact = 1.0 - smoothstep(0.024, 0.14, abs(distanceToSurface + 0.028));
                float shimmer = 0.52 + 0.48 * smoothstep(-0.5, 0.8, sin(x * 14.0 + phase));
                half3 reflection = half3(0.83, 0.96, 1.0);
                fish.rgb = lerp(fish.rgb, reflection, outline * contact * shimmer * 0.43);

                // Let the reflection extend a few pixels into the water where the texture has room.
                float2 gradient = float2(ddx(y), ddy(y));
                float2 uvStep = (ddx(input.uv) * gradient.x + ddy(input.uv) * gradient.y)
                    / max(0.00001, length(gradient));
                half nearbyAlpha = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex,
                    input.uv + uvStep * (2.6 * _FishSurface.z)).a;
                half outer = saturate(nearbyAlpha - sprite.a) * contact * shimmer * 0.64;
                half outerAlpha = outer * input.color.a * (1.0 - fish.a);
                return half4(fish.rgb * fish.a + reflection * outerAlpha, fish.a + outerAlpha);
            }
            ENDHLSL
        }
    }
}
