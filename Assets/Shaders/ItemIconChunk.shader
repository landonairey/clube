// A chunk of a terrain material for an inventory icon (GL612): the material's terrain texture laid on by the three
// axes (the lump has no UVs), times the vertex colour and a tint, lit as held items are. Only ever drawn by the
// editor's icon renderer, never in the world, so it has no shadow or depth passes.
Shader "Clube/ItemIconChunk"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Tiling ("Texture repeats across one unit", Float) = 1
        _Vivid ("Colour and contrast push", Range(0, 1)) = 0
        _Gloss ("Shine, as the terrain draws it (GL954)", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Tiling;
                float _Vivid;
                float _Gloss;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
                float3 normalOS : TEXCOORD2;
                float3 positionWS : TEXCOORD3;
                half4 color : COLOR;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionOS = input.positionOS.xyz;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.normalOS = input.normalOS;
                output.color = input.color * _Tint;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float3 p = input.positionOS * _Tiling;
                float3 weight = pow(abs(normalize(input.normalOS)), 4.0);
                weight /= weight.x + weight.y + weight.z;
                half3 albedo = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, p.zy).rgb * weight.x
                    + SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, p.xz).rgb * weight.y
                    + SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, p.xy).rgb * weight.z;
                // Pushed apart from its own grey and from mid-grey, so flecks stand out at the size of a slot.
                half grey = dot(albedo, half3(0.3, 0.59, 0.11));
                albedo = saturate(lerp(half3(grey, grey, grey), albedo, 1.0 + 0.9 * _Vivid));
                albedo = saturate((albedo - 0.4) * (1.0 + 0.25 * _Vivid) + 0.4);
                float3 normalWS = normalize(input.normalWS);
                Light mainLight = GetMainLight();
                half3 light = mainLight.color * (saturate(dot(normalWS, mainLight.direction)) * 0.8 + 0.2) + SampleSH(normalWS);
                // GL954: shine as the terrain draws it, as HeldItem.shader does: a sheen and glinting flecks, not brightened.
                albedo *= input.color.rgb;
                float3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float3 halfway = normalize(mainLight.direction + view);
                half3 lit = mainLight.color * saturate(dot(normalWS, mainLight.direction));
                half sheen = pow(saturate(dot(normalWS, halfway)), 24.0) * 1.6;
                float3 cell = floor(p * 56.0);
                float h = frac(sin(dot(cell, float3(12.9898, 78.233, 37.719))) * 43758.5453);
                float3 tilt = frac(sin(cell.yzx * float3(91.7, 47.3, 13.1) + h * 31.0) * 4375.85) - 0.5;
                float3 fleck = normalize(normalWS + tilt * 0.9);
                half glint = step(0.55, h) * pow(saturate(dot(fleck, halfway)), 140.0) * 5.0;
                half3 gleam = _Gloss * (lit * (albedo * sheen + glint * half3(1.0, 0.95, 0.75)) + SampleSH(normalWS) * step(0.9, h) * 0.6);
                return half4(albedo * light + gleam, 1.0);
            }
            ENDHLSL
        }
    }
}
