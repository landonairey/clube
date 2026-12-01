using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Clube.Game
{
    /// <summary>
    /// A cheat sheet of the keys (GL29): a small list on the right of the screen (under the skills, GL937) while the
    /// player is in control. Each row names an action in the input asset and shows its
    /// keyboard-and-mouse binding as the Input System spells it, so the sheet follows the
    /// bindings; a row can give its own key text where the binding is unwieldy (nine hotbar
    /// keys as "1-9"), and a scene can add plain lines for keys outside the player's actions
    /// (the labs' P for the fly camera). Help (F1) hides and shows it.
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public class KeybindSheet : MonoBehaviour, IGuiDrawer
    {
        private const string BindingGroup = "Keyboard&Mouse";

        /// <summary>One row: what it does, and the action (or the text) that says which key.</summary>
        [Serializable]
        public struct Row
        {
            [Tooltip("What the key does.")]
            public string Label;

            [Tooltip("The action in the input asset whose binding is shown.")]
            public string Action;

            [Tooltip("Shown instead of the action's binding when set.")]
            public string Keys;

            public Row(string label, string action, string keys = null)
            {
                Label = label;
                Action = action;
                Keys = keys;
            }
        }

        [Tooltip("The input asset the rows' actions are in.")]
        [SerializeField]
        private InputActionAsset actions;

        [Tooltip("Hides and shows the sheet (F1).")]
        [SerializeField]
        private InputActionReference helpAction;

        [SerializeField]
        private List<Row> rows = DefaultRows();

        [Tooltip("Extra lines for keys outside the player's actions, as \"key  what it does\" (e.g. the labs' P).")]
        [SerializeField]
        private List<string> extraLines = new List<string>();

        [Tooltip("Whether the sheet shows when the player starts.")]
        [SerializeField]
        private bool shown = true;

        private readonly List<(string Keys, string Label)> lines = new List<(string, string)>();
        private PlayerController player;
        private GUIStyle keyStyle;
        private GUIStyle labelStyle;
        private GUIStyle hintStyle;
        private bool linesBuilt;

        /// <summary>The sheet's rows as shown: the key text and what it does.</summary>
        public IReadOnlyList<(string Keys, string Label)> Lines
        {
            get
            {
                BuildLines();
                return lines;
            }
        }

        public bool Shown
        {
            get => shown;
            set => shown = value;
        }

        /// <summary>The rows a new sheet starts with: every key the player has.</summary>
        public static List<Row> DefaultRows()
        {
            return new List<Row>
            {
                new Row("Move", "Move", "WASD"),
                new Row("Jump", "Jump"),
                new Row("Sprint", "Sprint"),
                new Row("Crouch (slide when sprinting)", "Crouch"),
                new Row("Use tool", "Attack", "LMB"),
                new Row("Bash a boulder · bare hands: prospect · ore in hand: lick", "Place", "RMB"),
                new Row("Use station", "Interact"),
                new Row("Hotbar slot", "Hotbar", "1-9"),
                new Row("Next slot", "NextSlot"),
                new Row("Inventory", "Inventory"),
                new Row("Field log", "Journal"),
                new Row("Drop (hold to pour)", "Drop"),
                new Row("Place (hold to pick up)", "Build"),
                new Row("Rotate placement", "Rotate"),
                new Row("Free cursor", "FreeCursor"),
                new Row("Hide this list", "Help"),
            };
        }

        /// <summary>Puts the rows back to <see cref="DefaultRows"/>.</summary>
        public void ResetRows()
        {
            rows = DefaultRows();
            linesBuilt = false;
        }

        private void Awake()
        {
            player = GetComponent<PlayerController>();
            // GL749: the Map row, after the field log, only where the scene has a map (the Tutorial scene has none: M does nothing there).
            if (!rows.Exists(r => r.Action == "Map") && FindAnyObjectByType<WorldMapScreen>(FindObjectsInactive.Include) != null)
            {
                int journal = rows.FindIndex(r => r.Action == "Journal");
                rows.Insert(journal >= 0 ? journal + 1 : rows.Count, new Row("Map", "Map"));
            }
        }

        private void OnEnable()
        {
            GuiHost.Add(this);
            helpAction?.action.Enable();
        }

        private void Update()
        {
            if (helpAction != null && helpAction.action.WasPressedThisFrame() && player.enabled && !player.IsInMenu)
            {
                shown = !shown;
            }
        }

        // The key text for every row, worked out once (bindings don't change while playing).
        private void BuildLines()
        {
            if (linesBuilt)
            {
                return;
            }
            linesBuilt = true;
            lines.Clear();
            foreach (Row row in rows)
            {
                string keys = row.Keys;
                if (string.IsNullOrEmpty(keys))
                {
                    InputAction action = actions != null && !string.IsNullOrEmpty(row.Action) ? actions.FindAction(row.Action) : null;
                    keys = action != null ? action.GetBindingDisplayString(InputBinding.MaskByGroup(BindingGroup)) : "?";
                }
                lines.Add((keys, row.Label));
            }
            foreach (string line in extraLines)
            {
                int gap = line.IndexOf("  ", StringComparison.Ordinal);
                lines.Add(gap > 0 ? (line.Substring(0, gap), line.Substring(gap).Trim()) : (string.Empty, line));
            }
        }

        private void OnDisable()
        {
            GuiHost.Remove(this);
        }

        int IGuiDrawer.GuiDepth => 0;

        void IGuiDrawer.DrawGui()
        {
            GameUi.Apply();
            // GL924: hidden under the player's screens, not by a cursor freed with Alt.
            if (!player.enabled || player.IsInMenu)
            {
                return;
            }
            keyStyle ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, fontSize = GameUi.Font(12), alignment = TextAnchor.MiddleRight };
            labelStyle ??= new GUIStyle(GUI.skin.label) { fontSize = GameUi.Font(12), alignment = TextAnchor.MiddleLeft };
            // GL937: on the right, under the skills and left of the hands and coins; the left side holds the minimap and
            // the quest boxes, which leave no room for the list at 1080p.
            Rect room = HudLayout.RightFree;
            if (!shown)
            {
                string help = helpAction != null ? helpAction.action.GetBindingDisplayString(InputBinding.MaskByGroup(BindingGroup)) : "F1";
                hintStyle ??= new GUIStyle(labelStyle) { alignment = TextAnchor.MiddleRight };
                GUI.Label(new Rect(room.xMax - 200f, room.y, 200f, 28f), $"{help}  Keys", hintStyle);
                return;
            }

            BuildLines();
            // GL747: sized to the words in the typeface (Uncial Antiqua is wide), not to fixed numbers; a long label wraps.
            labelStyle.wordWrap = true;
            float keyWidth = 40f;
            float labelWidth = 300f;
            foreach ((string keys, string label) in lines)
            {
                keyWidth = Mathf.Max(keyWidth, keyStyle.CalcSize(new GUIContent(keys)).x + 8f);
                labelWidth = Mathf.Max(labelWidth, labelStyle.CalcSize(new GUIContent(label)).x + 8f);
            }
            labelWidth = Mathf.Min(labelWidth, MaxLabelWidth);
            // Rows tighten when the window is short, down to the text's own height.
            float padding = 8f;
            float textHeight = 0f;
            foreach ((string _, string label) in lines)
            {
                textHeight += labelStyle.CalcHeight(new GUIContent(label), labelWidth);
            }
            padding = Mathf.Clamp((room.height - 10f - textHeight) / Mathf.Max(1, lines.Count), 1f, padding);
            float height = 10f;
            foreach ((string _, string label) in lines)
            {
                height += RowHeight(label, labelWidth, padding);
            }
            float width = keyWidth + labelWidth + 16f;
            var box = new Rect(room.xMax - width, room.y, width, height);
            GUI.Box(box, GUIContent.none);
            float y = box.y + 5f;
            foreach ((string keys, string label) in lines)
            {
                float rowHeight = RowHeight(label, labelWidth, padding);
                GUI.Label(new Rect(box.x + 4f, y, keyWidth, rowHeight), keys, keyStyle);
                GUI.Label(new Rect(box.x + keyWidth + 12f, y, labelWidth, rowHeight), label, labelStyle);
                y += rowHeight;
            }
        }

        // A label longer than this wraps onto a second line, so the list stays narrow.
        private const float MaxLabelWidth = 380f;

        private float RowHeight(string label, float labelWidth, float padding)
        {
            return Mathf.Max(labelStyle.CalcHeight(new GUIContent(label), labelWidth), labelStyle.lineHeight) + padding;
        }
    }
}
