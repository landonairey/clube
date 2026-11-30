using UnityEngine;

namespace Clube.Core
{
    /// <summary>
    /// Low-poly bows, arrows and arrowheads (GL904), coloured by vertex: the bow held and on the ground, the arrow's
    /// inventory icon (and the arrow in flight, GL905), the arrowhead's icon. All stand along +Y; their parts are in the
    /// colours given (a bow's wood, an arrow's shaft and tip), so one builder serves every species and metal.
    /// </summary>
    public static class ArcheryMeshes
    {
        private static readonly Vector2 WoodGrain = new Vector2(LowPolyMeshBuilder.WoodSurface, 0f);
        private static readonly Color Bowstring = new Color(0.86f, 0.82f, 0.7f);
        private static readonly Color Grip = new Color(0.36f, 0.24f, 0.14f);
        private static readonly Color Feather = new Color(0.9f, 0.88f, 0.84f);
        private static readonly Color Binding = new Color(0.55f, 0.45f, 0.3f);

        /// <summary>Bow length, tip to tip, in metres.</summary>
        public const float BowLength = 1.2f;

        /// <summary>Arrow length, nock to point, in metres.</summary>
        public const float ArrowLength = 0.7f;

        // How far the limb tips bend back toward the string side (-Z).
        private const float BowBend = 0.11f;

        /// <summary>
        /// A bow with its grip at the origin, limbs up and down along Y, bending back toward -Z (the archer) at the tips,
        /// and the string straight between them; the belly faces +Z.
        /// </summary>
        public static void AddBow(LowPolyMeshBuilder model, Color wood)
        {
            float half = BowLength * 0.5f;
            const int Segments = 6;
            model.Surface = WoodGrain;
            for (int i = 0; i < Segments; i++)
            {
                float t0 = (float)i / Segments * 2f - 1f, t1 = (float)(i + 1) / Segments * 2f - 1f;
                Vector3 a = LimbPoint(t0, half), b = LimbPoint(t1, half);
                model.Prism(a, b, LimbRadius(t0), LimbRadius(t1), 5, i % 2 == 0 ? wood : Shade(wood, 0.93f));
            }
            model.Surface = Vector2.zero;
            // The leather wrap of the grip, and the string.
            model.Prism(new Vector3(0f, -0.065f, 0f), new Vector3(0f, 0.065f, 0f), 0.026f, 0.026f, 6, Grip);
            Vector3 top = LimbPoint(1f, half), bottom = LimbPoint(-1f, half);
            model.Prism(bottom + new Vector3(0f, 0.01f, -0.006f), top + new Vector3(0f, -0.01f, -0.006f), 0.0035f, 0.0035f, 3, Bowstring);
            // The nocks: a little knob of horn at each tip.
            model.Prism(top + new Vector3(0f, -0.02f, 0f), top + new Vector3(0f, 0.012f, 0f), 0.009f, 0.005f, 4, Shade(wood, 0.6f));
            model.Prism(bottom + new Vector3(0f, 0.02f, 0f), bottom + new Vector3(0f, -0.012f, 0f), 0.009f, 0.005f, 4, Shade(wood, 0.6f));
        }

        // A point on the bow's centre line, t from -1 (bottom tip) to 1 (top tip).
        private static Vector3 LimbPoint(float t, float half)
        {
            return new Vector3(0f, t * half, -BowBend * t * t);
        }

        // Thick at the grip, tapering to the tips.
        private static float LimbRadius(float t)
        {
            return Mathf.Lerp(0.021f, 0.009f, Mathf.Abs(t));
        }

