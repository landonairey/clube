using System;
using System.Collections.Generic;

namespace Clube.Core
{
    /// <summary>
    /// A fixed number of slots holding item stacks (GL6, first pass of N1): adding fills
    /// stacks of the same item first, then empty slots, each up to the item's
    /// <see cref="ItemDefinition.MaxStack"/>. Plain data with no UI, so the player, chests and
    /// stations can each have one, and the rules are unit tested (N4).
    /// </summary>
    /// <remarks>
    /// <para>What stacks (GL131): gathered material, which carries its mix as contents, blends into a stack
    /// of the same item (GL120); anything else stacks only with items of the same quality, so 97% sticks
    /// keep apart from 98% ones.</para>
    /// <para>A stack can hold a part item on top of its whole ones (GL136); parts added to a stack add up,
    /// and a whole one is made when they pass 1. Recipes and counts use whole items.</para>
    /// <para>Capacity is a slot count for now. Tribe progressions and mixed-item bundles
    /// (Chapter 8) will need other capacity rules; they plug in here.</para>
    /// </remarks>
    public sealed class Inventory
    {
        // Qualities closer than this stack together: the same to the percent shown.
        private const float SameQuality = 0.005f;

        private ItemStack[] slots;

        public Inventory(int slotCount)
        {
            slots = new ItemStack[Math.Max(0, slotCount)];
        }

        /// <summary>Raised after any change to the contents.</summary>
        public event Action Changed;

        /// <summary>
        /// Which items a slot takes (GL99: the volume inventory's tool slot takes only tools); null, or
        /// true for every slot and item, for an inventory any item goes anywhere in. Adding and moving keep to it.
        /// </summary>
        public Func<int, ItemDefinition, bool> Accepts { get; set; }

        /// <summary>
        /// A growing inventory (GL963: the list bag has no cap): the end of the run of slots, from 0, where <see cref="Add"/> starts
        /// new stacks, which grows by <see cref="GrowStep"/> empty slots whenever it is full. The slots after it (hands, body) only
        /// take what is put there or tops up a stack there. -1: a fixed inventory, new stacks go in any empty slot.
        /// </summary>
        public int GrowsAt { get; set; } = -1;

        /// <summary>Empty slots a growing inventory adds at a time.</summary>
        public const int GrowStep = 20;

        /// <summary>Raised when a growing inventory adds slots: where, and how many. Slots from there on moved up by that many.</summary>
        public event Action<int, int> Grew;

        public int SlotCount => slots.Length;

        public ItemStack this[int slot] => slots[slot];

        /// <summary>
        /// True when items with these contents and quality go onto the stack by themselves (GL131), as when digging or
        /// chopping: the same item, and either gathered material (its mix blends in, whatever its quality) or the same
        /// quality. Pure material stacks by itself only with pure material (GL698, GL840): a pure stack isn't topped up by
        /// lower grade, and pure items clicked into the bag don't sink into a lower grade stack there.
        /// </summary>
        public static bool Stacks(ItemStack stack, ItemDefinition item, Composition contents, float quality)
        {
            return !stack.IsEmpty && stack.Item == item
                && (stack.Contents != null || contents != null || Math.Abs(stack.Quality - quality) < SameQuality)
                && !(IsPure(stack) && quality < stack.Quality - SameQuality)
                && !(IsPure(contents, quality) && !IsPure(stack))
                && SameNamedMaterial(stack, item, contents);
        }

        // True for gathered material, by its contents and quality, that is all itself (GL840).
        private static bool IsPure(Composition contents, float quality)
        {
            return contents != null && quality >= 1f - SameQuality;
        }

        /// <summary>
        /// True for a stack of gathered material that is all itself (GL698): it keeps its purity against anything stacking
        /// onto it by itself; only dragging lower grade material onto it by hand (<see cref="Combines"/>) mixes it in.
        /// </summary>
        public static bool IsPure(ItemStack stack)
        {
            return !stack.IsEmpty && IsPure(stack.Contents, stack.Quality);
        }

        /// <summary>
        /// True when items taken out of a crafting station go onto the stack (GL256): only one of the same item at the
        /// same quality, so refined clay pulled back out of a station doesn't blend into a dirtier stack.
        /// </summary>
        public static bool StacksApart(ItemStack stack, ItemDefinition item, float quality, Composition contents)
        {
            return !stack.IsEmpty && stack.Item == item && Math.Abs(stack.Quality - quality) < SameQuality && SameNamedMaterial(stack, item, contents);
        }

        /// <summary>
        /// True when a stack dropped on another by hand joins it (GL256): the same item, any quality (it blends by
        /// count); not single items such as tools.
        /// </summary>
        public static bool Combines(ItemStack stack, ItemDefinition item, Composition contents)
        {
            return !stack.IsEmpty && stack.Item == item && item.MaxStack > 1 && SameNamedMaterial(stack, item, contents);
        }

