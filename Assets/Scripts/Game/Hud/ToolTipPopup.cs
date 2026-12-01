using System.Collections.Generic;
using Clube.Core;
using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// The wrong-tool popup (GL895): the first use of a non-shovel on soft ground, a non-axe on a tree or a non-pick on
    /// hard material says which tool is for it, above the crosshair, then fades. Added to the player by
    /// <see cref="PlayerToolUser"/>; what's been shown is the game's (<see cref="GameSession.ToolTips"/>) and is saved.
    /// </summary>
    public class ToolTipPopup : MonoBehaviour, IGuiDrawer, ISavedValues
    {
        private const string SaveKey = "toolTips.seen";
        private const float HoldSeconds = 2f;
        private const float FadeSeconds = 0.5f;

        private string message;
        private float shownAt;
        private GUIStyle style;

        /// <summary>A tool was used on a material: shows its tip if that tip hasn't been shown yet.</summary>
        public void Used(ToolDefinition tool, VoxelMaterial material, bool bareHand)
        {
            ToolTip tip = ToolAdvice.For(tool, material, bareHand);
            if (GameSession.ToolTips.Take(tip))
            {
                message = ToolAdvice.Text(tip);
                shownAt = Time.time;
            }
        }

        public void SaveValues(IDictionary<string, string> values)
        {
            values[SaveKey] = GameSession.ToolTips.Save();
        }

        public void RestoreValues(IReadOnlyDictionary<string, string> values)
        {
            if (values.TryGetValue(SaveKey, out string saved))
            {
                GameSession.ToolTips.Restore(saved);
            }
        }

        private void OnEnable()
        {
            GuiHost.Add(this);
        }

        private void OnDisable()
        {
            GuiHost.Remove(this);
        }

        int IGuiDrawer.GuiDepth => 0;

        void IGuiDrawer.DrawGui()
        {
            if (message == null)
            {
                return;
            }
            float age = Time.time - shownAt;
            if (age >= HoldSeconds + FadeSeconds)
            {
                message = null;
                return;
            }
            GameUi.Apply();
            style ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = GameUi.Font(17), padding = new RectOffset(14, 14, 8, 8), normal = { textColor = new Color(1f, 0.85f, 0.5f), background = GUI.skin.box.normal.background } };
            var content = new GUIContent(message);
            Vector2 size = style.CalcSize(content);
            var box = new Rect((UiScale.Width - size.x) * 0.5f, UiScale.Height * 0.5f - 36f - size.y, size.x, size.y);
            Color previous = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 1f - Mathf.Clamp01((age - HoldSeconds) / FadeSeconds));
            GUI.Box(box, content, style);
            GUI.color = previous;
        }
    }
}
