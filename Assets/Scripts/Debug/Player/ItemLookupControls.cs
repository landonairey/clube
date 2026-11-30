using System.Collections.Generic;
using Clube.Core;
using UnityEngine;

namespace Clube.Debug
{
    /// <summary>
    /// The item lookup in the lab panel's Cheats section (GL919), and so in the <see cref="LabPanel"/>'s Inspector (M22):
    /// a search field, the picked item's name between arrows that step through what the search matches, and, on a click on
    /// the name, a scrolling list of those matches to pick from.
    /// </summary>
    public static class ItemLookupControls
    {
        private const string SearchControl = "Clube.CheatItemSearch";
        private const float ListHeight = 220f;
        private const float ArrowWidth = 32f;

        /// <summary>What the lookup remembers between frames.</summary>
        public sealed class State
        {
            public ItemDefinition Item;
            public string Search = "";
            public bool Open;
            public Vector2 Scroll;

            /// <summary>True while the search field has the keyboard (GL661): the panel then switches the game's input off.</summary>
            public bool Typing;

            internal GUIStyle Row;
        }

        /// <summary>Draws the lookup; returns the picked item (null when the catalog has none).</summary>
        public static ItemDefinition Draw(LabPanelFrame frame, ItemCatalog catalog, State state)
        {
            // Matched against the text as it stood before this event, so the layout and what's drawn agree.
            List<ItemDefinition> matches = ItemSearch.Matching(catalog.Items, state.Search);
            if (state.Item == null)
            {
                state.Item = catalog.Items.Count > 0 ? catalog.Items[0] : null;
            }

            GUILayout.BeginHorizontal();
            GUILayout.Label("Search", GUILayout.ExpandWidth(false));
            GUI.SetNextControlName(SearchControl);
            string typed = GUILayout.TextField(state.Search ?? "", GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint)
            {
                state.Typing = GUI.GetNameOfFocusedControl() == SearchControl;
            }
            bool clear = GUILayout.Button("X", frame.Button, GUILayout.Width(ArrowWidth));
            GUILayout.EndHorizontal();

            int step = 0;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("◄", frame.Button, GUILayout.Width(ArrowWidth)))
            {
                step = -1;
            }
            string name = state.Item != null ? state.Item.DisplayName : "(no items)";
            bool toggle = GUILayout.Button(name + (state.Open ? "  ▲" : "  ▼"), frame.Button, GUILayout.ExpandWidth(true));
            if (GUILayout.Button("►", frame.Button, GUILayout.Width(ArrowWidth)))
            {
                step = 1;
            }
            GUILayout.EndHorizontal();

            if (state.Open)
            {
                state.Row ??= new GUIStyle(frame.Button) { alignment = TextAnchor.MiddleLeft };
                state.Scroll = GUILayout.BeginScrollView(state.Scroll, GUI.skin.box, GUILayout.Height(ListHeight));
                foreach (ItemDefinition item in matches)
                {
                    if (GUILayout.Button((item == state.Item ? "● " : "   ") + item.DisplayName, state.Row))
                    {
                        state.Item = item;
                        state.Open = false;
                    }
                }
                if (matches.Count == 0)
                {
                    GUILayout.Label("No item matches.", frame.Hint);
                }
                GUILayout.EndScrollView();
            }

            if (toggle)
            {
                state.Open = !state.Open;
            }
            if (step != 0 && matches.Count > 0)
            {
                // A picked item the search has since left out steps to the first or last match.
                int at = matches.IndexOf(state.Item);
                int next = at < 0 ? (step > 0 ? 0 : matches.Count - 1) : (at + step + matches.Count) % matches.Count;
                state.Item = matches[next];
            }
            if (clear)
            {
                typed = "";
                GUI.FocusControl(null);
            }
            if (typed != state.Search)
            {
                // Typing opens the list on its matches.
                state.Open |= typed.Length > 0;
                state.Search = typed;
                state.Scroll = Vector2.zero;
            }
            return state.Item;
        }
    }
}