        private static bool Joins(ItemStack stack, ItemDefinition item, Composition contents, float quality, bool keepApart, bool anyQuality = false)
        {
            if (anyQuality)
            {
                return Combines(stack, item, contents);
            }
            return keepApart ? StacksApart(stack, item, quality, contents) : Stacks(stack, item, contents, quality);
        }

        /// <summary>
        /// True unless the item is named by its material (item 11) and the two differ: birch sticks never join maple sticks,
        /// though both are Stick and list under one collection.
        /// </summary>
        public static bool SameNamedMaterial(ItemStack stack, ItemDefinition item, Composition contents)
        {
            return item == null || !item.NamedByMaterial || Composition.MainMaterial(stack.Contents) == Composition.MainMaterial(contents);
        }

        /// <summary>
        /// Adds items, topping up stacks they stack with first, then filling empty slots.
        /// Returns how many whole items didn't fit (0 when all of them did).
        /// </summary>
        /// <param name="contents">What the items are made of (mixed ore, GL32); a stack topped up with them blends its contents by volume.</param>
        /// <param name="part">A part item on top (GL136), added to a stack it stacks with or put in a slot of its own.</param>
        /// <param name="keepApart">Only onto stacks of the same quality (<see cref="StacksApart"/>, GL256): out of a station.</param>
        /// <param name="anyQuality">Onto any stack of the item, blending qualities by amount (GL385: a furnace's buns, each run a little purer or not).</param>
        public int Add(ItemDefinition item, int count = 1, Composition contents = null, int wear = 0, float quality = 1f, float part = 0f, bool keepApart = false, bool anyQuality = false)
        {
            count = Math.Max(0, count);
            if (item != null && item.WholeItems)
            {
                part = 0f; // GL910: no part of a pearl
            }
            if (item == null || (count == 0 && part <= ItemStack.PartEpsilon))
            {
                return count;
            }

            int left = count;
            for (int i = 0; i < slots.Length && left > 0; i++)
            {
                if (Joins(slots[i], item, contents, quality, keepApart, anyQuality) && slots[i].Space > 0 && Fits(i, item))
                {
                    int moved = Math.Min(left, slots[i].Space);
                    slots[i] = TopUp(slots[i], moved, contents, quality);
                    left -= moved;
                }
            }
            // GL524: a stack holding a part (1023.88 of 1024) has under one item of room, which the whole items
            // can't take; fill it with their first part before any new stack starts.
            for (int i = 0; i < slots.Length && left > 0; i++)
            {
                float room = RoomFor(slots[i]);
                if (room > ItemStack.PartEpsilon && room < 1f && Joins(slots[i], item, contents, quality, keepApart, anyQuality) && Fits(i, item))
                {
                    slots[i] = WithPart(BlendPart(slots[i], room, contents, quality), room, out _);
                    left--;
                    part += 1f - room;
                    if (part >= 1f - ItemStack.PartEpsilon)
                    {
                        left++;
                        part -= 1f;
                    }
                }
            }
            for (int pass = 0; pass < 2 && left > 0; pass++)
            {
                for (int i = 0; i < slots.Length && left > 0; i++)
                {
                    if (slots[i].IsEmpty && StartsStack(i) && Fits(i, item))
                    {
                        int moved = Math.Min(left, item.MaxStack);
                        slots[i] = new ItemStack(item, moved, contents, wear, quality);
                        left -= moved;
                    }
                }
                // A growing inventory makes room for the rest (GL963).
                if (left > 0 && !Grow((left + item.MaxStack - 1) / Math.Max(1, item.MaxStack)))
                {
                    break;
                }
            }
            bool partAdded = part > ItemStack.PartEpsilon && AddPart(item, part, contents, quality, keepApart, anyQuality);

            if (left != count || partAdded)
            {
                Changed?.Invoke();
            }
            return left;
        }

        /// <summary>
        /// Adds items only onto stacks they stack with, never into an empty slot (GL140: topping up a
        /// station's loaded inputs without taking the slot another input needs). Returns how many didn't fit.
        /// </summary>
        public int AddToStacks(ItemDefinition item, int count, Composition contents = null, float quality = 1f, bool keepApart = false)
        {
            int left = Math.Max(0, count);
            for (int i = 0; i < slots.Length && left > 0 && item != null; i++)
            {
                if (Joins(slots[i], item, contents, quality, keepApart) && slots[i].Space > 0 && Fits(i, item))
                {
                    int moved = Math.Min(left, slots[i].Space);
                    slots[i] = TopUp(slots[i], moved, contents, quality);
                    left -= moved;
                }
            }
            if (left != count)
            {
                Changed?.Invoke();
            }
            return left;
        }

