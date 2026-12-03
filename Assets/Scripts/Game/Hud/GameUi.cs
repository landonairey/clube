using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// The game's shared HUD and menu sizes (GL427): how much bigger text is drawn than the sizes the screens were laid out
    /// for, and the size of an inventory slot. Every player screen and HUD calls <see cref="Apply"/> at the start of its
    /// <c>OnGUI</c>, which sets the default skin's text size once, so text drawn in the plain skin grows with the rest.
    /// </summary>
    public static class GameUi
    {
        /// <summary>Text is drawn this much bigger than the sizes the screens name.</summary>
        public const float FontScale = 1.4f;

        /// <summary>GUI depth of a map screen on M: in front of the quest list and the tutorial's cards (GL760).</summary>
        public const int MapScreenDepth = -150;

        /// <summary>The side of one inventory slot, in pixels, in every inventory, station, chest and merchant grid.</summary>
        public const float SlotSize = 112f;

        /// <summary>The space between slots.</summary>
        public const float SlotGap = 6f;

        // The default skin's text is 13 px (font size 0).
        private const int DefaultFontSize = 13;

        private static GUISkin applied;

        /// <summary>A text size named for the old layout, scaled.</summary>
        public static int Font(int size)
        {
            return Mathf.RoundToInt(size * FontScale);
        }

        /// <summary>
        /// A label with a dark outline (GL435, GL436), so white text reads over light icons, sand and the build preview.
        /// </summary>
        public static void OutlinedLabel(Rect rect, string text, GUIStyle style)
        {
            // Drawn at the final pixel size (GL968), edge and all, when the UI is scaled.
            bool sharp = BeginSharp(ref rect, ref style, out Matrix4x4 saved, out float edge);
            if (!sharp)
            {
                edge = 1.5f;
            }
            Color color = style.normal.textColor;
            style.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    if (dx != 0 || dy != 0)
                    {
                        GUI.Label(new Rect(rect.x + dx * edge, rect.y + dy * edge, rect.width, rect.height), text, style);
                    }
                }
            }
            style.normal.textColor = color;
            GUI.Label(rect, text, style);
            if (sharp)
            {
                GUI.matrix = saved;
            }
        }

        /// <summary>
        /// A label whose text reaches the screen at its final pixel size (GL968): the font size times the UI scale, drawn
        /// unscaled at the scaled place. <c>GUI.matrix</c> alone makes the glyphs at the unscaled size and stretches them,
        /// which blurs them at 75% and 125%. Inside a group or scroll view (whose clipping lives in UI units) it falls back
        /// to a plain label; at 100% the two are the same.
        /// </summary>
        public static void SharpLabel(Rect rect, GUIContent content, GUIStyle style)
        {
            if (!BeginSharp(ref rect, ref style, out Matrix4x4 saved, out _))
            {
                GUI.Label(rect, content, style);
                return;
            }
            GUI.Label(rect, content, style);
            GUI.matrix = saved;
        }

        /// <summary><see cref="SharpLabel(Rect, GUIContent, GUIStyle)"/> for a string.</summary>
        public static void SharpLabel(Rect rect, string text, GUIStyle style)
        {
            SharpLabel(rect, new GUIContent(text), style);
        }

        // The top-level GUI origin on screen, taken in Apply, to tell a group or scroll view from the top level.
        private static Vector2 topLevelOrigin;
        private static int topLevelFrame = -10;
        private static readonly System.Collections.Generic.Dictionary<GUIStyle, ScaledStyle> scaledStyles =
            new System.Collections.Generic.Dictionary<GUIStyle, ScaledStyle>();

        private sealed class ScaledStyle
        {
            public GUIStyle Style;
            public float Factor;
        }

        // When GUI.matrix scales and we're at the top level: turns the rect into pixels, swaps in a copy of the style with
        // its font size and padding in pixels, sets GUI.matrix to identity (the caller puts `saved` back) and gives the
        // outline's offset in pixels. False, changing nothing, when there's nothing to do or it isn't safe.
        private static bool BeginSharp(ref Rect rect, ref GUIStyle style, out Matrix4x4 saved, out float edge)
        {
            saved = GUI.matrix;
            edge = 1.5f;
            // Only the plain UI scale: a pop or other passing scale on top stays stretched for its moment, rather than
            // making glyphs at a new size every frame.
            float factor = UiScale.Factor;
            if (Mathf.Abs(factor - 1f) < 0.001f || Mathf.Abs(saved.m00 - factor) > 0.001f || Mathf.Abs(saved.m11 - factor) > 0.001f
                || saved.m01 != 0f || saved.m10 != 0f
                || Time.frameCount - topLevelFrame > 1 || GUIUtility.GUIToScreenPoint(Vector2.zero) != topLevelOrigin)
            {
                return false;
            }
            Vector3 corner = saved.MultiplyPoint3x4(new Vector3(rect.x, rect.y, 0f));
            rect = new Rect(Mathf.Round(corner.x), Mathf.Round(corner.y), Mathf.Round(rect.width * factor), Mathf.Round(rect.height * factor));
            style = Scaled(style, factor);
            edge = Mathf.Max(1f, 1.5f * factor);
            GUI.matrix = Matrix4x4.identity;
            return true;
        }

        // A copy of the style at this factor, kept per style; the colour and font size follow the source on every call.
        private static GUIStyle Scaled(GUIStyle source, float factor)
        {
            if (!scaledStyles.TryGetValue(source, out ScaledStyle scaled) || scaled.Factor != factor)
            {
                if (scaledStyles.Count > 256)
                {
                    // A caller making a new style every frame would grow the cache for ever.
                    scaledStyles.Clear();
                }
                var copy = new GUIStyle(source);
                copy.padding = ScaleOffsets(source.padding, factor);
                copy.contentOffset = source.contentOffset * factor;
                copy.fixedWidth = source.fixedWidth * factor;
                copy.fixedHeight = source.fixedHeight * factor;
                scaled = new ScaledStyle { Style = copy, Factor = factor };
                scaledStyles[source] = scaled;
            }
            int size = source.fontSize > 0 ? source.fontSize : Font(DefaultFontSize);
            scaled.Style.fontSize = Mathf.Max(1, Mathf.RoundToInt(size * factor));
            scaled.Style.normal.textColor = source.normal.textColor;
            return scaled.Style;
        }

        private static RectOffset ScaleOffsets(RectOffset offsets, float factor)
        {
            return new RectOffset(Mathf.RoundToInt(offsets.left * factor), Mathf.RoundToInt(offsets.right * factor),
                Mathf.RoundToInt(offsets.top * factor), Mathf.RoundToInt(offsets.bottom * factor));
        }

        /// <summary>A button that clicks when pressed (GL491): Back, Close and Cancel click slightly lower.</summary>
        public static bool Button(Rect rect, string text)
        {
            return Clicked(GUI.Button(rect, text), text);
        }

        /// <summary><see cref="Button(Rect, string)"/> in a given style.</summary>
        public static bool Button(Rect rect, string text, GUIStyle style)
        {
            return Clicked(GUI.Button(rect, text, style), text);
        }

        /// <summary>
        /// An auto-laid-out button that clicks when pressed (GL491). One sizing rule for every menu button (GL788):
        /// it is never smaller than its text plus padding, so a wide font can't clip it; the caller's sizes
        /// are minimums (use <c>MinWidth</c>/<c>MinHeight</c>, not fixed ones).
        /// </summary>
        public static bool LayoutButton(string text, GUIStyle style, params GUILayoutOption[] options)
        {
            var content = new GUIContent(text);
            Vector2 size = style.CalcSize(content);
            var fit = new System.Collections.Generic.List<GUILayoutOption>(options) { GUILayout.MinHeight(size.y + ButtonMargin) };
            if (!style.wordWrap)
            {
                fit.Add(GUILayout.MinWidth(size.x + 2f * ButtonMargin));
            }
            return Clicked(GUILayout.Button(content, style, fit.ToArray()), text);
        }

        private static GUIStyle wrappedLabel;
        private static GUIStyle wrappedSource;

        /// <summary>
        /// A label that wraps to as many lines as its text needs at this width, never cut off (GL937); returns its height,
        /// so what goes under it can start below.
        /// </summary>
        public static float WrappedLabel(float x, float y, float width, string text, float minHeight = 30f)
        {
            float height = WrappedHeight(width, text, minHeight);
            GUI.Label(new Rect(x, y, width, height), text, wrappedLabel);
            return height;
        }

        /// <summary>The height <see cref="WrappedLabel"/> takes for this text at this width, to lay out before drawing.</summary>
        public static float WrappedHeight(float width, string text, float minHeight = 30f)
        {
            if (wrappedSource != GUI.skin.label)
            {
                wrappedSource = GUI.skin.label;
                wrappedLabel = new GUIStyle(GUI.skin.label) { wordWrap = true };
            }
            return Mathf.Max(minHeight, wrappedLabel.CalcHeight(new GUIContent(text), width));
        }

        private static GUIStyle fittedButton;
        private static GUIStyle fittedButtonSource;
        private static readonly string[] OneLabel = new string[1];

        /// <summary>
        /// A <see cref="Button(Rect, string)"/> whose text shrinks until it fits the button's width (GL937), for narrow cells
        /// such as a dropdown's options, so a long word isn't cut off.
        /// </summary>
        public static bool FittedButton(Rect rect, string text)
        {
            GUIStyle style = GUI.skin.button;
            if (fittedButtonSource != style)
            {
                fittedButtonSource = style;
                fittedButton = new GUIStyle(style);
            }
            OneLabel[0] = text;
            Shrink(fittedButton, style, OneLabel, rect.width);
            return Button(rect, text, fittedButton);
        }

        // Breathing room added to a button's measured text, on top of the style's own padding.
        private const float ButtonMargin = 8f;

        // The smallest text a fitted toolbar shrinks to.
        private const int MinToolbarFont = 12;

        private static GUIStyle fittedToolbar;
        private static GUIStyle fittedSource;

        /// <summary>
        /// An auto-laid-out toolbar as wide as the layout allows (GL937): its cells share the width equally, and when the
        /// longest label doesn't fit a cell, the text shrinks until it does, so no label is cut off.
        /// </summary>
        public static int Toolbar(int selected, string[] labels, GUIStyle style, float height)
        {
            Rect rect = GUILayoutUtility.GetRect(0f, height, style, GUILayout.ExpandWidth(true), GUILayout.Height(height));
            return GUI.Toolbar(rect, selected, labels, FitCells(style, labels, rect.width / Mathf.Max(1, labels.Length)));
        }

        // The style, or a copy with smaller text, so every label fits a cell this wide.
        private static GUIStyle FitCells(GUIStyle style, string[] labels, float cellWidth)
        {
            if (Event.current.type == EventType.Layout || cellWidth <= 1f)
            {
                return style;
            }
            if (fittedSource != style)
            {
                fittedSource = style;
                fittedToolbar = new GUIStyle(style);
            }
            Shrink(fittedToolbar, style, labels, cellWidth - style.margin.horizontal);
            return fittedToolbar;
        }

        // Sets the copy's text to the style's size, then smaller (down to MinToolbarFont) until every label fits the room.
        private static void Shrink(GUIStyle copy, GUIStyle style, string[] labels, float room)
        {
            int size = style.fontSize > 0 ? style.fontSize : Font(DefaultFontSize);
            copy.fontSize = size;
            while (size > MinToolbarFont && WidestLabel(copy, labels) > room)
            {
                copy.fontSize = --size;
            }
        }

        private static float WidestLabel(GUIStyle style, string[] labels)
        {
            float widest = 0f;
            foreach (string label in labels)
            {
                widest = Mathf.Max(widest, style.CalcSize(new GUIContent(label)).x);
            }
            return widest;
        }

        private static bool Clicked(bool pressed, string text)
        {
            if (pressed)
            {
                UiClick.Play(IsBack(text));
            }
            return pressed;
        }

        private static bool IsBack(string text)
        {
            return text != null && (text.Contains("Back") || text.Contains("Cancel") || text.Contains("Close"));
        }

        /// <summary>
        /// Sets the UI scale (GL936, <see cref="UiScale"/>) and the current skin's default text size, once per skin. Call at
        /// the start of OnGUI; lay out against <see cref="UiScale.Width"/> and <see cref="UiScale.Height"/>, not the screen's size.
        /// </summary>
        public static void Apply()
        {
            UiScale.ApplyToGui();
            topLevelOrigin = GUIUtility.GUIToScreenPoint(Vector2.zero);
            topLevelFrame = Time.frameCount;
            GUISkin skin = GUI.skin;
            if (skin == applied)
            {
                return;
            }
            applied = skin;
            skin.font = GameFont.Get();
            int size = Font(DefaultFontSize);
            foreach (GUIStyle style in new[] { skin.label, skin.button, skin.box, skin.textField, skin.textArea, skin.toggle, skin.window })
            {
                if (style.fontSize == 0)
                {
                    style.fontSize = size;
                }
            }
        }
    }
}
