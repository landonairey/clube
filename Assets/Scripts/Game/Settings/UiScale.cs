using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// The UI scale setting (GL936, GL949): by the window's height, or a fixed size. The numbers are what's kept in the
    /// player's settings: 1 is the old fixed 100% (still x1), and 2-4 were the old 133%, 150% and 200%, read as 100%.
    /// </summary>
    public enum UiScaleMode
    {
        Auto = 0,
        Percent100 = 1,
        Percent50 = 5,
        Percent67 = 6,
        Percent75 = 7,
    }

    /// <summary>
    /// How big the game's screens and HUD are drawn (GL936, GL949). Every screen is laid out in UI units; one shared
    /// factor turns those into pixels. The factor is the setting's percentage as a plain multiplier, and 100% (x1) is
    /// right at 2160p: Auto follows the window's height from there (1080p 50%, 1440p 67%, 2160p 100%), so the layout
    /// fills the same share of the window at every resolution. IMGUI screens get it through <c>GUI.matrix</c>
    /// (<see cref="ApplyToGui"/>, called from <see cref="GameUi.Apply"/>) and the HUD canvas through its scaler; both lay
    /// out against <see cref="Width"/> and <see cref="Height"/>, the window in UI units, never <c>Screen.width</c>. Mouse
    /// positions in IMGUI events come back in UI units by themselves. Lab scenes and lab panels don't scale.
    /// </summary>
    public static class UiScale
    {
        /// <summary>The window height where Auto is 100% (x1).</summary>
        public const float ReferenceHeight = 2160f;

        // Auto never goes below this, so a tiny window keeps its text readable.
        private const float MinAutoFactor = 0.25f;

        /// <summary>The choices, in the order the settings page shows them.</summary>
        public static readonly UiScaleMode[] Modes = { UiScaleMode.Auto, UiScaleMode.Percent50, UiScaleMode.Percent67, UiScaleMode.Percent75, UiScaleMode.Percent100 };

        /// <summary>The factor in use now, from the setting and the window's height.</summary>
        public static float Factor => FactorFor(GraphicsSettings.UiScaleMode, Screen.height);

        /// <summary>The window's width in UI units.</summary>
        public static float Width => Screen.width / Factor;

        /// <summary>The window's height in UI units.</summary>
        public static float Height => Screen.height / Factor;

        /// <summary>The factor for a setting at a window height. Auto is the height over 2160.</summary>
        public static float FactorFor(UiScaleMode mode, int screenHeight)
        {
            switch (mode)
            {
                case UiScaleMode.Percent50:
                    return 0.5f;
                case UiScaleMode.Percent67:
                    return 2f / 3f;
                case UiScaleMode.Percent75:
                    return 0.75f;
                case UiScaleMode.Percent100:
                    return 1f;
                default:
                    return Mathf.Max(MinAutoFactor, screenHeight / ReferenceHeight);
            }
        }

        /// <summary>
        /// The setting kept in the player's settings, read back (GL949): today's choices as they are, the old 133%, 150%
        /// and 200% (2-4) as the nearest choice now, 100%, and anything else as Auto.
        /// </summary>
        public static UiScaleMode FromSaved(int saved)
        {
            if (saved >= 2 && saved <= 4)
            {
                return UiScaleMode.Percent100;
            }
            return System.Enum.IsDefined(typeof(UiScaleMode), saved) ? (UiScaleMode)saved : UiScaleMode.Auto;
        }

        /// <summary>The setting's label on the settings page.</summary>
        public static string Label(UiScaleMode mode)
        {
            switch (mode)
            {
                case UiScaleMode.Percent50:
                    return "50%";
                case UiScaleMode.Percent67:
                    return "67%";
                case UiScaleMode.Percent75:
                    return "75%";
                case UiScaleMode.Percent100:
                    return "100%";
                default:
                    return "Auto";
            }
        }

        /// <summary>Sets <c>GUI.matrix</c> to the scale; call inside <c>OnGUI</c>.</summary>
        public static void ApplyToGui()
        {
            float factor = Factor;
            GUI.matrix = Matrix4x4.Scale(new Vector3(factor, factor, 1f));
        }
    }
}
