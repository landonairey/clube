namespace Clube.Core
{
    /// <summary>
    /// How a bow and its arrows pair across the two hands (GL907), apart from any scene. A bow shoots only with arrows in the
    /// other hand's active slot, either way round. When a hand lands on one of the two, the other hand brings up the partner
    /// from its own slots, unless it already holds one (any bow with any arrows), so several kinds cycle freely. Nothing is
    /// ever taken from outside the hand's slots. A hand's slots are a run of inventory slots, given by the first and a count.
    /// </summary>
    public static class BowPairing
    {
        /// <summary>The hint for a bow held with no arrows to go with it.</summary>
        public const string NeedsArrows = "Equip arrows in your other hand";

        /// <summary>The hint for arrows held with no bow to go with them.</summary>
        public const string NeedsBow = "Equip a bow in your other hand";

        /// <summary>True for a bow and arrows, in either order.</summary>
        public static bool IsPair(ItemDefinition a, ItemDefinition b)
        {
            return (a is BowDefinition && b is ArrowDefinition) || (a is ArrowDefinition && b is BowDefinition);
        }

        /// <summary>
        /// Which of the two hands' active slots holds the bow and which the arrows it fires; false when they aren't a pair.
        /// </summary>
        public static bool TryGetPair(Inventory inventory, int leftSlot, int rightSlot, out int bowSlot, out int arrowSlot)
        {
            ItemDefinition left = ItemIn(inventory, leftSlot), right = ItemIn(inventory, rightSlot);
            if (!IsPair(left, right))
            {
                bowSlot = arrowSlot = -1;
                return false;
            }
            bowSlot = left is BowDefinition ? leftSlot : rightSlot;
            arrowSlot = left is BowDefinition ? rightSlot : leftSlot;
            return true;
        }

        /// <summary>
        /// The slot the other hand should have active after a hand lands on <paramref name="landedSlot"/>: the best partner
        /// among its own slots when the landed item is a bow or arrows and its active item doesn't pair with it, else
        /// <paramref name="otherSlot"/>, unchanged (also when it has no partner).
        /// </summary>
        public static int PartnerSlot(Inventory inventory, int landedSlot, int otherSlot, int otherFirst, int otherCount)
        {
            ItemDefinition landed = ItemIn(inventory, landedSlot);
            if (IsPair(landed, ItemIn(inventory, otherSlot)))
            {
                return otherSlot;
            }
            int partner = BestPartnerSlot(inventory, landed, otherFirst, otherCount);
            return partner >= 0 ? partner : otherSlot;
        }

        /// <summary>
        /// The hint for what the hands hold, or null. A bow or arrows without a partner in the other hand's active slot says
        /// what to equip when the other hand's slots have no partner, or its active slot is empty (the arrows ran out). With a
        /// partner in its slots and something else in that hand (cycled off to a tool), it stays quiet.
        /// </summary>
        public static string Hint(Inventory inventory, int leftSlot, int rightSlot, int leftFirst, int rightFirst, int count)
        {
            if (IsPair(ItemIn(inventory, leftSlot), ItemIn(inventory, rightSlot)))
            {
                return null;
            }
            // The right hand speaks first when both hold half a pair.
            return HintFor(inventory, rightSlot, leftSlot, leftFirst, count)
                ?? HintFor(inventory, leftSlot, rightSlot, rightFirst, count);
        }

        /// <summary>
        /// The slot in a run holding the best partner for <paramref name="item"/>: for a bow, the arrows that do the most
        /// damage; for arrows, the bow that carries furthest; the first of equals. -1 with no partner, or for anything else.
        /// </summary>
        public static int BestPartnerSlot(Inventory inventory, ItemDefinition item, int first, int count)
        {
            int best = -1;
            float bestRank = float.NegativeInfinity;
            for (int slot = first; slot < first + count; slot++)
            {
                ItemDefinition other = ItemIn(inventory, slot);
                if (!IsPair(item, other))
                {
                    continue;
                }
                float rank = other is ArrowDefinition arrow ? arrow.Damage : ((BowDefinition)other).Range;
                if (rank > bestRank)
                {
                    best = slot;
                    bestRank = rank;
                }
            }
            return best;
        }

        private static string HintFor(Inventory inventory, int slot, int otherSlot, int otherFirst, int count)
        {
            ItemDefinition item = ItemIn(inventory, slot);
            if (!(item is BowDefinition) && !(item is ArrowDefinition))
            {
                return null;
            }
            if (ItemIn(inventory, otherSlot) != null && BestPartnerSlot(inventory, item, otherFirst, count) >= 0)
            {
                return null;
            }
            return item is BowDefinition ? NeedsArrows : NeedsBow;
        }

        private static ItemDefinition ItemIn(Inventory inventory, int slot)
        {
            return slot >= 0 && slot < inventory.SlotCount && !inventory[slot].IsEmpty ? inventory[slot].Item : null;
        }
    }
}
