// The minimap's picture on the HUD (Minimap): the camera's texture, brightened by a gamma after dark (GL928). It clips to
// the RectMask2D round the map, which cuts off the corners of the turning picture (GL927).
Shader "Clube/Minimap"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "black" {}
        _Gamma ("Gamma boost", Range(1, 4)) = 1
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct Attributes
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 local : TEXCOORD1;
            };

            sampler2D _MainTex;
            float4 _ClipRect;
            float _Gamma;

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.color = input.color;
                output.uv = input.uv;
                output.local = input.vertex;
                return output;
            }

            fixed4 Frag(Varyings input) : SV_Target
            {
                float3 colour = tex2D(_MainTex, input.uv).rgb;
                colour = pow(saturate(colour), 1.0 / max(_Gamma, 1.0));
                // The camera's alpha is not coverage: the map is opaque.
                fixed4 result = fixed4(colour, 1.0) * input.color;
                #ifdef UNITY_UI_CLIP_RECT
                result.a *= UnityGet2DClipping(input.local.xy, _ClipRect);
                #endif
                return result;
            }
            ENDCG
        }
    }
}