        /// <summary>How many whole items of an item the inventory holds across all slots.</summary>
        public int Count(ItemDefinition item)
        {
            return item == null ? 0 : Count(new ItemAmount(item, 1));
        }

        /// <summary>How many whole items a recipe input takes the inventory holds: any mix of a group's members (GL903).</summary>
        public int Count(ItemAmount input)
        {
            int total = 0;
            foreach (ItemStack stack in slots)
            {
                if (input.Accepts(stack.Item))
                {
                    total += stack.Count;
                }
            }
            return total;
        }

        /// <summary>How much of an item the inventory holds across all slots, part items included (GL558: 90.74).</summary>
        public float AmountOf(ItemDefinition item)
        {
            float total = 0f;
            foreach (ItemStack stack in slots)
            {
                if (stack.Item == item)
                {
                    total += stack.Amount;
                }
            }
            return total;
        }

        /// <summary>
        /// Moves the stack in one slot into another inventory (a station's slots, a chest),
        /// as much as fits there, a part item with the whole ones; the rest stays. Returns how many whole items moved.
        /// With <paramref name="keepApart"/> (out of a station, GL256) it joins only stacks of the same quality there.
        /// </summary>
        public int MoveTo(int slot, Inventory target, bool keepApart = false)
        {
            ItemStack stack = slots[slot];
            if (stack.IsEmpty || target == null || target == this)
            {
                return 0;
            }
            int left = target.Add(stack.Item, stack.Count, stack.Contents, stack.Wear, stack.Quality, stack.Part, keepApart);
            int moved = stack.Count - left;
            slots[slot] = left > 0 ? new ItemStack(stack.Item, left, stack.Contents, stack.Wear, stack.Quality) : ItemStack.Empty;
            Changed?.Invoke();
            return moved;
        }

        /// <summary>
        /// Moves up to <paramref name="count"/> whole items of one slot's stack into another inventory (GL176: half a
        /// stack of wood into a furnace), as many as fit; the rest, and any part item, stay. The whole stack when
        /// <paramref name="count"/> covers it. Returns how many whole items moved.
        /// </summary>
        public int MoveTo(int slot, Inventory target, int count, bool keepApart = false)
        {
            ItemStack stack = slots[slot];
            if (stack.IsEmpty || target == null || target == this || count <= 0)
            {
                return 0;
            }
            if (count >= stack.Count)
            {
                return MoveTo(slot, target, keepApart);
            }
            int moved = count - target.Add(stack.Item, count, stack.Contents, stack.Wear, stack.Quality, 0f, keepApart);
            if (moved > 0)
            {
                slots[slot] = stack.WithCount(stack.Count - moved);
                Changed?.Invoke();
            }
            return moved;
        }

        /// <summary>
        /// Moves up to <paramref name="count"/> whole items of one slot's stack into one chosen slot of another inventory
        /// (GL706: dragging onto a chest slot): an empty slot takes them, a stack of the same item is topped up as far as
        /// it has room, and dropping the whole stack on a different item swaps the two. A part item goes with the whole
        /// stack. Returns how many whole items moved, 0 when the slot wouldn't take them.
        /// </summary>
        public int MoveToSlot(int slot, Inventory target, int targetSlot, int count)
        {
            ItemStack stack = slots[slot];
            if (stack.IsEmpty || target == null || target == this || count <= 0 || targetSlot < 0 || targetSlot >= target.SlotCount
                || !target.Fits(targetSlot, stack.Item))
            {
                return 0;
            }
            bool whole = count >= stack.Count;
            ItemStack there = target.slots[targetSlot];
            int moved;
            if (there.IsEmpty)
            {
                moved = Math.Min(count, stack.Count);
                target.slots[targetSlot] = new ItemStack(stack.Item, moved, stack.Contents, stack.Wear, stack.Quality, whole ? stack.Part : 0f);
                slots[slot] = whole ? ItemStack.Empty : stack.WithCount(stack.Count - moved);
            }
            else if (Combines(there, stack.Item, stack.Contents) && RoomFor(there) > ItemStack.PartEpsilon)
            {
                float offered = whole ? stack.Amount : count;
                float taken = Math.Min(offered, RoomFor(there));
                Composition blended = Composition.Blend(there.Contents, there.Amount, stack.Contents, taken);
                float quality = (there.Quality * there.Amount + stack.Quality * taken) / (there.Amount + taken);
                target.slots[targetSlot] = OfAmount(there.Item, there.Amount + taken, blended, 0, quality);
                slots[slot] = OfAmount(stack.Item, stack.Amount - taken, stack.Contents, stack.Wear, stack.Quality);
                moved = (int)Math.Floor(taken + ItemStack.PartEpsilon);
            }
            else if (whole && Fits(slot, there.Item))
            {
                (slots[slot], target.slots[targetSlot]) = (there, stack);
                moved = stack.Count;
            }
            else
            {
                return 0;
            }
            Changed?.Invoke();
            target.Changed?.Invoke();
            return moved;
        }

