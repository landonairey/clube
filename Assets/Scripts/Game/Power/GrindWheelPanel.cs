using Clube.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Clube.Game
{
    /// <summary>
    /// The screen for a <see cref="GrindWheel"/> the player opened (GL983): its 4 input slots and 4 output slots side by
    /// side with the grinding bar under them, the player's items below. Click one of your stacks to put it in the inputs
    /// (Shift half, Ctrl one) or drag it onto an input slot; click a slot of the wheel to take it; right-click takes half.
    /// Frees the cursor while open; E or Escape closes it, as does walking away or the wheel losing power. Added to the
    /// player at runtime by the first wheel opened.
    /// </summary>
    public class GrindWheelPanel : MonoBehaviour, IGuiDrawer
    {
        private const float Padding = 12f;
        private const float CloseDistance = 5f;

        private PlayerInventory inventory;
        private PlayerController player;
        private int openedFrame;
        private readonly InventoryDrag drag = new InventoryDrag();
        private readonly InventoryDrag inputDrag = new InventoryDrag();
        private readonly InventoryDrag outputDrag = new InventoryDrag();

        /// <summary>The wheel open, or null when closed.</summary>
        public GrindWheel Current { get; private set; }

        public bool IsOpen => Current != null;

        private void Awake()
        {
            inventory = GetComponent<PlayerInventory>();
            player = GetComponent<PlayerController>();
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

        public void Open(GrindWheel wheel)
        {
            Close();
            Current = wheel;
            drag.Reset();
            inputDrag.Reset();
            outputDrag.Reset();
            openedFrame = Time.frameCount;
            if (player != null)
            {
                player.IsInMenu = true;
            }
        }

        public void Close()
        {
            if (ReferenceEquals(Current, null))
            {
                return;
            }
            Current = null;
            if (player != null)
            {
                player.IsInMenu = false;
            }
        }

        private void Update()
        {
            if (ReferenceEquals(Current, null))
            {
                return;
            }
            if (Current == null)
            {
                Close();
                return;
            }
            Keyboard keys = Keyboard.current;
            bool closePressed = Time.frameCount != openedFrame && (KeyBindings.WasPressed("Interact") || (keys != null && keys.escapeKey.wasPressedThisFrame));
            bool tooFar = (Current.transform.position - transform.position).sqrMagnitude > CloseDistance * CloseDistance;
            if (closePressed || tooFar || !Current.IsPowered || (player != null && !player.enabled))
            {
                Close();
            }
        }

        int IGuiDrawer.GuiDepth => 0;

        void IGuiDrawer.DrawGui()
        {
            GameUi.Apply();
            if (Current == null || inventory == null)
            {
                return;
            }
            Inventory input = Current.Input;
            Inventory output = Current.Output;
            Inventory items = inventory.Inventory;
            float slots = GrindWheel.SlotCount * InventoryGridGui.SlotSize + (GrindWheel.SlotCount - 1) * InventoryGridGui.Gap;
            float width = InventoryGridGui.RowWidth + Padding * 2f;
            float height = Padding * 2f + 32f + 26f + InventoryGridGui.SlotSize + 12f + 26f + 16f + 30f + InventoryGridGui.PlayerHeight(inventory);
            // Kept on screen from the top, so the wheel's slots always show over a long inventory.
            var panel = new Rect((UiScale.Width - width) * 0.5f, Mathf.Max(10f, (UiScale.Height - height) * 0.5f), width, height);
            InventoryGridGui.Panel(panel);
            float x = panel.x + Padding;
            float y = panel.y + Padding;
            GUI.Label(new Rect(x, y, width - Padding * 2f, 28f), $"{Current.DisplayName}   ({KeyBindings.Key("Interact", "E")} to close)");
            y += 32f;

            float outputX = panel.xMax - Padding - slots;
            GUI.Label(new Rect(x, y, slots, 24f), "Input");
            GUI.Label(new Rect(outputX, y, slots, 24f), "Output");
            y += 26f;
            var inputTopLeft = new Vector2(x, y);
            var outputTopLeft = new Vector2(outputX, y);
            var inputArea = new Rect(x, y, slots, InventoryGridGui.SlotSize);
            GUI.Label(new Rect(x + slots, y + InventoryGridGui.SlotSize * 0.5f - 14f, outputX - x - slots, 28f), "→", CenteredLabel());
            y += InventoryGridGui.SlotSize + 12f;

            var bar = new Rect(x, y, panel.width - Padding * 2f, 10f);
            GUI.Box(bar, GUIContent.none);
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * Current.Progress, bar.height), Texture2D.whiteTexture);
            y += 14f;
            GUI.Label(new Rect(x, y, panel.width - Padding * 2f, 24f), Status(input, output));
            y += 26f + 16f;

            GUI.Label(new Rect(x, y, width - Padding * 2f, 28f), "Your items: click to grind (Shift half, Ctrl one), drag onto an input slot");
            y += 30f;
            var grid = new Vector2(x, y);
            var playerArea = new Rect(grid.x, grid.y, InventoryGridGui.RowWidth, InventoryGridGui.PlayerHeight(inventory));

            TakeOut(inputDrag.HandleGrid(input, inputTopLeft), input, items, playerArea, panel);
            TakeOut(outputDrag.HandleGrid(output, outputTopLeft), output, items, playerArea, panel);

            InventoryDragResult mouse = drag.Handle(inventory, grid);
            if (mouse.Kind == InventoryDragKind.Clicked)
            {
                items.MoveTo(mouse.Slot, input, mouse.Count);
            }
            else if (mouse.Kind == InventoryDragKind.DroppedOutside && !panel.Contains(mouse.Position))
            {
                inventory.DropFromSlot(mouse.Slot, mouse.Count);
            }
            else if (mouse.Kind == InventoryDragKind.DroppedOutside && inputArea.Contains(mouse.Position))
            {
                int target = InventoryGridGui.GridSlotNear(inputTopLeft, input, mouse.Position, InventoryGridGui.Gap);
                if (target < 0 || items.MoveToSlot(mouse.Slot, input, target, mouse.Count) == 0 && input[target].IsEmpty)
                {
                    items.MoveTo(mouse.Slot, input, mouse.Count);
                }
            }

            InventoryGridGui.DrawGrid(inputTopLeft, input, inputDrag.Pressed);
            InventoryGridGui.PullHalf(input, items, false);
            InventoryGridGui.DrawGrid(outputTopLeft, output, outputDrag.Pressed);
            InventoryGridGui.PullHalf(output, items, false);
            InventoryGridGui.DrawPlayer(grid, inventory, drag.Pressed);
            if (inputDrag.IsDragging)
            {
                inputDrag.DrawCarried(input);
            }
            else if (outputDrag.IsDragging)
            {
                outputDrag.DrawCarried(output);
            }
            else if (drag.IsDragging)
            {
                drag.DrawCarried(items);
            }
            else
            {
                InventoryGridGui.DrawTooltip();
            }
        }

        // A click on a slot of the wheel, or a drag from it onto your items, takes it; let go off the screen, it drops.
        private void TakeOut(InventoryDragResult result, Inventory from, Inventory items, Rect playerArea, Rect panel)
        {
            if (result.Kind == InventoryDragKind.Clicked
                || (result.Kind == InventoryDragKind.DroppedOutside && playerArea.Contains(result.Position)))
            {
                from.MoveTo(result.Slot, items, result.Count);
            }
            else if (result.Kind == InventoryDragKind.DroppedOutside && !panel.Contains(result.Position))
            {
                inventory.DropFrom(from, result.Slot, result.Count);
            }
        }

        private string Status(Inventory input, Inventory output)
        {
            if (Current.IsGrinding)
            {
                return $"Grinding {Mathf.RoundToInt(Current.Progress * 100f)}%";
            }
            if (Current.Table == null || Grinding.NextSlot(input, Current.Table) < 0)
            {
                return InputHoldsSomething(input) ? "Nothing here grinds finer" : "Add ore or stone to grind";
            }
            return "The outputs are full";
        }

        private static bool InputHoldsSomething(Inventory input)
        {
            for (int slot = 0; slot < input.SlotCount; slot++)
            {
                if (!input[slot].IsEmpty)
                {
                    return true;
                }
            }
            return false;
        }

        private static GUIStyle centered;

        private static GUIStyle CenteredLabel()
        {
            centered ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 24 };
            return centered;
        }
    }
}
