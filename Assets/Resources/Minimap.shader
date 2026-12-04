// The minimap as a hand-sketched map in the journals' look (GL980), drawn from the base map's textures
// (MinimapBaseMap): the terrain's colours washed onto paper, elevation lines every _ContourInterval metres (every
// fourth heavier), waterways washed and outlined in blue as the seed previewer draws its shore, outlines of trees,
// bushes, boulders, exposed ore and building footprints in their own inks, and a dashed outline round town ground.
// Lines wobble a little and the paper has grain, so it reads as drawn by hand. Brightened by a gamma after dark
// (GL928). It clips to the RectMask2D round the map, which cuts off the corners of the turning picture (GL927).
Shader "Clube/Minimap"
{
    Properties
    {
        [PerRendererData] _MainTex ("Heights (r)", 2D) = "black" {}
        _GroundTex ("Ground colour (rgb) and water (a)", 2D) = "black" {}
        _FeatureTex ("Features (r) and town (g)", 2D) = "black" {}
        _Cells ("Base map columns a side", Float) = 176
        _Detail ("Feature cells per column", Float) = 2
        _CellSize ("Metres a column", Float) = 1
        _ContourInterval ("Metres between elevation lines", Float) = 3.75
        _TerrainShare ("How much of the terrain's colour shows on the paper", Range(0, 1)) = 0.55
        _Gamma ("Gamma boost", Range(1, 4)) = 1
        _Paper ("Paper", Color) = (0.91, 0.87, 0.77, 1)
        _Ink ("Elevation ink", Color) = (0.38, 0.27, 0.17, 1)
        _WaterWash ("Water wash", Color) = (0.55, 0.71, 0.80, 1)
        _ShoreInk ("Shore ink", Color) = (0.17, 0.29, 0.43, 1)
        _TreeInk ("Tree ink", Color) = (0.13, 0.30, 0.13, 1)
        _BushInk ("Bush ink", Color) = (0.30, 0.46, 0.15, 1)
        _BoulderInk ("Boulder ink", Color) = (0.30, 0.28, 0.27, 1)
        _OreInk ("Ore ink", Color) = (0.72, 0.33, 0.08, 1)
        _BuildingInk ("Building ink", Color) = (0.24, 0.14, 0.08, 1)
        _TownInk ("Town ink", Color) = (0.50, 0.18, 0.10, 1)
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
            #pragma target 3.0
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
            sampler2D _GroundTex;
            sampler2D _FeatureTex;
            float4 _MainTex_ST;
            float4 _ClipRect;
            float _Cells, _Detail, _CellSize, _ContourInterval, _TerrainShare, _Gamma;
            fixed4 _Paper, _Ink, _WaterWash, _ShoreInk, _TreeInk, _BushInk, _BoulderInk, _OreInk, _BuildingInk, _TownInk;

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.color = input.color;
                // The RawImage's uvRect picks the part of the base map round the player.
                output.uv = input.uv;
                output.local = input.vertex;
                return output;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash(i), b = Hash(i + float2(1, 0)), c = Hash(i + float2(0, 1)), d = Hash(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            // A line about `width` pixels wide where `value` crosses a whole number.
            float LineAt(float value, float width)
            {
                float distance = abs(frac(value + 0.5) - 0.5) / max(fwidth(value), 1e-5);
                return 1.0 - smoothstep(width * 0.5, width * 0.5 + 1.0, distance);
            }

            int FeatureAt(float2 uv)
            {
                return (int)round(tex2D(_FeatureTex, uv).r * 255.0);
            }

            fixed3 InkOf(int feature)
            {
                if (feature == 1) return _TreeInk.rgb;
                if (feature == 2) return _BushInk.rgb;
                if (feature == 3) return _BoulderInk.rgb;
                if (feature == 4) return _OreInk.rgb;
                return _BuildingInk.rgb;
            }

            fixed4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float2 metres = uv * _Cells * _CellSize;
                // A hand's wobble: the lines drift up to about half a metre over a few metres.
                float2 wobble = float2(Noise(metres * 0.3), Noise(metres * 0.3 + 31.7)) - 0.5;
                float2 drawn = uv + wobble * (0.9 / (_Cells * _CellSize));

                // Paper with grain, and the terrain's colour washed onto it.
                float grain = Noise(metres * 4.0) * 0.6 + Noise(metres * 0.7) * 0.4;
                fixed3 paper = _Paper.rgb * (0.93 + 0.07 * grain);
                fixed4 groundSample = tex2D(_GroundTex, drawn);
                int here = FeatureAt(drawn);
                // GL993: ground not loaded yet is washed in its plain ground colour like the rest, not left as bare
                // paper: those pale patches drifted over the map as chunks streamed in and read as clouds.
                fixed3 colour = lerp(paper, groundSample.rgb * (0.9 + 0.2 * grain), _TerrainShare);

                // Elevation lines.
                float height = tex2D(_MainTex, drawn).r;
                float contour = height / max(_ContourInterval, 0.1);
                float indexLine = LineAt(contour / 4.0, 1.6);
                float minorLine = LineAt(contour, 0.8);
                float contours = max(indexLine, minorLine * 0.7);

                // Water: a blue wash, its shore a blue line.
                float water = groundSample.a;
                float wet = smoothstep(0.015, 0.05, water);
                colour = lerp(colour, _WaterWash.rgb * (0.95 + 0.1 * grain), wet * 0.85);
                contours *= 1.0 - wet;
                colour = lerp(colour, _Ink.rgb, contours * 0.75);
                float edgeWater = 1.0 - smoothstep(0.0, 1.5, abs(water - 0.03) / max(fwidth(water), 1e-5));
                colour = lerp(colour, _ShoreInk.rgb, saturate(edgeWater) * 0.95);

                // Outlines of what stands there: where a feature meets something else.
                float texel = 1.0 / (_Cells * _Detail);
                int east = FeatureAt(drawn + float2(texel, 0));
                int west = FeatureAt(drawn - float2(texel, 0));
                int north = FeatureAt(drawn + float2(0, texel));
                int south = FeatureAt(drawn - float2(0, texel));
                if (here > 0 && here < 6)
                {
                    fixed3 ink = InkOf(here);
                    // A light wash inside, hatched for buildings and boulders, dotted for ore.
                    float hatch = LineAt((metres.x + metres.y) * 1.2, 0.9);
                    float dots = step(0.82, Hash(floor(metres * 2.0)));
                    float fill = here == 5 ? 0.25 + 0.45 * hatch : here == 3 ? 0.2 + 0.35 * hatch : here == 4 ? 0.3 + 0.6 * dots : 0.22;
                    colour = lerp(colour, ink, fill);
                    if (east != here || west != here || north != here || south != here)
                    {
                        colour = lerp(colour, ink, 0.92);
                    }
                }

                // Town ground: a dashed line round it.
                float town = tex2D(_FeatureTex, drawn).g;
                float townEdge = 0.0;
                if (town > 0.5)
                {
                    float out1 = tex2D(_FeatureTex, drawn + float2(texel, 0)).g + tex2D(_FeatureTex, drawn - float2(texel, 0)).g
                        + tex2D(_FeatureTex, drawn + float2(0, texel)).g + tex2D(_FeatureTex, drawn - float2(0, texel)).g;
                    townEdge = out1 < 3.5 ? 1.0 : 0.0;
                    colour = lerp(colour, _TownInk.rgb, 0.06);
                }
                float dash = step(0.45, frac((metres.x + metres.y) * 0.25));
                colour = lerp(colour, _TownInk.rgb, townEdge * dash * 0.9);

                colour = pow(saturate(colour), 1.0 / max(_Gamma, 1.0));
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