        /// <summary>
        /// What an item held here is made of, blended by volume across its stacks (GL32); null
        /// when it has no contents or isn't here.
        /// </summary>
        public Composition ContentsOf(ItemDefinition item)
        {
            return item == null ? null : ContentsOf(new ItemAmount(item, 1));
        }

        /// <summary>What the items a recipe input takes are made of here, blended across a group's members (GL903).</summary>
        public Composition ContentsOf(ItemAmount input)
        {
            Composition contents = null;
            int count = 0;
            foreach (ItemStack stack in slots)
            {
                if (input.Accepts(stack.Item))
                {
                    contents = Composition.Blend(contents, count, stack.Contents, stack.Count);
                    count += stack.Count;
                }
            }
            return contents;
        }

        /// <summary>How well an item held here is made (GL118), blended by count across its stacks; 1 when it isn't here.</summary>
        public float QualityOf(ItemDefinition item)
        {
            return item == null ? 1f : QualityOf(new ItemAmount(item, 1));
        }

        /// <summary>How well the items a recipe input takes are made here, blended across a group's members (GL903).</summary>
        public float QualityOf(ItemAmount input)
        {
            float total = 0f;
            int count = 0;
            foreach (ItemStack stack in slots)
            {
                if (input.Accepts(stack.Item))
                {
                    total += stack.Quality * stack.Count;
                    count += stack.Count;
                }
            }
            return count > 0 ? total / count : 1f;
        }

        /// <summary>
        /// Wears the tool in a slot by one hit (GL37). It breaks, leaving the slot empty, once it has
        /// taken <paramref name="maxHits"/>; returns true then. Does nothing for an empty slot.
        /// </summary>
        public bool Wear(int slot, int maxHits)
        {
            ItemStack stack = slots[slot];
            if (stack.IsEmpty)
            {
                return false;
            }
            int wear = stack.Wear + 1;
            // A tool lasts its quality's share of its hits (GL118).
            bool broke = wear >= (stack.MaxHits > 0 ? stack.MaxHits : maxHits);
            slots[slot] = broke ? ItemStack.Empty : new ItemStack(stack.Item, stack.Count, stack.Contents, wear, stack.Quality);
            Changed?.Invoke();
            return broke;
        }

        /// <summary>Puts a stack into a slot as it is, over what was there (a mended tool, GL286; a torch burning down, GL287).</summary>
        public void Set(int slot, ItemStack stack)
        {
            slots[slot] = stack;
            Changed?.Invoke();
        }

        /// <summary>Takes up to <paramref name="count"/> whole items from one slot; returns how many it took. A part item stays.</summary>
        public int RemoveAt(int slot, int count = 1)
        {
            int taken = Math.Min(Math.Max(0, count), slots[slot].Count);
            if (taken == 0)
            {
                return 0;
            }
            slots[slot] = slots[slot].WithCount(slots[slot].Count - taken);
            Changed?.Invoke();
            return taken;
        }

        /// <summary>
        /// Takes an amount from one slot, part items included (GL246: selling 0.99 clay); returns how much it took, never more
        /// than the slot holds. Less than all of it leaves the rest in the slot, its contents and quality kept.
        /// </summary>
        public float RemoveAmount(int slot, float amount)
        {
            ItemStack stack = slots[slot];
            if (stack.IsEmpty || amount <= ItemStack.PartEpsilon)
            {
                return 0f;
            }
            if (amount >= stack.Amount - ItemStack.PartEpsilon)
            {
                TakeAll(slot);
                return stack.Amount;
            }
            float left = stack.Amount - amount;
            int whole = (int)Math.Floor(left + ItemStack.PartEpsilon * 0.5f);
            slots[slot] = new ItemStack(stack.Item, whole, stack.Contents, stack.Wear, stack.Quality, left - whole);
            Changed?.Invoke();
            return amount;
        }

        /// <summary>
        /// Puts a stack in a slot in place of what's there (GL177: a refined stack keeps its slot). Nothing changes
        /// when the slot doesn't take the item.
        /// </summary>
        public void Replace(int slot, ItemStack stack)
        {
            if (!Fits(slot, stack.Item))
            {
                return;
            }
            slots[slot] = stack;
            Changed?.Invoke();
        }

