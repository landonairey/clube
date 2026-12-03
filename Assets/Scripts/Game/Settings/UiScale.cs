using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// The UI size setting (GL936, GL949, GL970). The numbers are what's kept in the player's settings: 1 is 100%, 7 is
    /// 75% and 8 is 125%. Retired choices (0 Auto, 2-4 the old 133/150/200%, 5 50%, 6 67%) read back as 100%.
    /// </summary>
    public enum UiScaleMode
    {
        Percent100 = 1,
        Percent75 = 7,
        Percent125 = 8,
    }

    /// <summary>
    /// How big the game's screens and HUD are drawn (GL936, GL949, GL970). Every screen is laid out in UI units; one shared
    /// factor turns those into pixels. The factor is the setting's percentage as a plain multiplier at every resolution:
    /// 100% (the default) is x1, so at the default nothing is scaled at all. IMGUI screens get the factor through
    /// <c>GUI.matrix</c> (<see cref="ApplyToGui"/>, called from <see cref="GameUi.Apply"/>) and the HUD canvas through its
    /// scaler; both lay out against <see cref="Width"/> and <see cref="Height"/>, the window in UI units, never
    /// <c>Screen.width</c>. Text must reach the screen at its final pixel size (GL968): the canvas does that by itself
    /// (uGUI makes glyphs at the font size times the scale), and IMGUI text goes through <see cref="GameUi.SharpLabel"/>,
    /// since <c>GUI.matrix</c> only stretches glyphs made at the unscaled size. Lab scenes and lab panels don't scale.
    /// </summary>
    public static class UiScale
    {
        /// <summary>The choices, in the order the settings page shows them.</summary>
        public static readonly UiScaleMode[] Modes = { UiScaleMode.Percent75, UiScaleMode.Percent100, UiScaleMode.Percent125 };

        /// <summary>The factor in use now, from the setting.</summary>
        public static float Factor => FactorFor(GraphicsSettings.UiScaleMode);

        /// <summary>The window's width in UI units.</summary>
        public static float Width => Screen.width / Factor;

        /// <summary>The window's height in UI units.</summary>
        public static float Height => Screen.height / Factor;

        /// <summary>The factor for a setting: its percentage as a multiplier, the same at every resolution.</summary>
        public static float FactorFor(UiScaleMode mode)
        {
            switch (mode)
            {
                case UiScaleMode.Percent75:
                    return 0.75f;
                case UiScaleMode.Percent125:
                    return 1.25f;
                default:
                    return 1f;
            }
        }

        /// <summary>
        /// The setting kept in the player's settings, read back (GL970): today's choices as they are, anything else (Auto,
        /// the old 50%, 67%, 133%, 150% and 200%, or nothing saved) as 100%.
        /// </summary>
        public static UiScaleMode FromSaved(int saved)
        {
            return saved == (int)UiScaleMode.Percent75 || saved == (int)UiScaleMode.Percent125
                ? (UiScaleMode)saved
                : UiScaleMode.Percent100;
        }

        /// <summary>The setting's label on the settings page.</summary>
        public static string Label(UiScaleMode mode)
        {
            switch (mode)
            {
                case UiScaleMode.Percent75:
                    return "75%";
                case UiScaleMode.Percent125:
                    return "125%";
                default:
                    return "100%";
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
