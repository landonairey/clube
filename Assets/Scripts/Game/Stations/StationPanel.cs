using System.Text;
using Clube.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Clube.Game
{
    /// <summary>
    /// The screen for a <see cref="StationObject"/> the player is using (GL10, GL11, GL19, GL20). Two halves (GL448): the
    /// recipes on the left (what can be made, and with a lock the next level's, GL450), and on the right the recipe being
    /// made: its input slots (a red X and "Need 3 more Stick" for what's missing, GL449), the work (a smelting bar, or a
    /// Strike button on the anvil, which supplies the hammer), its output slot and the fuel; the player's inventory below. Click one of your stacks to load it (Shift half of it, Ctrl one, GL176), or drag it onto an
    /// input or fuel slot, between your own slots, or right-click to split it (GL191, GL195); click an input stack to take it
    /// back, the output to collect it. The empty output slot shows what's about to be made,
    /// greyed out (GL58); a made tool moves to the inventory by itself (GL59). The furnace keeps
    /// working through what's loaded with the screen closed; a worktop or anvil hands its
    /// leftovers back when the screen closes (GL60). Frees the cursor while open; Interact (E)
    /// closes it, as does walking away.
    /// </summary>
    [RequireComponent(typeof(PlayerInventory))]
    public class StationPanel : MonoBehaviour, IGuiDrawer
    {
        private const float Padding = 12f;
        private const float WorkWidth = 150f;
        // The Strike / Idle row between the input and output slots (GL935): a button, or the status line over its bar.
        private const float WorkRowHeight = 56f;
        // The width of the recipe being made, beside the list inventory (GL935): its title, detail and stacked slots.
        private const float ListedActiveWidth = 500f;
        // Room kept above and below the panel (GL937).
        private const float ScreenMargin = 20f;
        // Between the input slots and an output slot beside them (GL937).
        private const float BesideGap = 24f;

        [Tooltip("Closes the panel (E).")]
        [SerializeField]
        private InputActionReference closeAction;

        [Tooltip("The panel closes when the player is this far from the station, in metres.")]
        [SerializeField, Min(1f)]
        private float closeDistance = 5f;

        private PlayerInventory inventory;
        private int madeFrame = -1;
        private PlayerController player;
        private int openedFrame;
        private GUIStyle recipeStyle;
        private GUIStyle lockedStyle;
        private GUIStyle titleStyle;
        private GUIStyle detailStyle;
        private GUIStyle missingStyle;
        private GUIStyle xStyle;
        private GUIStyle countStyle;
        private GUIStyle fittedNoteStyle;
        private Vector2 listScroll;
        // Whether the output slot sits beside the inputs this frame instead of under the work row (GL937).
        private bool outputBeside;

        // The family dropdown that is open (GL920): its listed recipe and axis; -1 for none.
        private Recipe openFamily;
        private int openAxis = -1;
        // GL966: the group input whose member dropdown is open (the stick's wood), or null.
        private ItemGroup openGroup;

        // Options a family dropdown shows in a row when open.
        private const int OptionColumns = 4;
        private readonly InventoryDrag drag = new InventoryDrag();
        // The list inventory (prototype): your items as a list to the right of the station.
        private readonly InventoryListGui itemList = new InventoryListGui();
        private const float ListWidth = 900f;
        // The station's own rows drag too (GL792): input, output, fuel and the fitted slot, each its own drag.
        private readonly InventoryDrag inputDrag = new InventoryDrag();
        private readonly InventoryDrag outputDrag = new InventoryDrag();
        private readonly InventoryDrag fuelDrag = new InventoryDrag();
        private readonly InventoryDrag upgradeDrag = new InventoryDrag();
        private Rect panelRect;
        private InventoryDrag carriedDrag;
        private Inventory carriedRow;

        /// <summary>The station being used, or null when closed.</summary>
        public StationObject Current { get; private set; }

        public bool IsOpen => Current != null;

        /// <summary>The key that closes a station's screen (E), shared with the boulder's (<see cref="BoulderPanel"/>).</summary>
        public InputActionReference CloseAction => closeAction;

        private void Awake()
        {
            inventory = GetComponent<PlayerInventory>();
            player = GetComponent<PlayerController>();
        }

        private void OnEnable()
        {
            GuiHost.Add(this);
            closeAction?.action.Enable();
        }

        private void OnDisable()
        {
            GuiHost.Remove(this);
            Close();
        }

        public void Open(StationObject station)
        {
            Current = station;
            // A worktop (the Stump) opens with no recipe picked (GL575); a smelter keeps the one it is working on.
            if (station.Station != null && !station.Station.WorksUnattended)
            {
                station.Station.Chosen = null;
            }
            drag.Reset();
            inputDrag.Reset();
            outputDrag.Reset();
            fuelDrag.Reset();
            upgradeDrag.Reset();
            openedFrame = Time.frameCount;
            if (player != null)
            {
                player.IsInMenu = true;
            }
        }

        public void Close()
        {
            if (Current == null)
            {
                return;
            }
            CraftingStation station = Current.Station;
            // Leftovers come back (GL60) from stations that only work while used; smelters keep
            // theirs and work on. Made tools come along too (GL59).
            if (!station.WorksUnattended)
            {
                station.ReturnInputs(inventory.Inventory);
                // And what it made (GL352): leaving a worktop, anvil or flat rock takes everything along.
                if (!station.Output[0].IsEmpty)
                {
                    station.Output.MoveTo(0, inventory.Inventory, keepApart: true);
                }
                // What didn't fit isn't left behind in a station that empties on leaving: it goes on the ground (GL704).
                DropLeftovers(station.Input);
                DropLeftovers(station.Output);
            }
            CollectUnstackable(station);
            Current = null;
            if (player != null)
            {
                player.IsInMenu = false;
            }
        }

        private void Update()
        {
            if (Current == null)
            {
                return;
            }
            // A made tool or station shows in the output slot for one frame, then moves to the
            // inventory (GL59, GL68).
            ItemStack made = Current.Station.Output[0];
            if (made.IsEmpty || made.Item.MaxStack > 1)
            {
                madeFrame = -1;
            }
            else if (madeFrame < 0)
            {
                madeFrame = Time.frameCount;
            }
            else if (Time.frameCount > madeFrame)
            {
                CollectUnstackable(Current.Station);
                madeFrame = -1;
            }
            // The press that opened the panel mustn't close it in the same frame.
            bool closePressed = Time.frameCount != openedFrame && closeAction != null && closeAction.action.WasPressedThisFrame();
            bool tooFar = (Current.transform.position - transform.position).sqrMagnitude > closeDistance * closeDistance;
            if (closePressed || tooFar || (player != null && !player.enabled))
            {
                Close();
            }
        }

        int IGuiDrawer.GuiDepth => 0;

        void IGuiDrawer.DrawGui()
        {
            GameUi.Apply();
            if (Current == null)
            {
                return;
            }

            CraftingStation station = Current.Station;
            Inventory items = inventory.Inventory;
            float slot = InventoryGridGui.SlotSize;
            float gap = InventoryGridGui.Gap;
            float width = InventoryGridGui.RowWidth + Padding * 2f;
            float inner = width - Padding * 2f;
            // Two halves over your items (GL448): the recipes on the left, the one being made on the right.
            float listWidth = Mathf.Floor(inner * 0.42f);
            float fuelRow = station.BurnsFuel || station.Upgrades != null ? slot + gap * 2f : 0f;
            // Title, detail, then inputs, the work and the output stacked (GL935), the missing line, then fuel.
            float rightHeight = 34f + 34f + slot + gap + WorkRowHeight + slot + 8f + 60f + fuelRow;
            // The trash slot (GL224) sits in a row under your items.
            float height = Padding * 2f + 32f + rightHeight + 12f + 30f + InventoryGridGui.PlayerHeight(inventory) + InventoryGridGui.RowGap + slot;
            bool listed = inventory.UsesList;
            if (listed)
            {
                // The station on the left, your items' list on the right: no grid under the station.
                height = Padding * 2f + 32f + rightHeight + 12f;
                height = Mathf.Max(height, Mathf.Min(UiScale.Height - 280f, 900f));
                // With nothing under it, the station half is only as wide as its stacked slots and text need (GL935),
                // so the station and your items' list fit across a 1080p window.
                inner = listWidth + 16f + ListedActiveWidth;
                width = inner + Padding * 2f + ListWidth + Padding;
            }
            // GL937: where the stacked station would push the panel past the window (a furnace over the grid at 1080p), the
            // output slot moves up beside the inputs, when the station half is wide enough for both.
            float besideWidth = SlotsWidth(station.Input.SlotCount) + BesideGap + SlotsWidth(station.Output.SlotCount);
            outputBeside = height > UiScale.Height - 2f * ScreenMargin && besideWidth <= inner - listWidth - 16f;
            if (outputBeside)
            {
                rightHeight -= slot;
                height -= slot;
            }
            var panel = new Rect((UiScale.Width - width) * 0.5f, Mathf.Max(0f, (UiScale.Height - height) * 0.5f), width, height);
            panelRect = panel;
            carriedDrag = null;
            carriedRow = null;
            if (listed)
            {
                InventoryGridGui.SolidPanel(panel);
            }
            else
            {
                InventoryGridGui.Panel(panel);
            }
            float x = panel.x + Padding;
            float y = panel.y + Padding;
            // How well it was built and what that works on (GL135): a furnace's heat and yield.
            string works = station.BurnsFuel ? "Heat/Yield" : "Yield";
            GUI.Label(new Rect(x, y, inner, 28f), $"{Current.DisplayName}   Efficiency {Current.Station.Quality * 100f:0}%  {works}   ({KeyBindings.Key("Interact", "E")} to close)");
            // GL956: a claimed stump is let go here; only then can tools cut it away.
            if (Current.Unclaim != null && GameUi.Button(new Rect(x + inner - 130f, y - 2f, 130f, 28f), "Unclaim"))
            {
                System.Action unclaim = Current.Unclaim;
                Close();
                unclaim();
                return;
            }
            y += 32f;

            DrawRecipeList(new Rect(x, y, listWidth, rightHeight), station, items);
            var right = new Rect(x + listWidth + 16f, y, inner - listWidth - 16f, rightHeight);
            DrawActive(right, station, items, out Rect inputSlots, out Rect fuelSlots, out Rect upgradeSlot);
            y += rightHeight + 12f;

            if (listed)
            {
                DrawItemList(panel, station, items, inputSlots, fuelSlots, upgradeSlot);
                return;
            }

            GUI.Label(new Rect(x, y, inner, 28f), "Your items: click to load (Shift half, Ctrl one), drag onto a slot, right-click to split");
            y += 30f;
            // Dragging works here as in the inventory (GL195): between your slots, or onto the station's input and
            // fuel slots, Shift carrying half and Ctrl one (GL191).
            var grid = new Vector2(x, y);
            var trashSlot = new Rect(panel.xMax - Padding - slot, y + InventoryGridGui.PlayerHeight(inventory) + InventoryGridGui.RowGap, slot, slot);
            InventoryDragResult mouse = drag.Handle(inventory, grid);
            if (mouse.Kind == InventoryDragKind.Clicked)
            {
                LoadClicked(station, items, mouse.Slot, mouse.Count);
            }
            else if (mouse.Kind == InventoryDragKind.DroppedOutside && !InventoryGridGui.Trash(items, mouse, trashSlot))
            {
                // Beyond the screen it drops on the ground (GL792), as from the inventory (GL768).
                if (!panel.Contains(mouse.Position))
                {
                    inventory.DropFromSlot(mouse.Slot, mouse.Count);
                }
                else
                {
                    DropOnStation(station, items, mouse, inputSlots, fuelSlots, upgradeSlot);
                }
            }
            InventoryGridGui.DrawPlayer(grid, inventory, drag.Pressed);
            InventoryGridGui.DrawTrash(trashSlot, drag.IsDragging);
            if (drag.IsDragging)
            {
                drag.DrawCarried(items);
            }
            else if (carriedDrag != null)
            {
                carriedDrag.DrawCarried(carriedRow);
            }
            else
            {
                InventoryGridGui.DrawTooltip();
            }
        }

        // The list inventory's half of the screen (prototype): a click loads a stack into the station as the grid's click
        // did, a drag onto the station's slots loads it there, onto the trash destroys it, and off the screen drops it.
        private void DrawItemList(Rect panel, CraftingStation station, Inventory items, Rect inputSlots, Rect fuelSlots, Rect upgradeSlot)
        {
            float x = panel.xMax - Padding - ListWidth;
            float y = panel.y + Padding;
            GUI.Label(new Rect(x, y, ListWidth, 28f), "Your items: click to load (Shift half, Ctrl one), drag onto a slot");
            y += 32f;
            const float trashHeight = 52f;
            var listArea = new Rect(x, y, ListWidth, panel.yMax - Padding - trashHeight - 8f - y);
            var trash = new Rect(x, listArea.yMax + 8f, ListWidth, trashHeight);
            itemList.Equipped = inventory.IsEquippedSlot;
            ListResult picked = itemList.Draw(listArea, items);
            bool over = itemList.IsDragging && trash.Contains(Event.current.mousePosition);
            ItemSlotGui.Fill(trash, over ? new Color(0.6f, 0.15f, 0.1f, 0.6f) : new Color(0f, 0f, 0f, 0.35f));
            GUI.Label(trash, "Trash: drop a stack here to destroy it", new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter });
            if (picked.Kind == InventoryDragKind.Clicked)
            {
                LoadClicked(station, items, picked.Slot, picked.Count);
            }
            else if (picked.Kind == InventoryDragKind.DroppedOutside && !InventoryGridGui.Trash(items, picked.AsDrag, trash))
            {
                if (!panel.Contains(picked.Position))
                {
                    inventory.DropFromSlot(picked.Slot, picked.Count);
                }
                else
                {
                    DropOnStation(station, items, picked.AsDrag, inputSlots, fuelSlots, upgradeSlot);
                }
            }
            if (itemList.IsDragging)
            {
                itemList.DrawCarried(items);
            }
            else if (carriedDrag != null)
            {
                carriedDrag.DrawCarried(carriedRow);
            }
            else
            {
                InventoryGridGui.DrawTooltip();
            }
        }

        // The station's recipes by unlock level, the station's own order within a level (GL481); kept until the station or its list changes.
        private CraftingStation sortedFor;
        private int sortedCount = -1;
        private System.Collections.Generic.List<Recipe> sortedRecipes;

        private System.Collections.Generic.List<Recipe> SortedRecipes(CraftingStation station)
        {
            if (sortedRecipes == null || sortedFor != station || sortedCount != station.Recipes.Count)
            {
                sortedRecipes = new System.Collections.Generic.List<Recipe>(System.Linq.Enumerable.OrderBy(station.ListedRecipes(), r => r.UnlockLevel));
                sortedFor = station;
                sortedCount = station.Recipes.Count;
            }
            return sortedRecipes;
        }


        // The left half (GL448): what can be made now and, with a lock, what the next level brings (GL450); recipes further
        // off stay hidden. Click a recipe to make only it (ML1) and pull one batch of its ingredients from your items
        // (GL80); click it again to let any start. Scrolls when the list is long.
        private void DrawRecipeList(Rect area, CraftingStation station, Inventory items)
        {
            recipeStyle ??= new GUIStyle(GUI.skin.button) { alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Clip };
            lockedStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip, normal = { textColor = new Color(0.6f, 0.6f, 0.6f) } };
            int shown = 0;
            foreach (Recipe recipe in SortedRecipes(station))
            {
                if (InSight(station, recipe))
                {
                    // The chosen recipe's row of woods (item 11) or its dropdowns (GL920) take rows of their own.
                    shown += 1 + ChoiceRows(station, recipe);
                }
            }
            const float rowHeight = 30f;
            var view = new Rect(0f, 0f, area.width - 18f, shown * rowHeight);
            listScroll = GUI.BeginScrollView(area, listScroll, view);
            float y = 0f;
            foreach (Recipe recipe in SortedRecipes(station))
            {
                if (!InSight(station, recipe))
                {
                    continue;
                }
                var row = new Rect(0f, y, view.width, rowHeight - 2f);
                string name = ListName(station, recipe);
                if (!Unlocked(station, recipe))
                {
                    // Locked (GL48, GL450): a lock, greyed, with the level it needs.
                    GUI.DrawTexture(new Rect(row.x + 4f, row.y + 4f, row.height - 8f, row.height - 8f), LockIcon, ScaleMode.ScaleToFit);
                    GUI.Label(new Rect(row.x + row.height + 2f, row.y, row.width - row.height, row.height), $"{name}  ({recipe.UnlockSkill} {recipe.UnlockLevel})", lockedStyle);
                }
                else
                {
                    bool chosen = IsChosen(station, recipe);
                    if (GameUi.Button(row, (chosen ? "▶ " : "   ") + name, recipeStyle))
                    {
                        // One entry for every wood (GL858): the variant the player's items can fill is the one made.
                        Recipe variant = chosen ? null : station.VariantFor(recipe, items);
                        Choose(station, variant, items);
                        openAxis = -1;
                    }
                    var choices = chosen ? station.Choices(recipe) : null;
                    if (chosen && recipe.Family != null)
                    {
                        y = DrawFamilyDropdowns(station, recipe, items, y, rowHeight, view.width);
                    }
                    else if (choices != null && choices.Count > 1)
                    {
                        // Item 11: the woods (or wools) it can be made from, one button each; the one in use marked.
                        y += rowHeight;
                        float indent = 18f;
                        float width = (view.width - indent) / choices.Count;
                        for (int i = 0; i < choices.Count; i++)
                        {
                            Recipe choice = choices[i];
                            var cell = new Rect(indent + i * width, y, width - 2f, rowHeight - 4f);
                            string label = (station.Chosen == choice ? "● " : "") + choice.VariantLabel;
                            if (GameUi.Button(cell, label) && station.Chosen != choice)
                            {
                                Choose(station, choice, items);
                            }
                        }
                    }
                    if (chosen && station.Chosen != null)
                    {
                        y = DrawGroupDropdowns(station, station.Chosen, items, y, rowHeight, view.width);
                    }
                }
                y += rowHeight;
            }
            GUI.EndScrollView();
        }

        // True when the listed recipe, or one of its swap variants or family (GL920), is the one picked.
        private static bool IsChosen(CraftingStation station, Recipe listed)
        {
            return station.Chosen != null && station.Listed(station.Chosen) == listed;
        }

        // A family's entry shows while any of its recipes is in sight (GL920); any other entry while its recipe is.
        private static bool InSight(CraftingStation station, Recipe listed)
        {
            return listed.Family == null ? station.IsInSight(listed) : station.Choices(listed).Exists(station.IsInSight);
        }

        // A family's entry is open while any of its recipes is unlocked (GL920).
        private static bool Unlocked(CraftingStation station, Recipe listed)
        {
            return listed.Family == null ? station.IsUnlocked(listed) : station.Choices(listed).Exists(station.IsUnlocked);
        }

        // The family's recipes the dropdowns offer: those in sight (GL450, GL920).
        private static System.Collections.Generic.List<Recipe> FamilyMembers(CraftingStation station, Recipe listed)
        {
            return station.Choices(listed).FindAll(station.IsInSight);
        }

        // Rows under a chosen entry: its woods (item 11), or a dropdown per axis plus the open one's options (GL920).
        private int ChoiceRows(CraftingStation station, Recipe listed)
        {
            if (!IsChosen(station, listed))
            {
                return 0;
            }
            if (listed.Family == null)
            {
                return (station.Choices(listed).Count > 1 ? 1 : 0) + GroupRows(station);
            }
            int rows = listed.Family.Axes.Count;
            if (openFamily == listed && openAxis >= 0 && openAxis < listed.Family.Axes.Count)
            {
                int options = RecipeFamily.Options(FamilyMembers(station, listed), openAxis).Count;
                rows += (options + OptionColumns - 1) / OptionColumns;
            }
            return rows + GroupRows(station);
        }

        // GL920: under a chosen family entry, a dropdown for each axis ("Arrowhead: Steel ▾"); the open one lists its options,
        // the one in use marked and those the player lacks the inputs for (or hasn't unlocked) greyed. Picking one keeps the
        // other axes (yew stays yew). Returns the y of the last row drawn.
        private float DrawFamilyDropdowns(CraftingStation station, Recipe listed, Inventory items, float y, float rowHeight, float width)
        {
            var members = FamilyMembers(station, listed);
            Recipe current = station.Chosen;
            const float indent = 18f;
            var axes = listed.Family.Axes;
            // GL937: the axis names' column as wide as the longest ("Material:"), so none is cut.
            float labelWidth = 96f;
            foreach (string axisName in axes)
            {
                labelWidth = Mathf.Max(labelWidth, GUI.skin.label.CalcSize(new GUIContent(axisName + ":")).x + 6f);
            }
            for (int axis = 0; axis < axes.Count; axis++)
            {
                y += rowHeight;
                bool open = openFamily == listed && openAxis == axis;
                GUI.Label(new Rect(indent, y, labelWidth, rowHeight - 4f), axes[axis] + ":");
                var button = new Rect(indent + labelWidth, y, width - indent - labelWidth, rowHeight - 4f);
                if (GameUi.Button(button, $"{current.FamilyChoice(axis)}  {(open ? "▴" : "▾")}", recipeStyle))
                {
                    openFamily = listed;
                    openAxis = open ? -1 : axis;
                }
                if (!open)
                {
                    continue;
                }
                var options = RecipeFamily.Options(members, axis);
                float cellWidth = (width - indent - labelWidth) / OptionColumns;
                for (int i = 0; i < options.Count; i++)
                {
                    if (i % OptionColumns == 0)
                    {
                        y += rowHeight;
                    }
                    Recipe pick = RecipeFamily.Pick(members, current, axis, options[i]);
                    bool locked = !station.IsUnlocked(pick);
                    bool greyed = locked || (!CraftingCheats.Free && !station.CanFill(pick, items));
                    var cell = new Rect(indent + labelWidth + (i % OptionColumns) * cellWidth, y, cellWidth - 2f, rowHeight - 4f);
                    Color previous = GUI.color;
                    bool wasEnabled = GUI.enabled;
                    if (greyed)
                    {
                        GUI.color = new Color(1f, 1f, 1f, 0.45f);
                    }
                    GUI.enabled = !locked;
                    string label = (pick == current ? "● " : "") + options[i];
                    // The text shrinks to the narrow cell rather than being cut ("● Copper", GL937).
                    if (GameUi.FittedButton(cell, label) && pick != null)
                    {
                        Choose(station, pick, items);
                        openAxis = -1;
                    }
                    GUI.enabled = wasEnabled;
                    GUI.color = previous;
                }
            }
            return y;
        }

        // GL966: the chosen recipe's inputs that take any of a group (sticks, cordage), each with a dropdown of its members.
        private static System.Collections.Generic.List<ItemGroup> PickableGroups(Recipe recipe)
        {
            var groups = new System.Collections.Generic.List<ItemGroup>();
            if (recipe == null)
            {
                return groups;
            }
            foreach (ItemAmount input in recipe.Inputs)
            {
                if (input.Group != null && input.Group.Members.Count > 1 && !groups.Contains(input.Group))
                {
                    groups.Add(input.Group);
                }
            }
            return groups;
        }

        // Rows the group dropdowns take under the chosen entry: one each, plus the open one's options.
        private int GroupRows(CraftingStation station)
        {
            int rows = 0;
            foreach (ItemGroup group in PickableGroups(station.Chosen))
            {
                rows++;
                if (group == openGroup)
                {
                    rows += (group.Members.Count + 1 + OptionColumns - 1) / OptionColumns;
                }
            }
            return rows;
        }

        // GL966: under the chosen entry, a dropdown for each group input ("Stick: Maple stick ▾"): Any, or one member, so the
        // station loads only that one. Members the player has none of are greyed. Returns the y of the last row drawn.
        private float DrawGroupDropdowns(CraftingStation station, Recipe recipe, Inventory items, float y, float rowHeight, float width)
        {
            const float indent = 18f;
            var groups = PickableGroups(recipe);
            float labelWidth = 96f;
            foreach (ItemGroup group in groups)
            {
                labelWidth = Mathf.Max(labelWidth, GUI.skin.label.CalcSize(new GUIContent(GroupLabel(group) + ":")).x + 6f);
            }
            foreach (ItemGroup group in groups)
            {
                y += rowHeight;
                bool open = openGroup == group;
                ItemDefinition pick = station.GroupPick(group);
                GUI.Label(new Rect(indent, y, labelWidth, rowHeight - 4f), GroupLabel(group) + ":");
                var button = new Rect(indent + labelWidth, y, width - indent - labelWidth, rowHeight - 4f);
                if (GameUi.Button(button, $"{(pick != null ? pick.DisplayName : "Any")}  {(open ? "▴" : "▾")}", recipeStyle))
                {
                    openGroup = open ? null : group;
                }
                if (!open)
                {
                    continue;
                }
                float cellWidth = (width - indent - labelWidth) / OptionColumns;
                for (int i = 0; i <= group.Members.Count; i++)
                {
                    if (i % OptionColumns == 0)
                    {
                        y += rowHeight;
                    }
                    ItemDefinition option = i == 0 ? null : group.Members[i - 1];
                    bool greyed = option != null && !CraftingCheats.Free && (items == null || items.Count(option) + station.Input.Count(option) == 0);
                    var cell = new Rect(indent + labelWidth + (i % OptionColumns) * cellWidth, y, cellWidth - 2f, rowHeight - 4f);
                    Color previous = GUI.color;
                    if (greyed)
                    {
                        GUI.color = new Color(1f, 1f, 1f, 0.45f);
                    }
                    string label = (option == pick ? "● " : "") + (option != null ? option.DisplayName : "Any");
                    if (GameUi.FittedButton(cell, label))
                    {
                        station.SetGroupPick(group, option);
                        openGroup = null;
                        if (!CraftingCheats.Free)
                        {
                            station.LoadFor(recipe, items);
                        }
                    }
                    GUI.color = previous;
                }
            }
            return y;
        }

        // A group's dropdown name: its display name ("Stick", "Cordage").
        private static string GroupLabel(ItemGroup group)
        {
            return group.DisplayName;
        }

        // Picks a recipe (null: any may start) and, for a new pick, clears the output and loads one batch from the player's items.
        private static void Choose(CraftingStation station, Recipe recipe, Inventory items)
        {
            bool changed = station.Chosen != recipe;
            station.Chosen = recipe;
            if (recipe != null && changed)
            {
                // What the last recipe made goes to the inventory, so it can't block the new one (GL444).
                if (!station.Output[0].IsEmpty)
                {
                    station.Output.MoveTo(0, items, keepApart: true);
                }
                // Free crafting (GL918) needs nothing loaded.
                if (!CraftingCheats.Free)
                {
                    station.LoadFor(recipe, items);
                }
            }
        }

        // The right half (GL448): the recipe being made, its inputs, the work and the output, then the fuel. Missing
        // ingredients get a red X in their slot and a line saying how many more are needed (GL449).
        private void DrawActive(Rect area, CraftingStation station, Inventory items, out Rect inputSlots, out Rect fuelSlots, out Rect upgradeSlot)
        {
            float slot = InventoryGridGui.SlotSize;
            float gap = InventoryGridGui.Gap;
            titleStyle ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, fontSize = GameUi.Font(16), clipping = TextClipping.Clip };
            detailStyle ??= new GUIStyle(GUI.skin.label) { fontSize = GameUi.Font(12), wordWrap = true, normal = { textColor = new Color(0.8f, 0.8f, 0.78f) } };
            missingStyle ??= new GUIStyle(GUI.skin.label) { fontSize = GameUi.Font(13), wordWrap = true, normal = { textColor = new Color(1f, 0.45f, 0.4f) } };

            float x = area.x;
            float y = area.y;
            Recipe shown = station.Chosen ?? station.Upcoming;
            string title = shown == null ? "Pick a recipe on the left" : shown.Output.Item != null ? ResultName(station, shown) : "?";
            GUI.Label(new Rect(x, y, area.width, 32f), title, titleStyle);
            y += 34f;
            // What it takes and, for the loaded ore, what it yields (GL127, GL128).
            string yield = YieldNote(station);
            string detail = shown != null ? Describe(shown) + (yield != null ? "   " + yield : "") : "Or load what you have: the station makes what it can.";
            if (CraftingCheats.Free)
            {
                detail = shown != null ? $"Free crafting: a strike makes {shown.Output.Count} at top quality, using nothing up." : "Free crafting: pick a recipe, then strike.";
            }
            JournalBook.FitLabel(new Rect(x, y, area.width, 32f), detail, detailStyle);
            y += 34f;

            // Three stacked sections (GL935): the input slots on top, the work (Strike / Idle) in the middle, the output
            // slot(s) at the bottom, so the station is narrow. Where the input slots are, for stacks dragged onto them (GL195).
            float inputWidth = station.Input.SlotCount * (slot + gap) - gap;
            inputSlots = new Rect(x, y, inputWidth + gap, slot);
            fuelSlots = Rect.zero;
            upgradeSlot = Rect.zero;
            StationRow(new Vector2(x, y), station.Input, inputDrag, items);
            InventoryGridGui.PullHalf(station.Input, items, true);
            string missing = !CraftingCheats.Free && shown != null && station.Chosen == shown ? DrawMissing(new Vector2(x, y), station, shown) : null;
            y += slot + gap;
            float workWidth = Mathf.Min(area.width, Mathf.Max(inputWidth, 2f * slot + gap));
            DrawWork(new Rect(x, y, workWidth, WorkRowHeight), station);
            y += WorkRowHeight;
            // Under the work, or beside the inputs when the window is short (GL937).
            var outputAt = outputBeside ? new Vector2(x + inputWidth + BesideGap, inputSlots.y) : new Vector2(x, y);
            StationRow(outputAt, station.Output, outputDrag, items);
            InventoryGridGui.PullHalf(station.Output, items, true);
            // What it's about to make, greyed out in the empty output slot (GL58).
            Recipe upcoming = station.Upcoming;
            if (upcoming != null && station.Output[0].IsEmpty)
            {
                ItemSlotGui.Ghost(new Rect(outputAt.x, outputAt.y, slot, slot), upcoming.Output.Item, upcoming.Output.Count, station.ResultPreview(upcoming).IconTint);
            }
            y += (outputBeside ? 0f : slot) + 8f;
            // Why it can't start: ingredients missing (GL449), or a different result in the output slot (GL61).
            string blocked = missing ?? Blocked(station);
            if (blocked != null)
            {
                // As tall as its lines need (GL912): three ingredients short is three lines.
                float height = Mathf.Max(58f, missingStyle.CalcHeight(new GUIContent(blocked), area.width));
                GUI.Label(new Rect(x, y, area.width, height), blocked, missingStyle);
                y += height - 58f;
            }
            y += 60f;
            if (station.BurnsFuel)
            {
                // GL937: the label as wide as its word in the typeface, so "Fuel" isn't cut to "Fue".
                float labelWidth = GUI.skin.label.CalcSize(new GUIContent("Fuel")).x + 4f;
                GUI.Label(new Rect(x, y + 18f, labelWidth, 28f), "Fuel");
                float fuelX = x + labelWidth + 4f;
                fuelSlots = new Rect(fuelX, y, slot, slot);
                StationRow(new Vector2(fuelX, y), station.Fuel, fuelDrag, items);
                InventoryGridGui.PullHalf(station.Fuel, items, true);
                float burnX = fuelX + slot + 12f;
                DrawBurn(new Rect(burnX, y, Mathf.Min(WorkWidth, area.xMax - burnX), slot), station);
            }
            else if (station.Upgrades != null)
            {
                // What's fitted to the station (GL703): a hammer on the flat rock cuts the strikes.
                float labelWidth = GUI.skin.label.CalcSize(new GUIContent("Fitted")).x + 4f;
                GUI.Label(new Rect(x, y + 18f, labelWidth, 28f), "Fitted");
                float fittedX = x + labelWidth + 4f;
                upgradeSlot = new Rect(fittedX, y, slot, slot);
                StationRow(new Vector2(fittedX, y), station.Upgrades, upgradeDrag, items);
                ItemStack upgrade = station.Upgrades[0];
                string note = upgrade.IsEmpty ? "A hammer fitted here cuts the strikes" : $"{upgrade.Item.DisplayName}: {upgrade.Item.Upgrade.StrikePower:0.#}x strikes";
                float noteX = fittedX + slot + 12f;
                var noteRect = new Rect(noteX, y, Mathf.Max(60f, area.xMax - noteX), slot);
                fittedNoteStyle ??= new GUIStyle(GUI.skin.label) { wordWrap = true, alignment = TextAnchor.MiddleLeft };
                GUI.Label(noteRect, note, fittedNoteStyle);
            }
        }

        // The width of a row of this many station slots.
        private static float SlotsWidth(int count)
        {
            return count * (InventoryGridGui.SlotSize + InventoryGridGui.Gap) - InventoryGridGui.Gap;
        }

        // The height of an input slot's have / need strip: over the slot's own count (24 px bold, bottom right).
        private const float CountStrip = 36f;

        // Sets the style to the largest size, up to the one given, at which the text fits the width (large counts, GL912).
        private static void FitWidth(GUIStyle style, string text, float width, int size)
        {
            var content = new GUIContent(text);
            style.fontSize = size;
            while (style.fontSize > 10 && style.CalcSize(content).x > width)
            {
                style.fontSize--;
            }
        }

        // A red X where each missing ingredient's count would be (GL449): on the slot holding some of it, else on the next
        // empty slot, over a ghost of the item. Returns "Need 3 more Stick" lines, or null when nothing is missing.
        private string DrawMissing(Vector2 topLeft, CraftingStation station, Recipe recipe)
        {
            float slot = InventoryGridGui.SlotSize;
            float gap = InventoryGridGui.Gap;
            xStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperLeft, fontStyle = FontStyle.Bold, fontSize = GameUi.Font(20), normal = { textColor = new Color(1f, 0.2f, 0.15f) } };
            var lines = new StringBuilder();
            int nextEmpty = 0;
            foreach (ItemAmount need in recipe.Inputs)
            {
                if (!need.IsSet)
                {
                    continue;
                }
                int have = station.Input.Count(need);
                bool isShort = have < need.Count;
                int at = -1;
                for (int i = 0; i < station.Input.SlotCount && at < 0; i++)
                {
                    if (need.Accepts(station.Input[i].Item))
                    {
                        at = i;
                    }
                }
                for (; at < 0 && nextEmpty < station.Input.SlotCount; nextEmpty++)
                {
                    if (station.Input[nextEmpty].IsEmpty)
                    {
                        at = nextEmpty;
                    }
                }
                if (at >= 0)
                {
                    var cell = new Rect(topLeft.x + at * (slot + gap), topLeft.y, slot, slot);
                    // Have / need on each input (GL500): red, with the icon greyed, when short.
                    // No padding or clipping: the skin's label padding cut the digits off (GL912).
                    countStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, padding = new RectOffset(0, 0, 0, 0), wordWrap = false, clipping = TextClipping.Overflow };
                    countStyle.normal.textColor = isShort ? new Color(1f, 0.25f, 0.2f) : new Color(0.9f, 0.9f, 0.85f);
                    if (isShort && have == 0)
                    {
                        ItemSlotGui.Ghost(cell, need.Item, need.Count);
                    }
                    else if (isShort)
                    {
                        Color previous = GUI.color;
                        GUI.color = new Color(0.25f, 0.25f, 0.25f, 0.6f);
                        GUI.DrawTexture(new Rect(cell.x + 2f, cell.y + 2f, slot - 4f, slot - 4f), Texture2D.whiteTexture);
                        GUI.color = previous;
                    }
                    // The strip is tall enough to hide the slot's own count, which would otherwise show half behind it (GL912).
                    var strip = new Rect(cell.x + 1f, cell.y + slot - CountStrip - 1f, slot - 2f, CountStrip);
                    ItemSlotGui.Fill(strip, new Color(0.08f, 0.08f, 0.1f, 1f));
                    string counts = $"{(need.Group != null ? have : station.Input.AmountOf(need.Item)):0.##}/{need.Count}";
                    FitWidth(countStyle, counts, strip.width - 6f, GameUi.Font(14));
                    GameUi.OutlinedLabel(strip, counts, countStyle);
                    if (isShort)
                    {
                        GameUi.OutlinedLabel(new Rect(cell.x + 5f, cell.y + 1f, slot - 10f, slot - CountStrip), "X", xStyle);
                    }
                }
                if (!isShort)
                {
                    continue;
                }
                if (lines.Length > 0)
                {
                    lines.Append('\n');
                }
                lines.Append($"Need {need.Count - have} more {need.DisplayName}");
            }
            return lines.Length > 0 ? lines.ToString() : null;
        }

        // "4 Stick", and when another recipe here makes the same thing, what from: "4 Stick (Maple wood)".
        private static string ListName(CraftingStation station, Recipe recipe)
        {
            if (recipe.Output.Item == null)
            {
                return "?";
            }
            if (recipe.Family != null)
            {
                // GL920: one entry for the family, its counts differing by choice.
                return recipe.Family.DisplayName;
            }
            string name = $"{recipe.Output.Count} {recipe.Output.Item.DisplayName}";
            foreach (Recipe choice in station.Choices(recipe))
            {
                if (choice.Output.Item != recipe.Output.Item)
                {
                    // Item 11: each wood saws into its own boards, so the entry names what they share: "4 Boards".
                    string kind = LastWord(recipe.Output.Item.DisplayName);
                    return $"{recipe.Output.Count} {char.ToUpperInvariant(kind[0])}{kind.Substring(1)}";
                }
            }
            foreach (Recipe other in station.ListedRecipes())
            {
                if (other != recipe && other.Output.Item == recipe.Output.Item && station.IsInSight(other))
                {
                    string from = recipe.Inputs.Count > 0 ? recipe.Inputs[0].DisplayName : "";
                    return from.Length > 0 ? $"{name} ({from})" : name;
                }
            }
            return name;
        }

        private static string LastWord(string text)
        {
            string trimmed = text.TrimEnd();
            int space = trimmed.LastIndexOf(' ');
            return space >= 0 ? trimmed.Substring(space + 1) : trimmed;
        }

        // What the recipe makes, by name (item 11): "Maple Stick" with maple wood loaded or the maple variant picked.
        private static string ResultName(CraftingStation station, Recipe recipe)
        {
            ItemStack preview = station.ResultPreview(recipe);
            if (preview.NamedMaterial == null && recipe.Output.Item.NamedByMaterial && recipe.VariantLabel.Length > 0)
            {
                return $"{recipe.VariantLabel} {recipe.Output.Item.DisplayName}";
            }
            return preview.Name;
        }

        // A padlock, drawn once (GL450).
        private static Texture2D LockIcon
        {
            get
            {
                if (lockIcon != null)
                {
                    return lockIcon;
                }
                const int size = 32;
                lockIcon = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, name = "Lock icon" };
                var colour = new Color(0.85f, 0.75f, 0.45f);
                for (int py = 0; py < size; py++)
                {
                    for (int px = 0; px < size; px++)
                    {
                        // The body with a keyhole, and the shackle: a ring standing on it.
                        bool body = px >= 6 && px <= 25 && py >= 2 && py <= 16;
                        bool keyhole = Mathf.Abs(px - 15.5f) <= 1.5f && py >= 6 && py <= 12;
                        float dx = px - 15.5f, dy = py - 18f;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        bool shackle = py >= 16 && r >= 6f && r <= 9f;
                        lockIcon.SetPixel(px, py, (body && !keyhole) || shackle ? colour : Color.clear);
                    }
                }
                lockIcon.Apply();
                return lockIcon;
            }
        }

        private static Texture2D lockIcon;

        // Fits one of the player's items to the station (GL703); one already fitted goes back to the slot it came from.
        private static void FitUpgrade(CraftingStation station, Inventory items, int slot)
        {
            ItemStack old = station.Upgrades[0];
            if (old.IsEmpty)
            {
                items.MoveTo(slot, station.Upgrades, 1);
                return;
            }
            ItemStack incoming = items.TakeAll(slot);
            items.Set(slot, old);
            station.Upgrades.Set(0, incoming);
        }

        // A click on one of the player's stacks (GL299): fuel (wood, sticks) goes to the fire first, and only what the
        // fuel slot can't take is loaded as an input; dragging it onto an input slot loads it there instead.
        private static void LoadClicked(CraftingStation station, Inventory items, int slot, int count)
        {
            ItemStack stack = items[slot];
            if (stack.IsEmpty)
            {
                return;
            }
            // A different one of a non-stackable already in a slot swaps in, the old one going back (GL501).
            if (stack.Item.MaxStack == 1)
            {
                for (int i = 0; i < station.Input.SlotCount; i++)
                {
                    ItemStack held = station.Input[i];
                    if (!held.IsEmpty && held.Item == stack.Item)
                    {
                        ItemStack incoming = items.TakeAll(slot);
                        items.Set(slot, held);
                        station.Input.Set(i, incoming);
                        return;
                    }
                }
            }
            // An upgrade for this station (GL703: a hammer on the flat rock) is fitted, not loaded.
            if (station.Upgrades != null && station.Upgrades.Accepts(0, stack.Item))
            {
                FitUpgrade(station, items, slot);
                return;
            }
            if (station.BurnsFuel && stack.Item.IsFuel)
            {
                count -= items.MoveTo(slot, station.Fuel, count);
                if (count <= 0 || items[slot].IsEmpty)
                {
                    return;
                }
            }
            station.Load(items, slot, count);
        }

        // A stack dragged from the player's slots and let go over the station (GL191, GL195): onto the input slots,
        // or onto the fuel slot if it burns. How many go is what the drag carried.
        private static void DropOnStation(CraftingStation station, Inventory items, InventoryDragResult drop, Rect inputRow, Rect fuelRow, Rect upgradeSlot)
        {
            ItemStack stack = items[drop.Slot];
            if (stack.IsEmpty)
            {
                return;
            }
            if (inputRow.Contains(drop.Position))
            {
                // Let go on a stack of the same item, whatever its quality, it combines with that stack (GL845), as a drag
                // between your own slots does; anywhere else on the row it loads as before.
                int target = InventoryGridGui.GridSlotNear(inputRow.position, station.Input, drop.Position, InventoryGridGui.RowGap * 0.5f);
                if (target >= 0 && Inventory.Combines(station.Input[target], stack.Item, stack.Contents))
                {
                    items.MoveToSlot(drop.Slot, station.Input, target, drop.Count);
                    return;
                }
                items.MoveTo(drop.Slot, station.Input, drop.Count);
            }
            else if (station.BurnsFuel && stack.Item.IsFuel && fuelRow.Contains(drop.Position))
            {
                // Same as the input row: dropped on a fuel stack of the same item, any quality, it combines with that stack.
                int fuelAt = -1;
                for (int i = 0; i < station.Fuel.SlotCount && fuelAt < 0; i++)
                {
                    if (Inventory.Combines(station.Fuel[i], stack.Item, stack.Contents))
                    {
                        fuelAt = i;
                    }
                }
                if (fuelAt >= 0)
                {
                    items.MoveToSlot(drop.Slot, station.Fuel, fuelAt, drop.Count);
                    return;
                }
                items.MoveTo(drop.Slot, station.Fuel, drop.Count);
            }
            else if (station.Upgrades != null && upgradeSlot.Contains(drop.Position) && station.Upgrades.Accepts(0, stack.Item))
            {
                FitUpgrade(station, items, drop.Slot);
            }
        }

        // One of the station's rows (GL792): a click takes the stack to your items as before; a drag let go elsewhere on
        // the screen takes it to your items, and beyond the screen drops it on the ground. The right click is left to
        // PullHalf (GL300).
        private void StationRow(Vector2 topLeft, Inventory row, InventoryDrag rowDrag, Inventory items)
        {
            InventoryDragResult result = rowDrag.HandleGrid(row, topLeft, splitOnRightClick: false);
            if (result.Kind == InventoryDragKind.Clicked)
            {
                row.MoveTo(result.Slot, items, result.Count, keepApart: true);
            }
            else if (result.Kind == InventoryDragKind.DroppedOutside)
            {
                if (panelRect.Contains(result.Position))
                {
                    row.MoveTo(result.Slot, items, result.Count, keepApart: true);
                }
                else
                {
                    inventory.DropFrom(row, result.Slot, result.Count);
                }
            }
            InventoryGridGui.DrawRow(topLeft, row, rowDrag.Pressed);
            if (rowDrag.IsDragging)
            {
                carriedDrag = rowDrag;
                carriedRow = row;
            }
        }

        // The smelting bar, or the anvil's Strike button, between input and output.
        private static void DrawWork(Rect area, CraftingStation station)
        {
            // Free crafting (GL918): a Strike button for whatever is picked, time recipes too.
            if (CraftingCheats.Free && station.Chosen != null)
            {
                if (GameUi.Button(new Rect(area.x, area.y + 8f, area.width, area.height - 16f), "Strike"))
                {
                    station.Strike();
                }
                return;
            }
            // The flat rock mends a tool with its ingot (GL360): a tool and its repair item in the inputs.
            if (station.Kind == StationKind.FlatRock && ToolRepair.FindPair(station.Input, out int toolSlot, out int itemSlot))
            {
                string ingot = station.Input[itemSlot].Item.DisplayName;
                if (GameUi.Button(new Rect(area.x, area.y + 8f, area.width, area.height - 16f), $"Repair (1 {ingot})"))
                {
                    ToolRepair.RepairFully(station.Input, toolSlot, itemSlot);
                }
                return;
            }
            bool strikes = station.Active != null ? station.Active.Work == RecipeWork.Strikes : station.Ready(RecipeWork.Strikes) != null;
            if (strikes)
            {
                string label = station.IsBusy ? $"Strike ({station.StrikesLeft} left)" : "Strike";
                if (GameUi.Button(new Rect(area.x, area.y + 8f, area.width, area.height - 16f), label))
                {
                    station.Strike();
                }
                return;
            }

            string status = station.NeedsFuel ? "Needs fuel"
                : station.IsBusy ? $"Working {Mathf.RoundToInt(station.Progress * 100f)}%"
                : "Idle";
            GUI.Label(new Rect(area.x, area.y, area.width, 28f), status);
            var bar = new Rect(area.x, area.y + 30f, area.width, 12f);
            GUI.Box(bar, GUIContent.none);
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * station.Progress, bar.height), Texture2D.whiteTexture);
        }

        // Moves an item that doesn't stack (a tool, a station) from the output into the inventory, if there's room.
        private void CollectUnstackable(CraftingStation station)
        {
            ItemStack made = station.Output[0];
            if (!made.IsEmpty && made.Item.MaxStack <= 1)
            {
                station.Output.MoveTo(0, inventory.Inventory);
                // A made tool with no room for it is announced and dropped (GL704).
                if (!station.Output[0].IsEmpty && !station.WorksUnattended)
                {
                    DropLeftovers(station.Output);
                }
            }
        }

        // Whatever of a station's slots the player had no room for (GL704): "Inventory full" and a sack on the ground.
        private void DropLeftovers(Inventory from)
        {
            for (int slot = 0; slot < from.SlotCount; slot++)
            {
                ItemStack stack = from[slot];
                if (stack.IsEmpty)
                {
                    continue;
                }
                inventory.NotifyFull(stack.Item);
                if (inventory.DropAhead(stack))
                {
                    from.Set(slot, ItemStack.Empty);
                }
            }
        }

        // "Take the Tin bun out first" when the upcoming recipe's result doesn't fit on what's waiting.
        private static string Blocked(CraftingStation station)
        {
            Recipe next = station.Upcoming;
            // Free crafting (GL918) takes no inputs and drops work under way, so only a full output holds it back.
            bool waits = !CraftingCheats.Free && next != null && (station.IsBusy || !next.HasInputs(station.Input));
            if (next == null || waits || station.OutputFits(next))
            {
                return null;
            }
            ItemStack waiting = station.Output[0];
            return waiting.Item == next.Output.Item ? "Output full: take it out" : $"Take the {waiting.Item.DisplayName} out first";
        }

        // How much the next run yields, when that isn't simply the recipe's count (GL127, GL128).
        private static string YieldNote(CraftingStation station)
        {
            Recipe next = station.Chosen ?? station.Upcoming;
            if (next == null)
            {
                return null;
            }
            float yield = station.YieldOf(next);
            // Smelts always show it, a full 100% too (GL443: the clay and brick furnaces showed nothing at 100%).
            if (next.Extracts == null && Mathf.Abs(yield - 1f) < 0.005f)
            {
                return null;
            }
            // A smelt's count is what pure mineral gives (GL192), so its yield is the ore's share times the efficiency.
            // The fuel burning counts too, with its factor shown when it isn't 1 (GL502).
            string fuel = next.Extracts != null && station.BurnsFuel && station.FuelFactor < 0.995f ? $" (fuel {station.FuelFactor * 100f:0}%)" : "";
            // Something made whole comes out whole, the yield going into its quality (GL842).
            if (!CraftingStation.BlendsInOutput(next.Output.Item))
            {
                return $"Station {yield * 100f:0}%: makes {next.Output.Count} at {station.ResultQuality(next) * 100f:0}% quality";
            }
            return $"Yield {yield * 100f:0}%{fuel}: {next.Output.Count * yield:0.##} of {next.Output.Count} a run";
        }

        // The fuel burning now as a bar that empties (GL35).
        private static void DrawBurn(Rect area, CraftingStation station)
        {
            string status = station.IsBurning ? $"Burning {station.BurnLeft:0} s" : "Out";
            GUI.Label(new Rect(area.x, area.y + 6f, area.width, 28f), status);
            var bar = new Rect(area.x, area.y + 30f, area.width, 12f);
            GUI.Box(bar, GUIContent.none);
            Color previous = GUI.color;
            GUI.color = new Color(1f, 0.55f, 0.15f);
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * station.BurnFraction, bar.height), Texture2D.whiteTexture);
            GUI.color = previous;
        }

        // "5 Chalcopyrite → 1 Copper bun · 4 s each"
        private static string Describe(Recipe recipe)
        {
            var text = new StringBuilder();
            foreach (ItemAmount input in recipe.Inputs)
            {
                if (!input.IsSet)
                {
                    continue;
                }
                if (text.Length > 0)
                {
                    text.Append(" + ");
                }
                text.Append($"{input.Count} {input.DisplayName}");
            }
            string work = recipe.Work == RecipeWork.Time ? $"{recipe.Amount:0.#} s each" : $"{recipe.Amount:0} strikes each";
            return $"{text} → {recipe.Output.Count} {recipe.Output.Item?.DisplayName} · {work}";
        }
    }
}
