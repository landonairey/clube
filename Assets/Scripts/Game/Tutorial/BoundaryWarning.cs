using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// GL886: the tutorial's leave-area warning, a banner across the middle of the screen. It shows while the player is
    /// near the edge of the company's ground (<see cref="Near"/>), and for a while after they are sent back to the crew
    /// lead (<see cref="SentBack"/>), so being brought back never comes without a reason. Drawn by its owner's IMGUI pass.
    /// </summary>
    public sealed class BoundaryWarning
    {
        /// <summary>Metres from the edge at which the warning starts to show.</summary>
        public const float WarnDistance = 10f;

        // Seconds the send-back message stays up.
        private const float SentBackSeconds = 7f;

        private string nearText = "";
        private string sentBackText = "";
        private float sentBackUntil;
        private GUIStyle style;

        /// <summary>
        /// The player is <paramref name="metres"/> inside the edge: warns within <see cref="WarnDistance"/>, more sternly
        /// once they have already been sent back (<paramref name="lastChance"/>: leaving again ends the job).
        /// </summary>
        public void Near(float metres, bool lastChance)
        {
            if (metres > WarnDistance)
            {
                nearText = "";
                return;
            }
            nearText = lastChance
                ? "<b>Edge of the Mining Corp's ground</b>\nYou were warned: leave again and you lose the job. Turn back."
                : "<b>Edge of the Mining Corp's ground</b>\nDon't leave the area: past the wall the crew lead will bring you back.";
        }

        /// <summary>The player was brought back to the crew lead: says why, for <see cref="SentBackSeconds"/>.</summary>
        public void SentBack()
        {
            nearText = "";
            sentBackText = "<b>You left the Mining Corp's ground</b>\nThe crew lead brought you back. Stay inside the wall:\nleave again and you lose the job.";
            sentBackUntil = Time.time + SentBackSeconds;
        }

        /// <summary>Hides the warning (the job ended).</summary>
        public void Clear()
        {
            nearText = "";
            sentBackUntil = 0f;
        }

        /// <summary>Draws the banner, if any; call from an IGuiDrawer after <see cref="GameUi.Apply"/>.</summary>
        public void Draw()
        {
            string text = Time.time < sentBackUntil ? sentBackText : nearText;
            if (text.Length == 0)
            {
                return;
            }
            style ??= new GUIStyle(GUI.skin.box)
            {
                richText = true,
                wordWrap = true,
                alignment = TextAnchor.MiddleCenter,
                fontSize = GameUi.Font(20),
                padding = new RectOffset(20, 20, 14, 14),
            };
            float width = Mathf.Min(UiScale.Width - 32f, 620f * GameUi.FontScale);
            var content = new GUIContent($"<color=#ffcc66>{text}</color>");
            float height = style.CalcHeight(content, width);
            var box = new Rect((UiScale.Width - width) * 0.5f, UiScale.Height * 0.3f, width, height);
            // Twice: the skin's box is see-through, and the warning must read over bright ground.
            GUI.Box(box, content, style);
            GUI.Box(box, content, style);
        }
    }
}