        /// <summary>Empties a slot, whole and part items alike (GL136: selling or dropping a whole stack); returns what was there.</summary>
        public ItemStack TakeAll(int slot)
        {
            ItemStack stack = slots[slot];
            if (!stack.IsEmpty)
            {
                slots[slot] = ItemStack.Empty;
                Changed?.Invoke();
            }
            return stack;
        }

        /// <summary>
        /// Removes whole items, from the last stacks first, so the hotbar's are kept longest. All or
        /// nothing: returns false and changes nothing when there aren't enough.
        /// </summary>
        public bool Remove(ItemDefinition item, int count = 1)
        {
            if (item == null || count <= 0)
            {
                return count <= 0;
            }
            return Remove(new ItemAmount(item, count));
        }

        /// <summary>
        /// Removes a recipe input's count of whole items, any mix of a group's members (GL903), from the last stacks first.
        /// All or nothing, like <see cref="Remove(ItemDefinition, int)"/>.
        /// </summary>
        public bool Remove(ItemAmount input)
        {
            int count = input.Count;
            if (!input.IsSet || count <= 0)
            {
                return count <= 0;
            }
            if (Count(input) < count)
            {
                return false;
            }

            int left = count;
            for (int i = slots.Length - 1; i >= 0 && left > 0; i--)
            {
                if (input.Accepts(slots[i].Item))
                {
                    int taken = Math.Min(left, slots[i].Count);
                    slots[i] = slots[i].WithCount(slots[i].Count - taken);
                    left -= taken;
                }
            }
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// Moves the stack in one slot onto another by hand: merges into a stack of the same item as far as it fits,
        /// whatever their qualities (they blend by count, GL256), a part item going with the last whole ones; otherwise
        /// the two slots swap.
        /// </summary>
        public void Move(int from, int to)
        {
            if (from == to || slots[from].IsEmpty || !Fits(to, slots[from].Item))
            {
                return;
            }

            ItemStack moving = slots[from];
            float room = RoomFor(slots[to]);
            if (Combines(slots[to], moving.Item, moving.Contents) && room > ItemStack.PartEpsilon)
            {
                // By amount, parts included (GL390): 1.05 buns dropped on 15.24 fill it to 16 and leave 0.29 behind.
                ItemStack target = slots[to];
                float taken = Math.Min(moving.Amount, room);
                Composition blended = Composition.Blend(target.Contents, target.Amount, moving.Contents, taken);
                float quality = (target.Quality * target.Amount + moving.Quality * taken) / (target.Amount + taken);
                slots[to] = OfAmount(target.Item, target.Amount + taken, blended, 0, quality);
                slots[from] = OfAmount(moving.Item, moving.Amount - taken, moving.Contents, moving.Wear, moving.Quality);
            }
            else if (Fits(from, slots[to].Item))
            {
                (slots[from], slots[to]) = (slots[to], slots[from]);
            }
            else
            {
                return;
            }
            Changed?.Invoke();
        }

        // A stack holding an amount of an item, whole and part, never over its MaxStack.
        private static ItemStack OfAmount(ItemDefinition item, float amount, Composition contents, int wear, float quality)
        {
            amount = Math.Min(amount, item.MaxStack);
            int whole = (int)Math.Floor(amount + ItemStack.PartEpsilon);
            float part = Math.Max(0f, amount - whole);
            return new ItemStack(item, whole, contents, wear, quality, part);
        }

        /// <summary>
        /// Moves up to <paramref name="count"/> whole items of one slot's stack onto another slot (GL191: dragging half a
        /// stack): into an empty slot, or onto a stack they stack with as far as there's room. A part item stays behind.
        /// The whole stack when <paramref name="count"/> covers it, as <see cref="Move(int, int)"/> (which may swap).
        /// Returns how many whole items moved.
        /// </summary>
        public int Move(int from, int to, int count)
        {
            ItemStack moving = slots[from];
            if (from == to || moving.IsEmpty || count <= 0 || !Fits(to, moving.Item))
            {
                return 0;
            }
            if (count >= moving.Count)
            {
                int before = moving.Count;
                Move(from, to);
                return slots[from].Item == moving.Item ? before - slots[from].Count : before;
            }
            int moved;
            if (slots[to].IsEmpty)
            {
                moved = count;
                slots[to] = new ItemStack(moving.Item, count, moving.Contents, moving.Wear, moving.Quality);
            }
            else if (Combines(slots[to], moving.Item, moving.Contents) && slots[to].Space > 0)
            {
                moved = Math.Min(count, slots[to].Space);
                slots[to] = TopUp(slots[to], moved, moving.Contents, moving.Quality);
            }
            else
            {
                return 0;
            }
            slots[from] = moving.WithCount(moving.Count - moved);
            Changed?.Invoke();
            return moved;
        }

        /// <summary>
        /// Splits <paramref name="count"/> whole items off a stack into the nearest empty slot after it (GL191), wrapping
        /// round; the rest and any part item stay. Returns the slot they went to, or -1 when there's no room or nothing to split.
        /// </summary>
        public int Split(int slot, int count)
        {
            ItemStack stack = slots[slot];
            if (stack.IsEmpty || count <= 0 || count >= stack.Count)
            {
                return -1;
            }
            for (int step = 1; step < slots.Length; step++)
            {
                int target = (slot + step) % slots.Length;
                if (slots[target].IsEmpty && Fits(target, stack.Item))
                {
                    return Move(slot, target, count) > 0 ? target : -1;
                }
            }
            return -1;
        }

        /// <summary>
        /// Moves up to <paramref name="count"/> whole items of an item, from whichever stacks hold it, into
        /// another inventory (GL80: a recipe's ingredients into a station), keeping each stack's
        /// contents and wear. Returns how many moved.
        /// </summary>
        /// <summary>The slots holding an item, best quality first (ties in slot order).</summary>
        public List<int> SlotsByQuality(ItemDefinition item)
        {
            return SlotsByQuality(new ItemAmount(item, 1));
        }

        /// <summary>The slots holding items a recipe input takes (any of a group's members, GL903), best quality first.</summary>
        public List<int> SlotsByQuality(ItemAmount input)
        {
            var found = new List<int>();
            for (int slot = 0; slot < slots.Length; slot++)
            {
                if (input.Accepts(slots[slot].Item))
                {
                    found.Add(slot);
                }
            }
            found.Sort((a, b) => slots[a].Quality != slots[b].Quality ? slots[b].Quality.CompareTo(slots[a].Quality) : a.CompareTo(b));
            return found;
        }

        public int MoveItemTo(ItemDefinition item, int count, Inventory target)
        {
            return item == null ? 0 : MoveItemTo(new ItemAmount(item, count), count, target);
        }

        /// <summary>
        /// Moves up to <paramref name="count"/> whole items a recipe input takes (any mix of a group's members, GL903), best
        /// stacks first, into another inventory, keeping each stack's contents and wear. Returns how many moved.
        /// </summary>
        public int MoveItemTo(ItemAmount input, int count, Inventory target)
        {
            if (!input.IsSet || target == null || target == this)
            {
                return 0;
            }
            int moved = 0;
            // The best stacks go first (GL245): a station loads the refined clay, not the dirty stack beside it.
            foreach (int slot in SlotsByQuality(input))
            {
                if (moved >= count)
                {
                    break;
                }
                ItemStack stack = slots[slot];
                int take = Math.Min(count - moved, stack.Count);
                int placed = take - target.Add(stack.Item, take, stack.Contents, stack.Wear, stack.Quality);
                if (placed > 0)
                {
                    RemoveAt(slot, placed);
                    moved += placed;
                }
                if (placed < take)
                {
                    break;
                }
            }
            return moved;
        }

        /// <summary>
        /// Moves a stack into a run of slots, <paramref name="start"/> up to but not including
        /// <paramref name="end"/> (GL71: from the backpack to the hotbar, or back): onto stacks it
        /// stacks with that have room first, then into the first empty slot. What doesn't fit stays.
        /// Returns how many whole items moved.
        /// </summary>
        public int MoveInto(int from, int start, int end)
        {
            ItemStack stack = slots[from];
            if (stack.IsEmpty)
            {
                return 0;
            }
            // By amount, parts included (GL707): a stack holding 3.4 of 16 takes 12.6, filling to exactly full.
            float left = stack.Amount;
            for (int slot = start; slot < end && left > ItemStack.PartEpsilon; slot++)
            {
                float room = RoomFor(slots[slot]);
                if (slot != from && room > ItemStack.PartEpsilon && Stacks(slots[slot], stack.Item, stack.Contents, stack.Quality) && Fits(slot, stack.Item))
                {
                    ItemStack target = slots[slot];
                    float taken = Math.Min(left, room);
                    Composition blended = Composition.Blend(target.Contents, target.Amount, stack.Contents, taken);
                    float quality = (target.Quality * target.Amount + stack.Quality * taken) / (target.Amount + taken);
                    slots[slot] = OfAmount(target.Item, target.Amount + taken, blended, 0, quality);
                    left -= taken;
                }
            }
            for (int slot = start; slot < end && left > ItemStack.PartEpsilon; slot++)
            {
                if (slot != from && slots[slot].IsEmpty && Fits(slot, stack.Item))
                {
                    slots[slot] = OfAmount(stack.Item, left, stack.Contents, stack.Wear, stack.Quality);
                    left = 0f;
                }
            }
            // Into a growing inventory's full run (GL963: unequipping into a full bag): it grows, and the slot moved from, after the
            // run, moves up with the rest.
            if (left > ItemStack.PartEpsilon && end == GrowsAt && Grow(1) && Fits(end, stack.Item))
            {
                if (from >= end)
                {
                    from += GrowsAt - end;
                }
                slots[end] = OfAmount(stack.Item, left, stack.Contents, stack.Wear, stack.Quality);
                left = 0f;
            }
            float movedAmount = stack.Amount - Math.Max(0f, left);
            if (movedAmount > ItemStack.PartEpsilon)
            {
                slots[from] = left > ItemStack.PartEpsilon ? OfAmount(stack.Item, left, stack.Contents, stack.Wear, stack.Quality) : ItemStack.Empty;
                Changed?.Invoke();
            }
            return (int)Math.Floor(movedAmount + ItemStack.PartEpsilon);
        }

        /// <summary>
        /// Tidies a run of slots, <paramref name="start"/> up to but not including <paramref name="end"/> (GL174):
        /// stacks that stack are merged, then the stacks are put in order (tools, then things to build, then
        /// everything else, each by name, better quality and bigger stacks first), empty slots last. A run with
        /// a slot that doesn't take every item (the tool slot) is only merged.
        /// </summary>
        public void Sort(int start, int end)
        {
            start = Math.Max(0, start);
            end = Math.Min(slots.Length, end);
            if (end - start < 2)
            {
                return;
            }

            // Merge: each stack takes what stacks onto it from the slots after it.
            for (int i = start; i < end; i++)
            {
                for (int j = i + 1; j < end && !slots[i].IsEmpty; j++)
                {
                    ItemStack other = slots[j];
                    if (!other.IsEmpty && Stacks(slots[i], other.Item, other.Contents, other.Quality)
                        && (slots[i].Space > 0 || other.Count == 0))
                    {
                        MoveQuietly(j, i);
                    }
                }
            }

            var stacks = new System.Collections.Generic.List<ItemStack>();
            bool everyItemFits = true;
            for (int i = start; i < end; i++)
            {
                if (!slots[i].IsEmpty)
                {
                    stacks.Add(slots[i]);
                }
            }
            for (int i = start; i < end && everyItemFits; i++)
            {
                foreach (ItemStack stack in stacks)
                {
                    everyItemFits &= Fits(i, stack.Item);
                }
            }
            if (everyItemFits)
            {
                stacks.Sort(CompareForSorting);
                for (int i = start; i < end; i++)
                {
                    int index = i - start;
                    slots[i] = index < stacks.Count ? stacks[index] : ItemStack.Empty;
                }
            }
            Changed?.Invoke();
        }

        // Tools first, then things to build, then the rest; by name, better quality first, then bigger stacks first.
        private static int CompareForSorting(ItemStack a, ItemStack b)
        {
            int group = SortGroup(a.Item).CompareTo(SortGroup(b.Item));
            if (group != 0)
            {
                return group;
            }
            int name = string.Compare(a.Item.DisplayName, b.Item.DisplayName, StringComparison.OrdinalIgnoreCase);
            if (name != 0)
            {
                return name;
            }
            int quality = b.Quality.CompareTo(a.Quality);
            return quality != 0 ? quality : b.Amount.CompareTo(a.Amount);
        }

        private static int SortGroup(ItemDefinition item)
        {
            return item is ToolDefinition ? 0 : item is PlaceableDefinition ? 1 : 2;
        }

        // Move, without raising Changed (Sort raises it once).
        private void MoveQuietly(int from, int to)
        {
            ItemStack moving = slots[from];
            int moved = Math.Min(moving.Count, slots[to].Space);
            slots[to] = TopUp(slots[to], moved, moving.Contents, moving.Quality);
            slots[from] = moving.WithCount(moving.Count - moved);
            if (slots[from].Count == 0 && moving.Part > 0f)
            {
                slots[to] = WithPart(BlendPart(slots[to], Math.Min(moving.Part, RoomFor(slots[to])), moving.Contents, moving.Quality), moving.Part, out ItemStack spill);
                slots[from] = spill;
            }
        }

        // Whether Add may start a new stack in a slot: any slot of a fixed inventory, only the growing run of a growing one.
        private bool StartsStack(int slot)
        {
            return GrowsAt < 0 || slot < GrowsAt;
        }

        // Adds at least <paramref name="needed"/> empty slots (a GrowStep at least) at the end of a growing inventory's run
        // (GL963). False for a fixed inventory.
        private bool Grow(int needed, bool exact = false)
        {
            if (GrowsAt < 0 || GrowsAt > slots.Length)
            {
                return false;
            }
            int at = GrowsAt;
            int count = exact ? needed : Math.Max(GrowStep, needed);
            var grown = new ItemStack[slots.Length + count];
            Array.Copy(slots, 0, grown, 0, at);
            Array.Copy(slots, at, grown, at + count, slots.Length - at);
            slots = grown;
            GrowsAt = at + count;
            Grew?.Invoke(at, count);
            return true;
        }

        /// <summary>Grows a growing inventory's run by <paramref name="count"/> empty slots (a save holding a bigger bag). False for a fixed one.</summary>
        public bool GrowBy(int count)
        {
            return count > 0 && Grow(count, true);
        }

        private bool Fits(int slot, ItemDefinition item)
        {
            return Accepts == null || item == null || Accepts(slot, item);
        }

        // Adds a part item (GL136) onto stacks it stacks with, as far as each has room (GL188: a stack fills to exactly
        // its MaxStack, parts included), making a whole one when the parts pass 1; the rest goes in an empty slot.
        // False when none of it found a place.
        private bool AddPart(ItemDefinition item, float part, Composition contents, float quality, bool keepApart, bool anyQuality = false)
        {
            float left = part;
            for (int i = 0; i < slots.Length && left > ItemStack.PartEpsilon; i++)
            {
                if (!Joins(slots[i], item, contents, quality, keepApart, anyQuality) || !Fits(i, item))
                {
                    continue;
                }
                float taken = Math.Min(left, RoomFor(slots[i]));
                if (taken > ItemStack.PartEpsilon)
                {
                    slots[i] = WithPart(BlendPart(slots[i], taken, contents, quality), taken, out _);
                    left -= taken;
                }
            }
            for (int i = 0; i < slots.Length && left > ItemStack.PartEpsilon; i++)
            {
                if (slots[i].IsEmpty && StartsStack(i) && Fits(i, item))
                {
                    slots[i] = new ItemStack(item, 0, contents, 0, quality, left);
                    left = 0f;
                }
            }
            int first = GrowsAt;
            if (left > ItemStack.PartEpsilon && Grow(1) && Fits(first, item))
            {
                slots[first] = new ItemStack(item, 0, contents, 0, quality, left);
                left = 0f;
            }
            return left < part - ItemStack.PartEpsilon;
        }

        // How much more a stack holds, whole and part items together (GL188): up to its MaxStack exactly.
        private static float RoomFor(ItemStack stack)
        {
            return stack.IsEmpty ? 0f : Math.Max(0f, stack.Item.MaxStack - stack.Amount);
        }

        // A stack with a part item added: the parts add up, and past 1 make a whole item. The stack fills to its
        // MaxStack exactly (GL188: 1023.7 stone takes 0.3 more, to 1024); what's over comes back as a stack of its own.
        private static ItemStack WithPart(ItemStack stack, float part, out ItemStack spill)
        {
            float taken = Math.Min(part, RoomFor(stack));
            spill = part - taken > ItemStack.PartEpsilon
                ? new ItemStack(stack.Item, 0, stack.Contents, 0, stack.Quality, part - taken)
                : ItemStack.Empty;
            float total = stack.Part + taken;
            int whole = stack.Count;
            if (total >= 1f - ItemStack.PartEpsilon)
            {
                whole++;
                total = Math.Max(0f, total - 1f);
            }
            if (!stack.IsEmpty && whole >= stack.Item.MaxStack)
            {
                // Full: nothing on top.
                whole = stack.Item.MaxStack;
                total = 0f;
            }
            return new ItemStack(stack.Item, whole, stack.Contents, stack.Wear, stack.Quality, total);
        }

        // A stack about to take a part item: its contents and quality blend with the part's by amount (GL172), so
        // every hand hit's mix shows in the stack it joins.
        private static ItemStack BlendPart(ItemStack stack, float part, Composition contents, float quality)
        {
            float amount = stack.Amount;
            if (part <= 0f || amount <= 0f)
            {
                return amount <= 0f ? new ItemStack(stack.Item, stack.Count, contents, stack.Wear, quality, stack.Part) : stack;
            }
            Composition blended = Composition.Blend(stack.Contents, amount, contents, part);
            float mixed = (stack.Quality * amount + quality * part) / (amount + part);
            return new ItemStack(stack.Item, stack.Count, blended, stack.Wear, mixed, stack.Part);
        }

        // A stack with more of its item on top, the contents blended by volume (GL32).
        private static ItemStack TopUp(ItemStack stack, int added, Composition contents, float quality)
        {
            if (added <= 0)
            {
                return stack;
            }
            Composition blended = Composition.Blend(stack.Contents, stack.Amount, contents, added);
            // Quality blends by amount too, a part item included (GL118, GL385).
            float mixed = (stack.Quality * stack.Amount + quality * added) / (stack.Amount + added);
            return new ItemStack(stack.Item, stack.Count + added, blended, 0, mixed, stack.Part);
        }
    }
}
