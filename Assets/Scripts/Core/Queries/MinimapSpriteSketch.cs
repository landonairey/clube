using System;
using UnityEngine;

namespace Clube.Core
{
    /// <summary>
    /// GL981: the minimap's moving sprites painted as small ink sketches, in the journals' look. A shape is a signed
    /// distance (negative inside) over a square from -1 to 1, its top (+y) the way the thing faces; it is painted as an
    /// ink outline with a hand's wobble round a pale fill, which the map tints per kind (the ink stays dark under a tint).
    /// </summary>
    public static class MinimapSpriteSketch
    {
        /// <summary>The journals' ink.</summary>
        public static readonly Color32 Ink = new Color32(26, 26, 41, 255);

        /// <summary>The outline's width, in the shape's units (2 across the picture).</summary>
        public const float InkWidth = 0.18f;

        private const float FillAlpha = 0.92f;
        private const float Wobble = 0.014f;

        /// <summary>Paints <paramref name="shape"/> into <paramref name="side"/> x <paramref name="side"/> pixels, bottom row first.</summary>
        public static Color32[] Paint(Func<Vector2, float> shape, int side, int seed)
        {
            var pixels = new Color32[side * side];
            float pixel = 2f / side;
            float phase = seed * 1.7f;
            for (int y = 0; y < side; y++)
            {
                for (int x = 0; x < side; x++)
                {
                    var p = new Vector2((x + 0.5f) * pixel - 1f, (y + 0.5f) * pixel - 1f);
                    float angle = Mathf.Atan2(p.y, p.x);
                    // The hand's wobble: the line drifts a little in and out round the shape.
                    float d = shape(p) + Wobble * (Mathf.Sin(angle * 3f + phase) + 0.5f * Mathf.Sin(angle * 7f + phase * 2.3f));
                    float ink = Mathf.Clamp01((InkWidth * 0.5f - Mathf.Abs(d)) / pixel + 0.5f);
                    float fill = Mathf.Clamp01(-d / pixel + 0.5f);
                    float alpha = Mathf.Max(fill * FillAlpha, ink);
                    pixels[y * side + x] = new Color32(
                        (byte)Mathf.RoundToInt(Mathf.Lerp(255f, Ink.r, ink)),
                        (byte)Mathf.RoundToInt(Mathf.Lerp(255f, Ink.g, ink)),
                        (byte)Mathf.RoundToInt(Mathf.Lerp(255f, Ink.b, ink)),
                        (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }
            return pixels;
        }

        /// <summary>A disc.</summary>
        public static float Circle(Vector2 p, Vector2 centre, float radius)
        {
            return (p - centre).magnitude - radius;
        }

        /// <summary>An oval (a close distance, good enough to draw by).</summary>
        public static float Oval(Vector2 p, Vector2 centre, Vector2 radii)
        {
            Vector2 q = p - centre;
            return (new Vector2(q.x / radii.x, q.y / radii.y).magnitude - 1f) * Mathf.Min(radii.x, radii.y);
        }

        /// <summary>A box of half sizes <paramref name="half"/>.</summary>
        public static float Box(Vector2 p, Vector2 centre, Vector2 half)
        {
            Vector2 q = new Vector2(Mathf.Abs(p.x - centre.x) - half.x, Mathf.Abs(p.y - centre.y) - half.y);
            return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f);
        }

        /// <summary>A person from above: shoulders and a head.</summary>
        public static float Person(Vector2 p)
        {
            return Mathf.Min(Oval(p, new Vector2(0f, -0.22f), new Vector2(0.62f, 0.3f)), Circle(p, new Vector2(0f, 0.32f), 0.27f));
        }

        /// <summary>A person on foot with a pack on their back.</summary>
        public static float Porter(Vector2 p)
        {
            return Mathf.Min(Person(p + new Vector2(0f, -0.15f)), Box(p, new Vector2(0f, -0.5f), new Vector2(0.38f, 0.24f)));
        }

        /// <summary>A four-footed animal from above: a body, a head ahead of it.</summary>
        public static float Animal(Vector2 p)
        {
            float body = Oval(p, new Vector2(0f, -0.15f), new Vector2(0.36f, 0.6f));
            float head = Circle(p, new Vector2(0f, 0.6f), 0.22f);
            return Mathf.Min(body, head);
        }

        /// <summary>A wagon from above: its bed, four wheels and the shaft out front.</summary>
        public static float Wagon(Vector2 p)
        {
            float bed = Box(p, new Vector2(0f, -0.2f), new Vector2(0.4f, 0.55f));
            Vector2 wheel = new Vector2(Mathf.Abs(p.x), p.y);
            float wheels = Mathf.Min(Box(wheel, new Vector2(0.52f, -0.55f), new Vector2(0.09f, 0.17f)),
                Box(wheel, new Vector2(0.52f, 0.15f), new Vector2(0.09f, 0.17f)));
            float shaft = Box(p, new Vector2(0f, 0.58f), new Vector2(0.06f, 0.24f));
            return Mathf.Min(bed, Mathf.Min(wheels, shaft));
        }

        /// <summary>A boat from above: a hull pointed at the bow, square at the stern.</summary>
        public static float Boat(Vector2 p)
        {
            float hull = Mathf.Max(Circle(p, new Vector2(-0.75f, 0f), 1.12f), Circle(p, new Vector2(0.75f, 0f), 1.12f));
            return Mathf.Max(hull, -(p.y + 0.6f));
        }
    }
}
