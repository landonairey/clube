using System;
using System.Collections.Generic;
using Clube.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Clube.Game
{
    /// <summary>
    /// The player's keys (GL978): every keyboard-and-mouse binding of the input asset's Player map, listed with a name,
    /// changeable on the Controls page (<see cref="ControlsSettingsPage"/>), and kept on the player's machine with
    /// <see cref="PlayerPrefs"/> like the other settings. The choices live in a <see cref="ControlBindings"/> table (a
    /// key in use swaps) and are applied to the asset as binding overrides, so every action, and every hint that asks
    /// <see cref="Key"/>, follows them. The player registers its asset (<see cref="Use"/>) when it wakes.
    /// </summary>
    public static class KeyBindings
    {
        /// <summary>The binding group the keyboard-and-mouse bindings are in.</summary>
        public const string Group = "Keyboard&Mouse";

        private const string MapName = "Player";
        private const string PrefsKey = "controls.bindings";

        /// <summary>The list's order and names: actions not named here come after, under their own names.</summary>
        private static readonly (string Action, string Label)[] Names =
        {
            ("Move", "Move"),
            ("Jump", "Jump"),
            ("Sprint", "Sprint"),
            ("Crouch", "Crouch (slide when sprinting)"),
            ("Attack", "Use tool"),
            ("Place", "Bash a boulder, prospect, lick ore"),
            ("Interact", "Use, talk, inventory"),
            ("Hotbar", "Hotbar slot"),
            ("NextSlot", "Next slot"),
            ("Journal", "Field log"),
            ("CraftingJournal", "Crafting journal"),
            ("Map", "Map"),
            ("Drop", "Drop (hold to pour)"),
            ("Build", "Place (hold to pick up)"),
            ("Rotate", "Rotate placement"),
            ("FreeCursor", "Free cursor"),
        };

        /// <summary>Actions with no key to change: the mouse's movement and wheel, and the template's unused Previous/Next.</summary>
        private static readonly HashSet<string> NotListed = new HashSet<string> { "Look", "HotbarScroll", "Previous", "Next" };

        private static readonly Dictionary<string, string> PartNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["up"] = "forward",
            ["down"] = "back",
            ["left"] = "left",
            ["right"] = "right",
        };

        /// <summary>One line of the Controls page.</summary>
        public readonly struct Row
        {
            public readonly string Id;
            public readonly string Label;
            public readonly InputAction Action;
            public readonly int BindingIndex;

            public Row(string id, string label, InputAction action, int bindingIndex)
            {
                Id = id;
                Label = label;
                Action = action;
                BindingIndex = bindingIndex;
            }
        }

        private static InputActionAsset asset;
        private static readonly ControlBindings table = new ControlBindings();
        private static readonly List<Row> rows = new List<Row>();

        /// <summary>The input asset the bindings apply to; null until a player registers it.</summary>
        public static InputActionAsset Asset => asset;

        public static IReadOnlyList<Row> Rows => rows;

        /// <summary>True once the Controls page has been opened this run (the tutorial's keys step waits for it).</summary>
        public static bool PageSeen { get; set; }

        /// <summary>Registers the game's input asset, reads the rows from it and applies the saved keys.</summary>
        public static void Use(InputActionAsset inputAsset)
        {
            if (inputAsset == null || inputAsset == asset)
            {
                return;
            }
            asset = inputAsset;
            BuildRows();
            table.LoadText(PlayerPrefs.GetString(PrefsKey, string.Empty));
            foreach (Row row in rows)
            {
                Apply(row);
            }
        }

        /// <summary>A row's key now, e.g. "E" or "Left Button".</summary>
        public static string KeyText(Row row)
        {
            return PathText(table.Find(row.Id)?.Path);
        }

        /// <summary>A row's default key.</summary>
        public static string DefaultText(Row row)
        {
            return PathText(table.Find(row.Id)?.DefaultPath);
        }

        public static bool IsDefault(Row row)
        {
            return table.Find(row.Id)?.IsDefault ?? true;
        }

        /// <summary>Gives a row a key (a control path); a row that had it takes this row's old key. Saved at once.</summary>
        public static void Assign(Row row, string path)
        {
            if (table.Assign(row.Id, path).Count > 0)
            {
                ApplyAll();
                Save();
            }
        }

        public static void ResetToDefaults()
        {
            table.ResetToDefaults();
            ApplyAll();
            Save();
        }

        /// <summary>
        /// An action's keys as the player has them, for a hint (e.g. "E" for Interact); the fallback before a player has
        /// registered the asset.
        /// </summary>
        public static string Key(string action, string fallback)
        {
            InputAction found = asset != null ? asset.FindAction(action) : null;
            string keys = found != null ? found.GetBindingDisplayString(InputBinding.MaskByGroup(Group)) : null;
            return string.IsNullOrEmpty(keys) ? fallback : keys;
        }

        /// <summary>
        /// True on the frame one of an action's keys went down, read from the keys themselves so it works while the action
        /// is switched off (a panel's close key under an open screen).
        /// </summary>
        public static bool WasPressed(string action)
        {
            InputAction found = asset != null ? asset.FindAction(action) : null;
            if (found == null)
            {
                return false;
            }
            foreach (InputControl control in found.controls)
            {
                if (control is ButtonControl button && button.wasPressedThisFrame)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Which of an action's keyboard-and-mouse bindings fired it, counted from 1 (the hotbar's slot keys); 0 if none.
        /// </summary>
        public static int FiredBindingNumber(InputAction action)
        {
            InputControl control = action?.activeControl;
            if (control == null)
            {
                return 0;
            }
            int index = action.GetBindingIndexForControl(control);
            int number = 0;
            for (int i = 0; i < action.bindings.Count; i++)
            {
                InputBinding binding = action.bindings[i];
                if (binding.isComposite || !InGroup(binding))
                {
                    continue;
                }
                number++;
                if (i == index)
                {
                    return number;
                }
            }
            return 0;
        }

        private static void BuildRows()
        {
            rows.Clear();
            table.ResetToDefaults();
            InputActionMap map = asset.FindActionMap(MapName);
            if (map == null)
            {
                return;
            }
            var ordered = new List<InputAction>();
            foreach ((string name, string _) in Names)
            {
                InputAction action = map.FindAction(name);
                if (action != null)
                {
                    ordered.Add(action);
                }
            }
            foreach (InputAction action in map.actions)
            {
                if (!ordered.Contains(action) && !NotListed.Contains(action.name))
                {
                    ordered.Add(action);
                }
            }
            foreach (InputAction action in ordered)
            {
                AddRows(action);
            }
        }

        private static void AddRows(InputAction action)
        {
            string label = LabelOf(action.name);
            var seen = new Dictionary<string, int>();
            int number = 0;
            for (int i = 0; i < action.bindings.Count; i++)
            {
                InputBinding binding = action.bindings[i];
                if (binding.isComposite || !InGroup(binding) || string.IsNullOrEmpty(binding.path))
                {
                    continue;
                }
                number++;
                string name = label;
                if (binding.isPartOfComposite)
                {
                    name = $"{label} {(PartNames.TryGetValue(binding.name, out string part) ? part : binding.name)}";
                }
                else if (action.name == "Hotbar")
                {
                    name = $"{label} {number}";
                }
                seen.TryGetValue(name, out int count);
                seen[name] = count + 1;
                if (count > 0)
                {
                    name += " (second key)";
                }
                string id = binding.id.ToString();
                table.Add(id, binding.path);
                rows.Add(new Row(id, name, action, i));
            }
        }

        private static string LabelOf(string action)
        {
            foreach ((string name, string label) in Names)
            {
                if (name == action)
                {
                    return label;
                }
            }
            return action;
        }

        private static bool InGroup(InputBinding binding)
        {
            return binding.groups != null && binding.groups.Contains(Group);
        }

        private static void ApplyAll()
        {
            foreach (Row row in rows)
            {
                Apply(row);
            }
        }

        private static void Apply(Row row)
        {
            ControlBindings.Entry entry = table.Find(row.Id);
            if (entry == null)
            {
                return;
            }
            if (entry.IsDefault)
            {
                row.Action.RemoveBindingOverride(row.BindingIndex);
            }
            else
            {
                row.Action.ApplyBindingOverride(row.BindingIndex, entry.Path);
            }
        }

        private static void Save()
        {
            PlayerPrefs.SetString(PrefsKey, table.SaveText());
            PlayerPrefs.Save();
        }

        private static string PathText(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return "-";
            }
            string text = InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice);
            // "Left Button" alone could be anything: say it's the mouse's.
            return path.StartsWith("<Mouse>", StringComparison.OrdinalIgnoreCase) ? "Mouse " + text : text;
        }
    }
}
