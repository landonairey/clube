using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Clube.Game
{
    /// <summary>
    /// The Controls popup (GL978), opened from Settings beside Video and Audio: every keyboard-and-mouse key the player
    /// has (<see cref="KeyBindings"/>), each with its default. Clicking a key waits for the next key or mouse button and
    /// gives it that one; a key another line had swaps with it. Esc stops waiting (Esc itself is the pause key and isn't
    /// offered). Reset to defaults puts every key back. Changes apply at once and are kept; Back returns to Settings.
    /// </summary>
    public sealed class ControlsSettingsPage
    {
        public const float Width = 760f;
        public const float Height = 900f;

        private const float RowHeight = 30f;
        private static readonly string[] MouseButtons = { "leftButton", "rightButton", "middleButton", "forwardButton", "backButton" };

        private Vector2 scroll;
        private int listening = -1;
        private int listenFrame;
        private int polledFrame = -1;
        private GUIStyle dimStyle;

        public ControlsSettingsPage()
        {
            KeyBindings.PageSeen = true;
        }

        /// <summary>True while a line waits for a key: Esc then only stops the waiting.</summary>
        public bool IsListening => listening >= 0;

        /// <summary>Draws the popup's contents in the current layout area; true when Back was pressed.</summary>
        public bool Draw(GUIStyle title, GUIStyle label, GUIStyle hint, GUIStyle button)
        {
            Poll();
            dimStyle ??= new GUIStyle(hint) { wordWrap = false, alignment = TextAnchor.MiddleLeft };

            GUILayout.Label("Controls", title);
            GUILayout.Space(4f);
            GUILayout.Label("Keyboard and mouse. Click a key, then press the new one (Esc cancels); a key already in use swaps with it.", hint);
            GUILayout.Space(6f);

            var rows = KeyBindings.Rows;
            if (rows.Count == 0)
            {
                GUILayout.Label("No keys to show: the player's input isn't loaded in this scene.", label);
            }
            scroll = GUILayout.BeginScrollView(scroll, GUILayout.Height(Height - 300f));
            for (int i = 0; i < rows.Count; i++)
            {
                KeyBindings.Row row = rows[i];
                GUILayout.BeginHorizontal();
                GUILayout.Label(row.Label, label, GUILayout.Width(300f), GUILayout.Height(RowHeight));
                string key = i == listening ? "Press a key..." : KeyBindings.KeyText(row);
                if (GameUi.LayoutButton(key, button, GUILayout.Width(200f), GUILayout.Height(RowHeight - 2f)) && listening < 0)
                {
                    listening = i;
                    listenFrame = Time.frameCount;
                }
                GUILayout.Space(10f);
                GUILayout.Label(KeyBindings.IsDefault(row) ? "default" : "default " + KeyBindings.DefaultText(row), dimStyle, GUILayout.Height(RowHeight));
                GUILayout.EndHorizontal();
            }
            GUILayout.Label("Mouse: look around · Mouse wheel: step through the hotbar · Esc: pause", hint);
            GUILayout.EndScrollView();

            GUILayout.FlexibleSpace();
            if (GameUi.LayoutButton("Reset to defaults", button, GUILayout.MinHeight(30f)))
            {
                listening = -1;
                KeyBindings.ResetToDefaults();
            }
            GUILayout.Space(6f);
            bool back = GameUi.LayoutButton("Back", button, GUILayout.MinHeight(36f));
            if (back)
            {
                listening = -1;
            }
            return back;
        }

        // Once a frame while waiting: the first key or mouse button down goes to the waiting line. Read from the devices,
        // since the game's actions are off under the pause menu.
        private void Poll()
        {
            if (listening < 0 || polledFrame == Time.frameCount)
            {
                return;
            }
            polledFrame = Time.frameCount;
            // The click that started the wait is not the answer.
            if (Time.frameCount == listenFrame)
            {
                return;
            }
            string path = PressedPath();
            if (path == null)
            {
                return;
            }
            var rows = KeyBindings.Rows;
            if (path.Length > 0 && listening < rows.Count)
            {
                KeyBindings.Assign(rows[listening], path);
            }
            listening = -1;
        }

        // The control path of a key or mouse button pressed this frame; "" for Esc (cancel); null for none.
        private static string PressedPath()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.escapeKey.wasPressedThisFrame)
                {
                    return string.Empty;
                }
                foreach (KeyControl key in keyboard.allKeys)
                {
                    if (key != null && key.wasPressedThisFrame)
                    {
                        return "<Keyboard>/" + key.name;
                    }
                }
            }
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                foreach (string name in MouseButtons)
                {
                    if (mouse[name] is ButtonControl button && button.wasPressedThisFrame)
                    {
                        return "<Mouse>/" + name;
                    }
                }
            }
            return null;
        }
    }
}
