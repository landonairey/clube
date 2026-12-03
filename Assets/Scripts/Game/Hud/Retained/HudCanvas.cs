using UnityEngine;
using UnityEngine.UI;

namespace Clube.Game
{
    /// <summary>
    /// The one canvas the always-on HUD lives on (GL777): a screen-space overlay at one canvas unit to the UI unit (pixels
    /// times <see cref="UiScale.Factor"/>, GL936; snapped to whole pixels, GL968), so the layout numbers of the old IMGUI drawing (from the top-left
    /// corner) carry over; views lay out against <see cref="UiScale.Width"/> and <see cref="UiScale.Height"/>. Parts are built once and only
    /// touched when what they show changes, which is what keeps the HUD off the per-frame IMGUI path. Player screens still
    /// draw with IMGUI, and IMGUI is drawn over a canvas, so they cover the HUD as before.
    /// </summary>
    public static class HudCanvas
    {
        private static Canvas canvas;

        /// <summary>Raised when the screen's size changes, so views can lay themselves out again.</summary>
        public static event System.Action Resized;

        /// <summary>The canvas root.</summary>
        public static RectTransform Root
        {
            get
            {
                if (canvas == null)
                {
                    var go = new GameObject("HudCanvas", typeof(RectTransform));
                    canvas = go.AddComponent<Canvas>();
                    canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    canvas.sortingOrder = 0;
                    // GL968: text lands on whole pixels at every UI size. uGUI already makes glyphs at the font size
                    // times the scale; without this, a 75% or 125% layout puts them between pixels and they blur.
                    canvas.pixelPerfect = true;
                    var scaler = go.AddComponent<CanvasScaler>();
                    scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
                    scaler.scaleFactor = UiScale.Factor;
                    go.AddComponent<SizeWatch>();
                }
                return (RectTransform)canvas.transform;
            }
        }

        /// <summary>A new child that is placed by pixels from the parent's top-left corner (see <see cref="Place"/>).</summary>
        public static RectTransform Node(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            return rt;
        }

        /// <summary>Puts a node at pixels from the top-left of its parent, as an IMGUI <c>Rect</c> would.</summary>
        public static void Place(RectTransform rt, float x, float y, float width, float height)
        {
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(width, height);
        }

        /// <summary>
        /// Gives a part its own canvas that isn't snapped to whole pixels (GL968), for parts that turn or glide every frame
        /// (the minimap), so snapping doesn't make them wobble and their redraws don't rebuild the rest of the HUD.
        /// </summary>
        public static void Unsnapped(RectTransform part)
        {
            var own = part.gameObject.AddComponent<Canvas>();
            own.overridePixelPerfect = true;
            own.pixelPerfect = false;
        }

        /// <summary>A flat colour rectangle.</summary>
        public static Image Fill(Transform parent, string name, Color color)
        {
            RectTransform rt = Node(name, parent);
            var image = rt.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>A texture drawn to fit its rectangle.</summary>
        public static RawImage Picture(Transform parent, string name)
        {
            RectTransform rt = Node(name, parent);
            var image = rt.gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            return image;
        }

        /// <summary>A line of text in the game's font; <paramref name="outlined"/> gives it the dark edge of <see cref="GameUi.OutlinedLabel"/>.</summary>
        public static Text Label(Transform parent, string name, int size, FontStyle style, TextAnchor anchor, Color color, bool outlined = false)
        {
            RectTransform rt = Node(name, parent);
            var text = rt.gameObject.AddComponent<Text>();
            text.font = GameFont.Get();
            text.fontSize = size;
            text.fontStyle = style;
            text.alignment = anchor;
            text.color = color;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            text.supportRichText = false;
            if (outlined)
            {
                var edge = rt.gameObject.AddComponent<Outline>();
                edge.effectColor = new Color(0f, 0f, 0f, 0.85f);
                edge.effectDistance = new Vector2(1.5f, -1.5f);
            }
            return text;
        }

        /// <summary>Sets a text's string only when it differs, so unchanged text costs nothing.</summary>
        public static void SetText(Text text, string value)
        {
            if (text.text != value)
            {
                text.text = value ?? string.Empty;
            }
        }

        /// <summary>Shows or hides a part, touching it only when its state changes.</summary>
        public static void SetShown(GameObject go, bool shown)
        {
            if (go.activeSelf != shown)
            {
                go.SetActive(shown);
            }
        }

        // Lays the HUD out again when the window's size or the UI scale (GL936) changes; the scaler follows the scale.
        private sealed class SizeWatch : MonoBehaviour
        {
            private int width, height;
            private float factor;
            private CanvasScaler scaler;

            private void Update()
            {
                float now = UiScale.Factor;
                if (Screen.width != width || Screen.height != height || now != factor)
                {
                    width = Screen.width;
                    height = Screen.height;
                    factor = now;
                    scaler ??= GetComponent<CanvasScaler>();
                    scaler.scaleFactor = factor;
                    Resized?.Invoke();
                }
            }
        }
    }
}
