using Clube.Core;
using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// A claimed boulder's screen (prototype, backlog 2026-11-24 item 9), laid out like a station's (backlog 2026-11-24b
    /// item 7): E at the boulder opens it. On the left its "Recipes": refining material, knapping a hand axe from a
    /// stone, and crushing ore (GL940); on the right the input slot, the work button and the output slots, and beside them the player's items that
    /// the chosen recipe can use (a click loads one into the input slot). Since GL896 it works like the Stump's screen: picking
    /// a recipe loads the first stack it can use, and your items show as the station's grid; Refine can be held (GL897).
    /// <para>
    /// Refining: the mix stays in the input slot and gets purer with each pass (<see cref="BoulderBashing.RefineIn"/>), and
    /// each material picked out of it builds up in an output slot of its own, a new slot showing as each new material
    /// comes out. Take All moves every output to the player's items. A new mix can't be loaded until the outputs are
    /// taken. The hand axe works the same way, a stone in, a hand axe out (<see cref="BoulderBashing.KnapIn"/>).
    /// Crush is held like Refine, an item of ore at a time into the outputs, by the rules of crushing in hand
    /// (<see cref="BoulderBashing.HoldCrushIn"/>).
    /// Whatever is left in the slots goes back to the player when the screen closes. Right clicking the boulder with a
    /// stone in hand still works without the screen.
    /// </para>
    /// </summary>
    [RequireComponent(typeof(BoulderBashing))]
    public class BoulderPanel : MonoBehaviour, IGuiDrawer
    {
        private const float Padding = 12f;
        private const float Width = 760f;
        private const float ListWidth = 900f;
        private const float RowHeight = 34f;
        private const float CloseDistance = 5f;

        // More than one mix ever gives: every material in the registry could come out of it.
        private const int OutputCapacity = 24;

        // The recipe rows, in the order of Job.
        private static readonly string[] RecipeNames = { "Refine material", "Stone hand axe", "Crush material" };

        private enum Job { Refine, Knap, Crush }

        private readonly Inventory input = new Inventory(1);
        private readonly Inventory output = new Inventory(OutputCapacity);
        private readonly InventoryListGui itemList = new InventoryListGui();
        private BoulderBashing bashing;
        private PlayerInventory inventory;
        private PlayerController player;
        private StationPanel stations;
        private Vector3 boulder;
        private int openedFrame;
        private Job chosen;
        private bool workHeld;
        private string lastResult;
        private readonly InventoryDrag drag = new InventoryDrag();
        private GUIStyle noteStyle;
        private GUIStyle recipeStyle;
        private GUIStyle titleStyle;
        private GUIStyle detailStyle;

        /// <summary>True while the screen is open.</summary>
        public bool IsOpen { get; private set; }

        private void Awake()
        {
            bashing = GetComponent<BoulderBashing>();
            inventory = GetComponent<PlayerInventory>();
            player = GetComponent<PlayerController>();
            stations = GetComponent<StationPanel>();
            bashing.Message += text => lastResult = IsOpen ? text : lastResult;
            itemList.Include = slot => inventory != null && inventory.Inventory != null && Usable(inventory.Inventory[slot]);
        }

        private void OnEnable()
        {
            GuiHost.Add(this);
        }

        private void OnDisable()
        {
            GuiHost.Remove(this);
            Close();
        }

        /// <summary>Opens the screen for the boulder at this world position.</summary>
        public void Open(Vector3 at)
        {
            boulder = at;
            IsOpen = true;
            openedFrame = Time.frameCount;
            lastResult = null;
            if (player != null)
            {
                player.IsInMenu = true;
            }
        }

        /// <summary>Closes the screen; what is still in its input and output slots goes back to the player's items.</summary>
        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }
            IsOpen = false;
            ReturnAll(input);
            ReturnAll(output);
            if (player != null)
            {
                player.IsInMenu = false;
            }
        }

        private void Update()
        {
            if (!IsOpen)
            {
                return;
            }
            // The press that opened the screen mustn't close it in the same frame; E closes it as it does a station's.
            var close = stations != null ? stations.CloseAction : null;
            bool closePressed = Time.frameCount != openedFrame && close != null && close.action.WasPressedThisFrame();
            bool tooFar = (boulder - transform.position).sqrMagnitude > CloseDistance * CloseDistance;
            if (closePressed || tooFar || (player != null && !player.enabled))
            {
                Close();
            }
        }

        // Whether the chosen recipe works on a stack.
        private bool Usable(ItemStack stack)
        {
            switch (chosen)
            {
                case Job.Refine: return bashing.CanRefine(stack);
                case Job.Knap: return bashing.CanKnap(stack);
                default: return bashing.CanCrush(stack);
            }
        }

        private bool HasOutputs()
        {
            for (int slot = 0; slot < output.SlotCount; slot++)
            {
                if (!output[slot].IsEmpty)
                {
                    return true;
                }
            }
            return false;
        }

        // Every stack of a row back to the player's items; what doesn't fit drops in front of the player, never lost.
        private void ReturnAll(Inventory from)
        {
            if (inventory == null || inventory.Inventory == null)
            {
                return;
            }
            for (int slot = 0; slot < from.SlotCount; slot++)
            {
                if (from[slot].IsEmpty)
                {
                    continue;
                }
                from.MoveTo(slot, inventory.Inventory, keepApart: true);
                ItemStack left = from[slot];
                if (!left.IsEmpty)
                {
                    inventory.NotifyFull(left.Item);
                    if (inventory.DropAhead(left))
                    {
                        from.Set(slot, ItemStack.Empty);
                    }
                }
            }
        }

        // A click on one of the player's stacks: into the input slot, when it is free and the outputs are taken.
        private void Load(int slot, int count)
        {
            Inventory items = inventory.Inventory;
            ItemStack stack = items[slot];
            if (!Usable(stack))
            {
                return;
            }
            if (!input[0].IsEmpty)
            {
                lastResult = $"Take the {input[0].Item.DisplayName.ToLowerInvariant()} out of the input slot first (click it)";
                return;
            }
            if (HasOutputs())
            {
                lastResult = "Take All the outputs before starting on something new";
                return;
            }
            items.MoveToSlot(slot, input, 0, Mathf.Max(1, count));
            lastResult = null;
        }

        int IGuiDrawer.GuiDepth => 0;

        void IGuiDrawer.DrawGui()
        {
            GameUi.Apply();
            if (!IsOpen || inventory == null || inventory.Inventory == null)
            {
                if (workHeld)
                {
                    workHeld = false;
                    bashing.ReleaseHold();
                }
                return;
            }
            noteStyle ??= new GUIStyle(GUI.skin.label) { wordWrap = true };
            recipeStyle ??= new GUIStyle(GUI.skin.button) { alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Overflow };
            titleStyle ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, fontSize = GameUi.Font(16), clipping = TextClipping.Clip };
            detailStyle ??= new GUIStyle(GUI.skin.label) { fontSize = GameUi.Font(12), wordWrap = true, normal = { textColor = new Color(0.8f, 0.8f, 0.78f) } };
            Inventory items = inventory.Inventory;
            float slot = InventoryGridGui.SlotSize;
            float gap = InventoryGridGui.Gap;
            bool listed = inventory.UsesList;
            // Laid out as the Stump's screen (GL896): the recipes and the work on top, your items' grid under them.
            float stationWidth = listed ? Width : Mathf.Max(Width, InventoryGridGui.RowWidth + Padding * 2f);
            float inner = stationWidth - Padding * 2f;
            float left = Mathf.Floor(inner * 0.36f);
            float workWidth = inner - left - 16f;
            // GL937: the recipe's description wraps at a readable size, and the panel grows by its extra lines.
            float detailHeight = DetailHeight(workWidth);
            float topHeight = 34f + detailHeight + 2f + 30f + slot + gap + RowHeight + 12f + 32f + 2f * (slot + gap);
            float height = Padding * 2f + 34f + topHeight + 30f + 30f + InventoryGridGui.PlayerHeight(inventory);
            float width = stationWidth;
            if (listed)
            {
                height = Mathf.Max(Padding * 2f + 34f + topHeight + 30f, Mathf.Min(UiScale.Height - 280f, 900f));
                width += ListWidth + Padding;
            }
            var panel = new Rect((UiScale.Width - width) * 0.5f, Mathf.Max(0f, (UiScale.Height - height) * 0.5f), width, height);
            InventoryGridGui.SolidPanel(panel);
            float x = panel.x + Padding;
            float y = panel.y + Padding;
            GUI.Label(new Rect(x, y, inner, 28f), $"Boulder   ({KeyBindings.Key("Interact", "E")} to close)");
            // GL956: a claimed boulder is let go here; only then can tools mine it away.
            if (GameUi.Button(new Rect(x + inner - 130f, y - 2f, 130f, 28f), "Unclaim"))
            {
                Vector3 at = boulder;
                Close();
                GetComponent<BoulderWorksites>()?.Unclaim(at);
                return;
            }
            y += 34f;

            // The recipes on the left, the work on the right, as at a station.
            DrawRecipes(new Rect(x, y, left, topHeight));
            var work = new Rect(x + left + 16f, y, workWidth, topHeight);
            Rect inputSlot = DrawWork(work);
            y += topHeight;
            if (lastResult != null)
            {
                GUI.Label(new Rect(x, y, inner, 26f), lastResult);
            }
            y += 30f;
            if (listed)
            {
                DrawItemList(panel);
            }
            else
            {
                DrawGrid(new Vector2(x, y + 30f), panel, inputSlot, items);
            }
            if (workHeld)
            {
                // The right-click path's bar and text (GL897), over the cursor holding the button.
                bashing.DrawHoldBar(Event.current.mousePosition + new Vector2(0f, -46f), input[0], chosen == Job.Crush);
            }
        }

        // The recipe rows, as the station's list draws them (GL896): a click picks one and loads what it uses.
        private void DrawRecipes(Rect area)
        {
            GUI.Label(new Rect(area.x, area.y, area.width, 26f), "Recipes");
            for (int i = 0; i < RecipeNames.Length; i++)
            {
                var row = new Rect(area.x, area.y + 30f + i * (RowHeight + 4f), area.width, RowHeight);
                if (GameUi.Button(row, (i == (int)chosen ? "▶ " : "   ") + RecipeNames[i], recipeStyle))
                {
                    Choose((Job)i);
                }
            }
        }

        // Picks a recipe as a station does (GL896): what the last one made goes to the player's items, what the new one
        // can't use goes back, and the first stack of the player's that it can use moves into the input slot.
        private void Choose(Job recipe)
        {
            chosen = recipe;
            lastResult = null;
            if (!input[0].IsEmpty && !Usable(input[0]))
            {
                ReturnAll(input);
            }
            if (!input[0].IsEmpty)
            {
                return;
            }
            ReturnAll(output);
            Inventory items = inventory.Inventory;
            for (int slot = 0; slot < items.SlotCount; slot++)
            {
                if (Usable(items[slot]))
                {
                    Load(slot, items[slot].Count);
                    return;
                }
            }
            lastResult = Pick("Nothing in your items to refine", "You have no stone, bone or flint to knap", "You have no ore to crush");
        }

        // The text for the chosen recipe.
        private string Pick(string refine, string knap, string crush)
        {
            return chosen == Job.Refine ? refine : chosen == Job.Knap ? knap : crush;
        }

        // What the picked recipe does.
        private string Detail => Pick(
            "Pick the impurities out of a mixed stack, a pass at a time. Hold Refine to keep going.",
            "Knock one stone, bone or flint into a hand axe.",
            $"Crush material (stone or ore) an item at a time: some of its stone comes off as crushed stone. Needs {bashing.CrushRequirement.Skill} {bashing.CrushRequirement.Level}. Hold Crush to keep going.");

        // The description's height at this width: as many lines as it wraps to, at least one row.
        private float DetailHeight(float width)
        {
            return Mathf.Max(32f, detailStyle.CalcHeight(new GUIContent(Detail), width));
        }

        // The recipe's name and what it does, then the input slot, the button that does the work, and the output slots
        // under them with Take All. Returns where the input slot is, for stacks dragged onto it.
        private Rect DrawWork(Rect area)
        {
            Inventory items = inventory.Inventory;
            float slot = InventoryGridGui.SlotSize;
            float gap = InventoryGridGui.Gap;
            float x = area.x;
            float y = area.y;
            GUI.Label(new Rect(x, y, area.width, 32f), Pick("Refine material", "Hand axe", "Crush material"), titleStyle);
            y += 34f;
            float detailHeight = DetailHeight(area.width);
            GUI.Label(new Rect(x, y, area.width, detailHeight), Detail, detailStyle);
            y += detailHeight + 2f;

            GUI.Label(new Rect(x, y, 120f, 28f), "Input");
            y += 30f;
            var inputRect = new Rect(x, y, slot, slot);
            // A click on the input slot takes the stack back.
            if (InventoryGridGui.Slot(new Vector2(x, y), input[0], false, null, null) && !input[0].IsEmpty)
            {
                ReturnAll(input);
            }
            // Stacked as at a station (GL935): the input, the work button under it, then the outputs.
            var button = new Rect(x, y + slot + gap, 170f, RowHeight);
            bool lacksSkill = chosen == Job.Crush && !bashing.HasCrushSkill;
            bool usable = Usable(input[0]) && !lacksSkill;
            GUI.enabled = usable;
            if (chosen == Job.Knap)
            {
                if (GameUi.Button(button, "Make"))
                {
                    bashing.KnapIn(input, 0, output);
                }
            }
            else
            {
                // Held, it keeps working at the right-click path's pace (GL897, GL940); only the repaint counts, once a frame.
                bool held = GUI.RepeatButton(button, chosen == Job.Refine ? "Refine (hold)" : "Crush (hold)") && usable;
                if (Event.current.type == EventType.Repaint)
                {
                    if (held)
                    {
                        held = chosen == Job.Refine
                            ? bashing.HoldRefineIn(input, 0, output)
                            : bashing.HoldCrushIn(input, 0, output, boulder);
                    }
                    else if (workHeld)
                    {
                        bashing.ReleaseHold();
                    }
                    workHeld = held;
                }
            }
            GUI.enabled = true;
            var note = new Rect(x + slot + 12f, y, area.xMax - x - slot - 12f, slot);
            if (lacksSkill)
            {
                GUI.Label(note, bashing.CrushSkillNeeded, noteStyle);
            }
            else if (!input[0].IsEmpty && chosen != Job.Knap)
            {
                GUI.Label(note, $"{bashing.QualityOf(input[0])} now", noteStyle);
            }
            else if (input[0].IsEmpty)
            {
                GUI.Label(note, HasOutputs() ? "Take the outputs to start on something new" : "Click one of your items to load it", noteStyle);
            }
            y += slot + gap + RowHeight + 12f;

            // The outputs: one slot per material picked out, wrapping into rows; a click takes one stack.
            GUI.Label(new Rect(x, y, 160f, 28f), "Output");
            bool any = HasOutputs();
            GUI.enabled = any;
            if (GameUi.Button(new Rect(area.xMax - 120f, y - 4f, 120f, 28f), "Take All"))
            {
                ReturnAll(output);
            }
            GUI.enabled = true;
            y += 32f;
            int across = Mathf.Max(1, Mathf.FloorToInt((area.width + gap) / (slot + gap)));
            int shown = 0;
            for (int i = 0; i < output.SlotCount; i++)
            {
                if (output[i].IsEmpty)
                {
                    continue;
                }
                var at = new Vector2(x + (shown % across) * (slot + gap), y + (shown / across) * (slot + gap));
                if (InventoryGridGui.Slot(at, output[i], false, null, null))
                {
                    output.MoveTo(i, items, keepApart: true);
                }
                shown++;
            }
            if (!any)
            {
                GUI.Label(new Rect(x, y, area.width, slot), Pick("What's picked out of the mix builds up here", "The hand axe comes out here", "The crushed ore and crushed stone come out here"), noteStyle);
            }
            return inputRect;
        }

        // Your items as the station shows them (GL896): click to load (Shift half, Ctrl one), drag onto the input slot to
        // load, off the screen to drop.
        private void DrawGrid(Vector2 grid, Rect panel, Rect inputSlot, Inventory items)
        {
            GUI.Label(new Rect(grid.x, grid.y - 30f, panel.width - Padding * 2f, 28f), "Your items: click to load (Shift half, Ctrl one), or drag onto the input slot");
            InventoryDragResult mouse = drag.Handle(inventory, grid);
            if (mouse.Kind == InventoryDragKind.Clicked)
            {
                Load(mouse.Slot, mouse.Count);
            }
            else if (mouse.Kind == InventoryDragKind.DroppedOutside)
            {
                if (inputSlot.Contains(mouse.Position))
                {
                    Load(mouse.Slot, mouse.Count);
                }
                else if (!panel.Contains(mouse.Position))
                {
                    inventory.DropFromSlot(mouse.Slot, mouse.Count);
                }
            }
            InventoryGridGui.DrawPlayer(grid, inventory, drag.Pressed);
            if (drag.IsDragging)
            {
                drag.DrawCarried(items);
            }
            else
            {
                InventoryGridGui.DrawTooltip();
            }
        }

        // The list inventory's half of the screen: the player's items the chosen recipe can use; a click loads one.
        private void DrawItemList(Rect panel)
        {
            Inventory items = inventory.Inventory;
            float x = panel.xMax - Padding - ListWidth;
            float y = panel.y + Padding;
            GUI.Label(new Rect(x, y, ListWidth, 28f), Pick("Your mixed stacks", "Your stones", "Your ore") + ": click to load (Shift half, Ctrl one)");
            y += 32f;
            itemList.Equipped = inventory.IsEquippedSlot;
            ListResult picked = itemList.Draw(new Rect(x, y, ListWidth, panel.yMax - Padding - y), items);
            if (picked.Kind == InventoryDragKind.Clicked || picked.Kind == InventoryDragKind.DroppedOutside)
            {
                Load(picked.Slot, picked.Count);
            }
            if (itemList.IsDragging)
            {
                itemList.DrawCarried(items);
            }
            else
            {
                InventoryGridGui.DrawTooltip();
            }
        }
    }
}
