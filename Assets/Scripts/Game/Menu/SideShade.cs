using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// A shade fading from the left edge of a rectangle to nothing at its right (the title screen's, GL480). One
    /// stretched gradient texture, so it has no seams at any window size (GL891: bands drawn side by side overlapped and
    /// showed as black lines). Draw from OnGUI; dispose with its owner.
    /// </summary>
    public sealed class SideShade : System.IDisposable
    {
        private const int Steps = 256;

        private readonly Color colour;
        private Texture2D ramp;

        /// <param name="colour">The shade's colour; its alpha is how dark it is at the left edge.</param>
        public SideShade(Color colour)
        {
            this.colour = colour;
        }

        public void Draw(Rect area)
        {
            if (ramp == null)
            {
                ramp = Paint();
            }
            GUI.DrawTexture(area, ramp, ScaleMode.StretchToFill);
        }

        public void Dispose()
        {
            if (ramp != null)
            {
                Object.Destroy(ramp);
                ramp = null;
            }
        }

        private Texture2D Paint()
        {
            var texture = new Texture2D(Steps, 1, TextureFormat.RGBA32, false)
            {
                name = "Side shade",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
            for (int x = 0; x < Steps; x++)
            {
                float share = x / (float)(Steps - 1);
                texture.SetPixel(x, 0, new Color(colour.r, colour.g, colour.b, colour.a * (1f - share * share)));
            }
            texture.Apply();
            return texture;
        }
    }
}
