using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// A short line under the crosshair (GL146, GL152): why a hit took nothing ("Maple wood needs a better
    /// tool"), or what bashing made ("Made a hand axe"). Shows the latest message for a couple of seconds.
    /// </summary>
    public class ToolHint : MonoBehaviour, IGuiDrawer
    {
        private const float Seconds = 2.5f;

        [SerializeField]
        private PlayerToolUser tools;

        [SerializeField]
        private BoulderBashing bashing;

        private string message;
        private float until;
        private float shownAt;
        private float duration = Seconds;
        private GUIStyle style;
        private GUIStyle shadow;

        /// <summary>Shows a message for a couple of seconds.</summary>
        public void Show(string text)
        {
            message = text;
            shownAt = Time.time;
            duration = Seconds;
            until = Time.time + duration;
        }

        // The lines of a held refine or crush come once a second, so they fade fast enough to be gone before the next (GL486).
        private void ShowFromBashing(string text)
        {
            Show(text);
            if (text.StartsWith("Picked over") || text.StartsWith("Found nothing") || text.StartsWith("Crushed into"))
            {
                duration = 0.85f;
                until = Time.time + duration;
            }
        }

        private void Awake()
        {
            // Unity objects: compare with ==, not ??, which misses destroyed and unassigned ones.
            if (tools == null)
            {
                tools = GetComponent<PlayerToolUser>();
            }
            if (bashing == null)
            {
                bashing = GetComponent<BoulderBashing>();
            }
        }

        private void OnEnable()
        {
            GuiHost.Add(this);
            if (tools != null)
            {
                tools.Blocked += Show;
            }
            if (bashing != null)
            {
                bashing.Message += ShowFromBashing;
            }
        }

        private void OnDisable()
        {
            GuiHost.Remove(this);
            if (tools != null)
            {
                tools.Blocked -= Show;
            }
            if (bashing != null)
            {
                bashing.Message -= ShowFromBashing;
            }
        }

        int IGuiDrawer.GuiDepth => 0;

        void IGuiDrawer.DrawGui()
        {
            GameUi.Apply();
            if (message == null || Time.time >= until)
            {
                return;
            }
            style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, 0.85f, 0.5f) } };
            var area = new Rect(0f, UiScale.Height * 0.5f + 48f, UiScale.Width, 30f);
            // Each message pops and then fades (GL441), so a repeat of the same words (a refining pass) still shows as new.
            float age = Time.time - shownAt;
            float pop = 1f + 0.25f * Mathf.Clamp01(1f - age / 0.15f);
            Color previous = GUI.color;
            Matrix4x4 matrix = GUI.matrix;
            GUI.color = new Color(1f, 1f, 1f, Mathf.Lerp(1f, 0f, age / duration));
            GUIUtility.ScaleAroundPivot(new Vector2(pop, pop), area.center);
            shadow ??= new GUIStyle(style) { normal = { textColor = Color.black } };
            // At the final pixel size (GL968) once the pop is over.
            GameUi.SharpLabel(new Rect(area.x + 1f, area.y + 1f, area.width, area.height), message, shadow);
            GameUi.SharpLabel(area, message, style);
            GUI.matrix = matrix;
            GUI.color = previous;
        }
    }
}
