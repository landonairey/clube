using Clube.Core;
using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// A board nailed flat to a wall in the road signposts' design (GL990: the tutorial's bed, rules and tool shed signs
    /// "follow the same design as the road signs"): the <see cref="Signpost"/> boards' light wood in planks a hand's width
    /// high, each a little off level and off shade, iron nail heads at their ends, and the signposts' dark ink lettering
    /// in the game's typeface. The board is cut to fit its words (or to a least size, for words written later). One
    /// low-poly mesh in vertex colours; no collider (it lies on a wall).
    /// </summary>
    public static class WallSign
    {
        private const float PlankHeight = 0.2f;
        private const float Thickness = 0.045f;
        private const float Margin = 0.14f;

        /// <summary>
        /// Builds the sign under <paramref name="parent"/>, centred at <paramref name="at"/> (local), its face looking along
        /// the parent's +z turned by <paramref name="yaw"/>, and returns its words (to rewrite later, as the bunk's name).
        /// </summary>
        /// <param name="minSize">The least width and height of the board, in metres.</param>
        public static TextMesh Build(Transform parent, string name, string words, Vector3 at, float yaw, float letterSize, Vector2 minSize,
            Material material, Material textMaterial, int seed)
        {
            var random = new System.Random(seed);
            float F() => (float)random.NextDouble();
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = at;
            root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

            int lines = string.IsNullOrEmpty(words) ? 1 : words.Split('\n').Length;
            // A TextMesh line is about fontSize (64) x characterSize x 0.1 high, and a little more between lines.
            float textHeight = lines * 64f * letterSize * 0.1f * 1.15f;
            float width = Mathf.Max(minSize.x, Signpost.TextWidth(words ?? "", letterSize) * 1.05f + 2f * Margin);
            int planks = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(minSize.y, textHeight + Margin) / PlankHeight));
            float height = planks * PlankHeight;

            var mesh = new LowPolyMeshBuilder();
            Color iron = new Color(0.2f, 0.2f, 0.22f);
            float faceZ = Thickness * 0.5f + 0.004f;
            for (int p = 0; p < planks; p++)
            {
                // Nailed on by hand: each plank a little off level, a little longer or shorter, its own shade.
                float y = height * 0.5f - (p + 0.5f) * PlankHeight;
                Quaternion tilt = Quaternion.Euler(0f, 0f, (F() - 0.5f) * 1.6f);
                float length = width + (F() - 0.5f) * 0.06f;
                Color wood = Signpost.BoardWood * (0.8f + 0.25f * F());
                wood.a = 1f;
                mesh.Placement = Matrix4x4.TRS(new Vector3((F() - 0.5f) * 0.03f, y, 0f), tilt, Vector3.one);
                mesh.Box(Vector3.zero, new Vector3(length, PlankHeight - 0.012f, Thickness), Quaternion.identity, wood);
                for (int end = -1; end <= 1; end += 2)
                {
                    mesh.Box(new Vector3(end * (length * 0.5f - 0.07f), 0f, faceZ), new Vector3(0.022f, 0.022f, 0.008f), Quaternion.identity, iron);
                }
            }
            mesh.Placement = Matrix4x4.identity;
            // Two battens behind the planks hold them together.
            Color batten = Signpost.BoardWood * 0.7f;
            batten.a = 1f;
            for (int side = -1; side <= 1; side += 2)
            {
                mesh.Box(new Vector3(side * width * 0.3f, 0f, -Thickness), new Vector3(0.07f, height - 0.04f, Thickness), Quaternion.identity, batten);
            }
            root.AddComponent<MeshFilter>().sharedMesh = mesh.Make(name);
            root.AddComponent<MeshRenderer>().sharedMaterial = material;

            // Words face +z: a TextMesh faces -z at yaw 0 (see Signpost.Text).
            return Signpost.Text(root.transform, words ?? "", new Vector3(0f, 0f, faceZ + 0.004f), 180f, textMaterial, letterSize);
        }

        /// <summary>
        /// Writes new words on a sign whose board is already cut (<paramref name="boardWidth"/> wide), in smaller letters
        /// than <paramref name="letterSize"/> when they would run past its edges.
        /// </summary>
        public static void Rewrite(TextMesh words, string text, float boardWidth, float letterSize)
        {
            text ??= "";
            float room = boardWidth - 2f * Margin;
            float wide = Signpost.TextWidth(text, letterSize);
            words.characterSize = wide > room ? letterSize * room / wide : letterSize;
            words.text = text;
        }
    }
}
