using Clube.Core;
using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// Draws inventory slots as a grid with IMGUI (GL7, GL20), shared by the inventory screen
    /// and the station and merchant screens so every screen shows items the same way: the
    /// player's backpack above and the hotbar row below, or any run of slots in a row. Each
    /// draw returns the slot clicked, if any, and leaves what a click does to the screen.
    /// </summary>
    public static class InventoryGridGui
    {
        public const int Columns = 9;
        public const float SlotSize = GameUi.SlotSize;
        public const float Gap = GameUi.SlotGap;
        public const float RowGap = 14f;

        private static readonly Color PanelColor = new Color(0.08f, 0.09f, 0.1f, 0.92f);

        private static GUIStyle trashStyle;
        private static GUIStyle trashHintStyle;

        /// <summary>
        /// The trash slot (GL173), in the inventory and the station screens (GL224): a slot marked Trash, lit while a stack
        /// is carried over it, with a hint to its left.
        /// </summary>
        public static void DrawTrash(Rect slot, bool dragging)
        {
            bool over = dragging && slot.Contains(Event.current.mousePosition);
            ItemSlotGui.Draw(slot, ItemStack.Empty, over);
            trashStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            trashHintStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleRight };
            GUI.Label(slot, "Trash", trashStyle);
            GUI.Label(new Rect(slot.x - 228f, slot.y, 220f, slot.height), "Drop a stack here to destroy it", trashHintStyle);
        }

        /// <summary>Destroys what a drag let go over the trash slot: the part dragged, or the whole stack. True when it did.</summary>
        public static bool Trash(Inventory items, InventoryDragResult drop, Rect slot)
        {
            if (drop.Kind != InventoryDragKind.DroppedOutside || !slot.Contains(drop.Position) || items[drop.Slot].IsEmpty)
            {
                return false;
            }
            if (drop.Count >= items[drop.Slot].Count)
            {
                items.TakeAll(drop.Slot);
            }
            else
            {
                items.RemoveAt(drop.Slot, drop.Count);
            }
            return true;
        }

        /// <summary>A screen's background with nothing showing through (list inventory prototype): the HUD behind it stays hidden.</summary>
        public static void SolidPanel(Rect area)
        {
            Color previous = GUI.color;
            GUI.color = new Color(PanelColor.r, PanelColor.g, PanelColor.b, 1f);
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        /// <summary>A screen's background: nearly opaque, so the world doesn't show through the slots.</summary>
        public static void Panel(Rect area)
        {
            Color previous = GUI.color;
            GUI.color = PanelColor;
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        /// <summary>Width of a full row of <see cref="Columns"/> slots.</summary>
        public static float RowWidth => Columns * SlotSize + (Columns - 1) * Gap;

        /// <summary>Height of the player's backpack rows, the gap and the hotbar row.</summary>
        public static float PlayerHeight(PlayerInventory player)
        {
            int rows = BackpackRows(player);
            return rows * (SlotSize + Gap) - Gap + RowGap + SlotSize;
        }

        /// <summary>
        /// The player's slots: backpack rows from <paramref name="topLeft"/>, then the hotbar row
        /// (numbered like the hotbar). Returns the slot clicked, or -1.
        /// </summary>
        /// <param name="selected">A slot to draw highlighted, or -1.</param>
        /// <param name="corner">Optional small text for a slot's lower left, e.g. a price; null for none.</param>
        /// <param name="marked">More slots to draw highlighted (the merchant's Ctrl-picked group, GL305), or null.</param>
        public static int DrawPlayer(Vector2 topLeft, PlayerInventory player, int selected, System.Func<ItemStack, string> corner = null,
            System.Collections.Generic.ICollection<int> marked = null)
        {
            Inventory items = player.Inventory;
            int hotbar = player.HotbarSlots;
            int clicked = -1;
            for (int slot = hotbar; slot < items.SlotCount; slot++)
            {
                int index = slot - hotbar;
                var position = new Vector2(topLeft.x + (index % Columns) * (SlotSize + Gap), topLeft.y + (index / Columns) * (SlotSize + Gap));
                if (Slot(position, items[slot], slot == selected || (marked != null && marked.Contains(slot)), null, corner))
                {
                    clicked = slot;
                }
            }
            float hotbarTop = topLeft.y + BackpackRows(player) * (SlotSize + Gap) - Gap + RowGap;
            for (int slot = 0; slot < hotbar; slot++)
            {
                var position = new Vector2(topLeft.x + slot * (SlotSize + Gap), hotbarTop);
                if (Slot(position, items[slot], slot == selected || (marked != null && marked.Contains(slot)), null, corner))
                {
                    clicked = slot;
                }
            }
            return clicked;
        }

        /// <summary>
        /// The player's slot under a point, laid out as <see cref="DrawPlayer"/> draws them from
        /// <paramref name="topLeft"/>; -1 when the point is on no slot (GL71's drag and drop).
        /// </summary>
        public static int PlayerSlotAt(Vector2 topLeft, PlayerInventory player, Vector2 point)
        {
            return PlayerSlotNear(topLeft, player, point, 0f);
        }

        /// <summary>
        /// The slot of a grid drawn by <see cref="DrawGrid"/> nearest a point, when the point is on it or within
        /// <paramref name="reach"/> pixels of it; -1 otherwise (GL367: dragging inside a chest).
        /// </summary>
        public static int GridSlotNear(Vector2 topLeft, Inventory items, Vector2 point, float reach)
        {
            int nearest = -1;
            float nearestDistance = float.MaxValue;
            for (int slot = 0; slot < items.SlotCount; slot++)
            {
                var rect = new Rect(topLeft.x + (slot % Columns) * (SlotSize + Gap), topLeft.y + (slot / Columns) * (SlotSize + Gap), SlotSize, SlotSize);
                float dx = Mathf.Max(Mathf.Max(rect.xMin - point.x, 0f), point.x - rect.xMax);
                float dy = Mathf.Max(Mathf.Max(rect.yMin - point.y, 0f), point.y - rect.yMax);
                float distance = dx * dx + dy * dy;
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = slot;
                }
            }
            return nearestDistance <= reach * reach ? nearest : -1;
        }

        /// <summary>
        /// The player's slot nearest a point, when the point is on it or within
        /// <paramref name="reach"/> pixels of it; -1 otherwise. A drop in the gap between two slots
        /// still lands on the closer one.
        /// </summary>
        public static int PlayerSlotNear(Vector2 topLeft, PlayerInventory player, Vector2 point, float reach)
        {
            Inventory items = player.Inventory;
            int hotbar = player.HotbarSlots;
            float hotbarTop = topLeft.y + BackpackRows(player) * (SlotSize + Gap) - Gap + RowGap;
            int nearest = -1;
            float nearestDistance = float.MaxValue;
            for (int slot = 0; slot < items.SlotCount; slot++)
            {
                Rect rect;
                if (slot < hotbar)
                {
                    rect = new Rect(topLeft.x + slot * (SlotSize + Gap), hotbarTop, SlotSize, SlotSize);
                }
                else
                {
                    int index = slot - hotbar;
                    rect = new Rect(topLeft.x + (index % Columns) * (SlotSize + Gap), topLeft.y + (index / Columns) * (SlotSize + Gap), SlotSize, SlotSize);
                }
                float dx = Mathf.Max(Mathf.Max(rect.xMin - point.x, 0f), point.x - rect.xMax);
                float dy = Mathf.Max(Mathf.Max(rect.yMin - point.y, 0f), point.y - rect.yMax);
                float distance = dx * dx + dy * dy;
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = slot;
                }
            }
            return nearestDistance <= reach * reach ? nearest : -1;
        }

        /// <summary>A row of an inventory's slots from <paramref name="topLeft"/>. Returns the slot clicked, or -1.</summary>
        public static int DrawRow(Vector2 topLeft, Inventory items, int selected = -1)
        {
            int clicked = -1;
            RightClicked = -1;
            for (int slot = 0; slot < items.SlotCount; slot++)
            {
                var position = new Vector2(topLeft.x + slot * (SlotSize + Gap), topLeft.y);
                CatchRightClick(position, items, slot);
                if (Slot(position, items[slot], slot == selected, null, null))
                {
                    clicked = slot;
                }
            }
            return clicked;
        }

        /// <summary>The height of an inventory laid out in rows of <see cref="Columns"/> (<see cref="DrawGrid"/>).</summary>
        public static float GridHeight(Inventory items)
        {
            int rows = Mathf.Max(1, (items.SlotCount + Columns - 1) / Columns);
            return rows * (SlotSize + Gap) - Gap;
        }

        /// <summary>An inventory's slots in rows of <see cref="Columns"/> from <paramref name="topLeft"/> (a chest, GL249). Returns the slot clicked, or -1.</summary>
        public static int DrawGrid(Vector2 topLeft, Inventory items, int selected = -1)
        {
            int clicked = -1;
            RightClicked = -1;
            for (int slot = 0; slot < items.SlotCount; slot++)
            {
                var position = new Vector2(topLeft.x + (slot % Columns) * (SlotSize + Gap), topLeft.y + (slot / Columns) * (SlotSize + Gap));
                CatchRightClick(position, items, slot);
                if (Slot(position, items[slot], slot == selected, null, null))
                {
                    clicked = slot;
                }
            }
            return clicked;
        }

        /// <summary>
        /// The slot of the last <see cref="DrawRow"/> or <see cref="DrawGrid"/> right-clicked this event, or -1: a station's or
        /// a chest's screen pulls half of it to the player (GL300).
        /// </summary>
        public static int RightClicked { get; private set; } = -1;

        /// <summary>Moves half (rounded up) of a right-clicked slot of another inventory into the player's (GL300).</summary>
        public static void PullHalf(Inventory from, Inventory to, bool keepApart)
        {
            if (RightClicked < 0 || RightClicked >= from.SlotCount || from[RightClicked].IsEmpty)
            {
                return;
            }
            int half = Mathf.Max(1, (from[RightClicked].Count + 1) / 2);
            from.MoveTo(RightClicked, to, half, keepApart);
            RightClicked = -1;
        }

        private static void CatchRightClick(Vector2 position, Inventory items, int slot)
        {
            Event current = Event.current;
            if (current.type == EventType.MouseDown && current.button == 1 && !items[slot].IsEmpty
                && new Rect(position.x, position.y, SlotSize, SlotSize).Contains(current.mousePosition))
            {
                RightClicked = slot;
                current.Use();
            }
        }

        /// <summary>One slot as a button. True when clicked.</summary>
        public static bool Slot(Vector2 position, ItemStack stack, bool selected, string key, System.Func<ItemStack, string> corner)
        {
            var rect = new Rect(position.x, position.y, SlotSize, SlotSize);
            ItemSlotGui.Draw(rect, stack, selected, key, corner?.Invoke(stack));
            if (!stack.IsEmpty && Event.current.type == EventType.Repaint && rect.Contains(Event.current.mousePosition))
            {
                hovered = stack;
            }
            return GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        private static ItemStack hovered;
        private static GUIStyle tooltipStyle;

        /// <summary>Marks a stack as under the mouse, for the next <see cref="DrawTooltip"/>: list rows and the hands' HUD slots (list inventory prototype).</summary>
        public static void Hover(ItemStack stack)
        {
            if (Event.current != null && Event.current.type == EventType.Repaint && !stack.IsEmpty)
            {
                hovered = stack;
            }
        }

        /// <summary>
        /// Describes the stack under the mouse beside it (GL32, GL33): its count and volume, what
        /// it's made of, how long it burns. Call after drawing a screen's slots.
        /// </summary>
        public static void DrawTooltip()
        {
            if (Event.current.type != EventType.Repaint || hovered.IsEmpty)
            {
                return;
            }
            ItemStack stack = hovered;
            hovered = ItemStack.Empty;

            tooltipStyle ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, wordWrap = true, richText = true, padding = new RectOffset(8, 8, 6, 6) };
            var content = new GUIContent(Describe(stack));
            float width = 240f;
            float height = tooltipStyle.CalcHeight(content, width);
            Vector2 mouse = Event.current.mousePosition;
            var rect = new Rect(Mathf.Min(mouse.x + 16f, UiScale.Width - width), Mathf.Min(mouse.y + 16f, UiScale.Height - height), width, height);
            Panel(rect);
            GUI.Label(rect, content, tooltipStyle);
        }

        /// <summary>
        /// One fact a line (GL70): "Chalcopyrite ×12", "Volume 12", then a line per component,
        /// "80% Stone (9.6)", "20% Chalcopyrite (2.4)": its share and how much of the stack that is (GL188).
        /// </summary>
        // A grade in its colour, as rich text (GL457): "<color=#ffc733>High Grade</color>".
        private static string GradeText(float share)
        {
            Grade grade = ProspectReading.GradeOf(share);
            return $"<color=#{ColorUtility.ToHtmlStringRGB(ProspectReading.ColourOf(grade))}>{ProspectReading.Name(grade)}</color>";
        }

        public static string Describe(ItemStack stack)
        {
            string text = stack.Count > 1 ? $"{stack.Name} ×{stack.Count}" : stack.Name;
            text += $"\nType: {stack.Item.TypeOf(stack)}";
            if (stack.NamedMaterial != null)
            {
                // Item 11: a birch stick lists its wood as its material.
                text += $"\nMaterial: {stack.NamedMaterial.MaterialWord}";
            }
            // Volume only for what has one (GL122): mined material, or a product with a set unit volume (a bun);
            // not tools or sticks.
            bool hasVolume = !(stack.Item is ToolDefinition) && !(stack.Item is PlaceableDefinition)
                && ((ItemSlotGui.Materials != null && ItemSlotGui.Materials.IsMaterialItem(stack.Item)) || !Mathf.Approximately(stack.Item.UnitVolume, 1f));
            if (hasVolume)
            {
                text += $"\nVolume {stack.Volume:0.##}";
            }
            if (ItemSlotGui.ReadsAsGrades(stack) && !stack.Item.HidesContents && stack.NamedMaterial == null)
            {
                // Below Prospecting 10 (GL457): grades for the shares, the stack's own material first, one more component a
                // level, the rest a question mark.
                text += $"\nQuality {GradeText(stack.Quality)}";
                MaterialRegistry materials = ItemSlotGui.Materials;
                var parts = ProspectReading.InReadingOrder(stack.Contents, m => materials != null && materials.IsSourceOf(m, stack.Item));
                int read = ProspectReading.ComponentsRead(ItemSlotGui.ProspectingLevel);
                for (int i = 0; i < parts.Count; i++)
                {
                    // The primary keeps its grade; the rest read as how big a part they are, uncoloured (GL574).
                    string share = i == 0 ? GradeText(parts[i].Fraction) : ProspectReading.ShareWord(parts[i].Fraction);
                    text += i < read ? $"\n{share} {parts[i].Material.DisplayName}" : "\n? ?";
                }
            }
            else if (stack.Item is ToolDefinition made && made.MaxHits > 0)
            {
                // A tool's quality is its durability (GL795): what's left of a new one's hits.
                text += $"\n{ToolDurability.Word} {QualityText.Percent((float)Mathf.Max(0, stack.MaxHits - stack.Wear) / made.MaxHits)}";
            }
            else if (stack.Item.QualityAsGrade)
            {
                // Sticks read as a grade (GL795).
                text += $"\nQuality {GradeText(stack.Quality)}";
            }
            else
            {
                // Always, 100% included (GL158).
                text += $"\nQuality {QualityText.Percent(stack.Quality)}";
            }
            if (stack.Item.HidesContents)
            {
                // "? ore" (GL76): what it holds stays hidden until the player can tell.
                text += "\nContents unknown";
            }
            else if (stack.Contents != null && !ItemSlotGui.ReadsAsGrades(stack))
            {
                // Each material's share, and how much of the stack that is (GL188): "92% Stone (942.1)".
                foreach (Content part in stack.Contents.Parts)
                {
                    float percent = part.Fraction * 100f;
                    string share = percent >= 1f ? $"{percent:0}%" : $"{percent:0.#}%";
                    text += $"\n{share} {part.Material.DisplayName} ({stack.Volume * part.Fraction:0.#})";
                }
            }
            // GL916: what a weapon does.
            foreach (string line in WeaponFacts.Lines(stack.Item))
            {
                text += $"\n{line}";
            }
            if (stack.Item.IsFuel)
            {
                text += $"\nFuel: burns {stack.Item.BurnSeconds * stack.Quality:0.#} s each";
            }
            // A tool's health, and what it has lost for good (GL360): hits left of the hits it can have now, and the hits
            // gone from a new one's (repairs and a poorer make).
            if (stack.Item is ToolDefinition tool && tool.MaxHits > 0)
            {
                int left = Mathf.Max(0, stack.MaxHits - stack.Wear);
                int lost = Mathf.Max(0, tool.MaxHits - stack.MaxHits);
                text += WeaponFacts.IsWeapon(tool) ? $"\n{WeaponFacts.UsesLine(stack)}" : $"\nHealth {left} / {stack.MaxHits} hits";
                text += $"\nPermanent damage {lost} hits ({lost * 100f / tool.MaxHits:0}%)";
            }
            // What the merchant pays (GL366).
            if (ItemSlotGui.Prices != null && ItemSlotGui.Prices.TryGetLot(stack.Item, out _, out _))
            {
                float each = ItemSlotGui.Prices.PriceOf(stack, Mathf.Min(1f, stack.Amount));
                float all = ItemSlotGui.Prices.PriceOf(stack, stack.Amount);
                text += stack.Amount > 1f ? $"\nValue {FormatCoins(each)} each, {FormatCoins(all)} all" : $"\nValue {FormatCoins(all)}";
            }
            return text;
        }

        // Coins to two places at most: "50c", "0.1c", "0.001c".
        private static string FormatCoins(float coins)
        {
            return coins >= 0.01f || coins == 0f ? $"{coins:0.##}c" : $"{coins:0.###}c";
        }

        private static int BackpackRows(PlayerInventory player)
        {
            return Mathf.CeilToInt((player.Inventory.SlotCount - player.HotbarSlots) / (float)Columns);
        }
    }
}
