using UnityEngine;

namespace Clube.Game
{
    /// <summary>The UI scale setting (GL936): by the window's height, or a fixed size.</summary>
    public enum UiScaleMode
    {
        Auto,
        Percent100,
        Percent133,
        Percent150,
        Percent200,
    }

    /// <summary>
    /// How big the game's screens and HUD are drawn (GL936). Every screen is laid out in UI units for a 1080-pixel-high
    /// window; one shared factor turns those into pixels, so the layout fills the same share of a 1440p or 2160p window.
    /// IMGUI screens get it through <c>GUI.matrix</c> (<see cref="ApplyToGui"/>, called from <see cref="GameUi.Apply"/>)
    /// and the HUD canvas through its scaler; both lay out against <see cref="Width"/> and <see cref="Height"/>, the
    /// window in UI units, never <c>Screen.width</c>. Mouse positions in IMGUI events come back in UI units by themselves.
    /// Lab scenes and lab panels don't scale.
    /// </summary>
    public static class UiScale
    {
        /// <summary>The window height the screens were laid out for: 100% there.</summary>
        public const float ReferenceHeight = 1080f;

        /// <summary>The choices, in the order the settings page shows them.</summary>
        public static readonly UiScaleMode[] Modes = { UiScaleMode.Auto, UiScaleMode.Percent100, UiScaleMode.Percent133, UiScaleMode.Percent150, UiScaleMode.Percent200 };

        /// <summary>The factor in use now, from the setting and the window's height.</summary>
        public static float Factor => FactorFor(GraphicsSettings.UiScaleMode, Screen.height);

        /// <summary>The window's width in UI units.</summary>
        public static float Width => Screen.width / Factor;

        /// <summary>The window's height in UI units.</summary>
        public static float Height => Screen.height / Factor;

        /// <summary>
        /// The factor for a setting at a window height. Auto follows the height (1080p 100%, 1440p 133%, 2160p 200%) and
        /// never goes below 100%, so a small window keeps the sizes the screens were made at.
        /// </summary>
        public static float FactorFor(UiScaleMode mode, int screenHeight)
        {
            switch (mode)
            {
                case UiScaleMode.Percent100:
                    return 1f;
                case UiScaleMode.Percent133:
                    return 4f / 3f;
                case UiScaleMode.Percent150:
                    return 1.5f;
                case UiScaleMode.Percent200:
                    return 2f;
                default:
                    return Mathf.Max(1f, screenHeight / ReferenceHeight);
            }
        }

        /// <summary>The setting's label on the settings page.</summary>
        public static string Label(UiScaleMode mode)
        {
            switch (mode)
            {
                case UiScaleMode.Percent100:
                    return "100%";
                case UiScaleMode.Percent133:
                    return "133%";
                case UiScaleMode.Percent150:
                    return "150%";
                case UiScaleMode.Percent200:
                    return "200%";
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
