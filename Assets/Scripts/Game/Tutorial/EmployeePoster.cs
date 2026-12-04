using Clube.Core;
using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// The Mining Corp's Employee of the Month poster (GL999), framed on a wall of the barracks' dorm hall: a printed sheet
    /// in a dark wooden frame with a worker's portrait in a hard hat, the title over it and the worker's name under it,
    /// readable up close. A model with words, like <see cref="WallSign"/>; it does nothing.
    /// </summary>
    public static class EmployeePoster
    {
        /// <summary>The frame's size, metres.</summary>
        public static readonly Vector2 Size = new Vector2(0.8f, 1.1f);

        private const string Title = "EMPLOYEE\nOF THE MONTH";
        private const string Name = "OTTO BRENN";
        private const string Note = "Quota met 31 days running";
        private const string Company = "MINING CORP";

        private static readonly Color Frame = new Color(0.25f, 0.17f, 0.1f);
        private static readonly Color Paper = new Color(0.93f, 0.89f, 0.78f);
        private static readonly Color Backdrop = new Color(0.55f, 0.66f, 0.74f);
        private static readonly Color Skin = new Color(0.85f, 0.66f, 0.5f);
        private static readonly Color Helmet = new Color(0.95f, 0.75f, 0.15f);
        private static readonly Color Shirt = new Color(0.3f, 0.36f, 0.5f);

        /// <summary>
        /// Hangs the poster under <paramref name="parent"/> with its middle at <paramref name="at"/> (the wall's face, local
        /// space), facing +z turned by <paramref name="yaw"/>.
        /// </summary>
        public static GameObject Build(Transform parent, Vector3 at, float yaw, Material material, Material textMaterial)
        {
            var root = new GameObject("Employee of the Month poster");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = at;
            root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

            var mesh = new LowPolyMeshBuilder();
            float w = Size.x, h = Size.y;
            const float depth = 0.04f;
            mesh.Box(new Vector3(0f, 0f, depth * 0.5f), new Vector3(w, h, depth), Quaternion.identity, Frame);
            float face = depth + 0.006f;
            mesh.Box(new Vector3(0f, 0f, face - 0.003f), new Vector3(w - 0.1f, h - 0.1f, 0.006f), Quaternion.identity, Paper);
            // The portrait: a worker's head and shoulders in a hard hat, against a blue backdrop.
            float py = 0.02f;
            mesh.Box(new Vector3(0f, py, face + 0.002f), new Vector3(0.36f, 0.4f, 0.004f), Quaternion.identity, Backdrop);
            mesh.Box(new Vector3(0f, py - 0.15f, face + 0.006f), new Vector3(0.3f, 0.1f, 0.006f), Quaternion.identity, Shirt);
            mesh.Blob(new Vector3(0f, py + 0.02f, face + 0.006f), new Vector3(0.075f, 0.09f, 0.004f), Quaternion.identity, Skin, 8, 3);
            mesh.Box(new Vector3(0f, py + 0.1f, face + 0.009f), new Vector3(0.17f, 0.05f, 0.006f), Quaternion.identity, Helmet);
            mesh.Box(new Vector3(0f, py + 0.08f, face + 0.009f), new Vector3(0.22f, 0.015f, 0.006f), Quaternion.identity, Helmet);
            root.AddComponent<MeshFilter>().sharedMesh = mesh.Make("Employee of the Month poster");
            root.AddComponent<MeshRenderer>().sharedMaterial = material;

            float room = w - 0.16f;
            float textZ = face + 0.012f;
            Words(root.transform, Title, new Vector2(0f, 0.37f), textZ, 0.014f, room, textMaterial);
            Words(root.transform, Name, new Vector2(0f, -0.25f), textZ, 0.012f, room, textMaterial);
            Words(root.transform, Note, new Vector2(0f, -0.33f), textZ, 0.007f, room, textMaterial);
            Words(root.transform, Company, new Vector2(0f, -0.44f), textZ, 0.009f, room, textMaterial);
            return root;
        }

        // A line of print on the sheet, in smaller letters when it would run past the margins.
        private static void Words(Transform parent, string text, Vector2 at, float z, float letterSize, float room, Material textMaterial)
        {
            float wide = Signpost.TextWidth(text, letterSize);
            float size = wide > room ? letterSize * room / wide : letterSize;
            // A TextMesh faces -z at yaw 0, so turned to face +z with the sheet.
            Signpost.Text(parent, text, new Vector3(at.x, at.y, z), 180f, textMaterial, size);
        }
    }
}
