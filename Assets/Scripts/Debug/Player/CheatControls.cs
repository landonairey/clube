using Clube.Core;
using Clube.Game;
using UnityEngine;

namespace Clube.Debug
{
    /// <summary>
    /// The Cheats section of the lab panel (GL43): coins at a click, any item from the
    /// <see cref="ItemCatalog"/> in any amount (<see cref="ItemLookupControls"/>), free crafting
    /// (<see cref="CraftingCheats"/>, GL918), the map's fog of war (<see cref="MapExploration.FogOn"/>, GL994), a test ground of every material (<see cref="DebugMaterialChunk"/>,
    /// GL89), and a command line for <see cref="CheatCommands"/>.
    /// Works in Play mode, on the player's inventory and wallet.
    /// </summary>
    public static class CheatControls
    {
        private const string CommandControl = "Clube.CheatCommand";

        /// <summary>What the section remembers between frames: the picked item, the command being typed, the last result.</summary>
        public sealed class State
        {
            public readonly ItemLookupControls.State Lookup = new ItemLookupControls.State();
            public string Command = "";
            public string Result = CheatCommands.Help;

            /// <summary>True while the command line has the keyboard.</summary>
            public bool TypingCommand;

            /// <summary>True while a text field here has the keyboard (GL661): the panel then switches the game's input off.</summary>
            public bool Typing => TypingCommand || Lookup.Typing;

            /// <summary>The game's input actions, switched off while typing.</summary>
            public readonly PausedInput GameInput = new PausedInput();
        }

        public static void Draw(LabPanelFrame frame, PlayerController player, ItemCatalog catalog, State state)
        {
            if (!Application.isPlaying)
            {
                GUILayout.Label("In Play mode: give coins and items, or type a command.", frame.Hint);
                return;
            }
            var inventory = player.GetComponent<PlayerInventory>();
            var wallet = player.GetComponent<PlayerWallet>();

            switch (frame.ButtonRow("+100 coins", "+1,000 coins", "+10,000 coins"))
            {
                case 0:
                    state.Result = CheatCommands.GiveCoins(wallet, 100);
                    break;
                case 1:
                    state.Result = CheatCommands.GiveCoins(wallet, 1000);
                    break;
                case 2:
                    state.Result = CheatCommands.GiveCoins(wallet, 10000);
                    break;
            }

            if (catalog != null && catalog.Items.Count > 0)
            {
                ItemDefinition item = ItemLookupControls.Draw(frame, catalog, state.Lookup);
                int stack = item != null ? item.MaxStack : 1;
                switch (frame.ButtonRow("Give 1", "Give 10", "Give 100", $"Give {stack}"))
                {
                    case 0:
                        state.Result = CheatCommands.GiveItems(inventory, item, 1);
                        break;
                    case 1:
                        state.Result = CheatCommands.GiveItems(inventory, item, 10);
                        break;
                    case 2:
                        state.Result = CheatCommands.GiveItems(inventory, item, 100);
                        break;
                    case 3:
                        state.Result = CheatCommands.GiveItems(inventory, item, stack);
                        break;
                }
            }
            else
            {
                GUILayout.Label("No item catalog assigned to the lab panel.", frame.Hint);
            }

            // Free crafting at every station (GL918).
            if (frame.ButtonRow(CraftingCheats.Free ? "Free crafting: on" : "Free crafting: off") == 0)
            {
                CraftingCheats.Free = !CraftingCheats.Free;
                state.Result = CraftingCheats.Free
                    ? "Free crafting on: at a station pick a recipe, then Strike"
                    : "Free crafting off";
            }

            // The world map's fog of war (GL994).
            if (frame.ButtonRow(MapExploration.FogOn ? "Map fog of war: on" : "Map fog of war: off") == 0)
            {
                MapExploration.FogOn = !MapExploration.FogOn;
                state.Result = MapExploration.FogOn ? "Map fog on: unexplored land is a sketch" : "Map fog off: the whole map shows";
            }

            // A test ground with a pile of every material (GL89).
            if (frame.ButtonRow("Debug material chunk") == 0)
            {
                state.Result = DebugMaterialChunk.Make(Object.FindFirstObjectByType<WorldView>(), player.transform);
            }

            // The meteor event (GL736): one lands where the player stands.
            if (frame.ButtonRow("Call meteor on player") == 0)
            {
                state.Result = CheatCommands.CallMeteor(player.transform.position);
            }

            // Skill levels (GL630).
            state.Result = SkillCheatControls.Draw(frame, player.GetComponent<PlayerSkills>()) ?? state.Result;

            // The command line: Enter or Run.
            bool enter = Event.current.type == EventType.KeyDown
                         && (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter)
                         && GUI.GetNameOfFocusedControl() == CommandControl;
            GUILayout.BeginHorizontal();
            GUI.SetNextControlName(CommandControl);
            state.Command = GUILayout.TextField(state.Command ?? "", GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint)
            {
                state.TypingCommand = GUI.GetNameOfFocusedControl() == CommandControl;
            }
            bool run = GUILayout.Button("Run", frame.Button, GUILayout.Width(52f));
            GUILayout.EndHorizontal();
            if ((enter || run) && !string.IsNullOrWhiteSpace(state.Command))
            {
                state.Result = CheatCommands.Run(state.Command, inventory, wallet, catalog, player.GetComponent<PlayerSkills>());
                state.Command = "";
                if (enter)
                {
                    Event.current.Use();
                }
            }
            frame.Line(state.Result);
        }
    }
}