        /// <summary>
        /// An arrow from its nock at the origin to its point at <see cref="ArrowLength"/> up +Y: a thin shaft in the
        /// shaft's colour, three feathers at the back, and the tip: a bound arrowhead, or for a plain arrow the shaft's own
        /// end sharpened and fire-darkened.
        /// </summary>
        public static void AddArrow(LowPolyMeshBuilder model, Color shaft, Color tip, bool plain)
        {
            const float Radius = 0.0065f;
            float shaftTop = plain ? ArrowLength - 0.05f : ArrowLength - 0.04f;
            model.Surface = WoodGrain;
            model.Prism(Vector3.zero, new Vector3(0f, shaftTop, 0f), Radius, Radius, 5, shaft);
            model.Surface = Vector2.zero;
            // Fletching: three vanes round the back, each a flat triangle standing off the shaft.
            for (int i = 0; i < 3; i++)
            {
                float around = i * Mathf.PI * 2f / 3f;
                var outward = new Vector3(Mathf.Cos(around), 0f, Mathf.Sin(around));
                Vector3 foot = new Vector3(0f, 0.03f, 0f), head = new Vector3(0f, 0.15f, 0f);
                model.Triangle(foot + outward * Radius, head + outward * Radius, foot + outward * 0.03f, (foot + head) * 0.5f, i == 0 ? Shade(Feather, 0.8f) : Feather);
                model.Triangle(foot + outward * Radius, foot + outward * 0.03f, head + outward * Radius, (foot + head) * 0.5f, i == 0 ? Shade(Feather, 0.8f) : Feather);
            }
            model.Prism(new Vector3(0f, -0.006f, 0f), new Vector3(0f, 0.012f, 0f), Radius * 1.2f, Radius * 1.2f, 5, Shade(shaft, 0.7f));
            if (plain)
            {
                model.Prism(new Vector3(0f, shaftTop, 0f), new Vector3(0f, ArrowLength, 0f), Radius, 0.0008f, 5, tip);
                return;
            }
            model.Prism(new Vector3(0f, shaftTop - 0.03f, 0f), new Vector3(0f, shaftTop + 0.005f, 0f), Radius * 1.25f, Radius * 1.25f, 5, Binding);
            AddArrowheadAt(model, new Vector3(0f, shaftTop, 0f), 0.045f, tip);
        }

        /// <summary>A loose arrowhead (its icon), standing point up from its base at the origin, <paramref name="length"/> long.</summary>
        public static void AddArrowhead(LowPolyMeshBuilder model, Color tip, float length = 0.8f)
        {
            AddArrowheadAt(model, Vector3.zero, length, tip);
        }

        // A flat, leaf-shaped point with barbs: two faces meeting in a ridge, from a short tang at its base.
        private static void AddArrowheadAt(LowPolyMeshBuilder model, Vector3 foot, float length, Color tip)
        {
            float width = length * 0.42f, thick = length * 0.09f;
            Vector3 point = foot + Vector3.up * length;
            Vector3 left = foot + new Vector3(-width * 0.5f, length * 0.12f, 0f), right = foot + new Vector3(width * 0.5f, length * 0.12f, 0f);
            Vector3 front = foot + new Vector3(0f, length * 0.3f, thick), back = foot + new Vector3(0f, length * 0.3f, -thick);
            Vector3 tang = foot + new Vector3(0f, length * 0.2f, 0f);
            Vector3 middle = foot + Vector3.up * length * 0.35f;
            Color lit = Shade(tip, 1.12f), dark = Shade(tip, 0.82f);
            model.Triangle(point, left, front, middle, lit);
            model.Triangle(point, front, right, middle, tip);
            model.Triangle(point, right, back, middle, dark);
            model.Triangle(point, back, left, middle, Shade(tip, 0.92f));
            model.Triangle(tang, front, left, middle, dark);
            model.Triangle(tang, right, front, middle, Shade(tip, 0.75f));
            model.Triangle(tang, back, right, middle, Shade(tip, 0.7f));
            model.Triangle(tang, left, back, middle, Shade(tip, 0.78f));
            // The socket the shaft goes into.
            model.Prism(foot, tang, thick * 0.7f, thick * 0.9f, 5, Shade(tip, 0.7f));
        }

        private static Color Shade(Color color, float by)
        {
            return new Color(color.r * by, color.g * by, color.b * by, color.a);
        }
    }
}
