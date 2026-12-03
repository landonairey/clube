namespace Clube.Core
{
    /// <summary>
    /// One turn of a grind wheel's work (GL983, GL984): an item from an input slot, or the part of one that's left, ground
    /// into the outputs by its <see cref="GrindingTable"/> row. Ore is ground as the boulder crushes it (<see cref="Crushing"/>):
    /// its minerals stay and half its rock comes off as crushed stone, so crushed ore ground again is richer still.
    /// Nothing is taken unless everything it makes fits in the outputs. Plain logic, tested in edit mode.
    /// </summary>
    public static class Grinding
    {
        /// <summary>The material crushed stone is (GL571), for the contents of what's knocked off.</summary>
        public const string CrushedStoneMaterial = "Crushed stone";

        /// <summary>The first input slot holding something the table grinds, or -1.</summary>
        public static int NextSlot(Inventory input, GrindingTable table)
        {
            for (int slot = 0; slot < input.SlotCount; slot++)
            {
                if (!input[slot].IsEmpty && table.TryFind(input[slot].Item, out _))
                {
                    return slot;
                }
            }
            return -1;
        }

        /// <summary>
        /// Grinds the next grindable input (<see cref="NextSlot"/>) into the outputs. False when there is nothing to grind
        /// or what it makes doesn't fit; nothing changes then.
        /// </summary>
        /// <param name="materials">For the products' grades and the crushed stone's contents; null leaves both plain.</param>
        public static bool GrindOne(Inventory input, Inventory output, GrindingTable table, MaterialRegistry materials)
        {
            int slot = NextSlot(input, table);
            if (slot < 0)
            {
                return false;
            }
            ItemStack held = input[slot];
            table.TryFind(held.Item, out GrindingTable.Row row);
            float amount = held.Count >= 1 ? 1f : held.Part;

            Product main, stone = default;
            if (row.Crushes)
            {
                Composition crushed = Crushing.Crush(held.Contents, out float knockedOff);
                float quality = crushed != null && materials != null ? materials.Quality(crushed, row.Output) : held.Quality;
                // What's knocked off goes: the rest of the item is the product, so its mineral stays what it was (GL377).
                main = new Product(row.Output, amount * (1f - knockedOff), crushed, quality);
                if (knockedOff > 0f && table.CrushedStone != null)
                {
                    VoxelMaterial gravel = materials != null ? materials.Find(CrushedStoneMaterial) : null;
                    stone = new Product(table.CrushedStone, amount * knockedOff, gravel != null ? Composition.From(new Content(gravel, 1f)) : null, 1f);
                }
            }
            else
            {
                main = new Product(row.Output, amount, materials != null ? materials.PureContents(row.Output) : null, 1f);
            }

            if (!Fits(output, main, stone))
            {
                return false;
            }
            if (held.Count >= 1)
            {
                input.RemoveAt(slot, 1);
            }
            else
            {
                input.TakeAll(slot);
            }
            main.AddTo(output);
            stone.AddTo(output);
            return true;
        }

        // Whether both products go into the outputs whole, tried on a copy of them.
        private static bool Fits(Inventory output, Product main, Product stone)
        {
            var copy = new Inventory(output.SlotCount);
            for (int slot = 0; slot < output.SlotCount; slot++)
            {
                copy.Set(slot, output[slot]);
            }
            return main.AddTo(copy) && stone.AddTo(copy);
        }

        // Something a grind makes: an amount of an item, whole items and a part.
        private readonly struct Product
        {
            private readonly ItemDefinition item;
            private readonly float amount;
            private readonly Composition contents;
            private readonly float quality;

            public Product(ItemDefinition item, float amount, Composition contents, float quality)
            {
                this.item = item;
                this.amount = amount;
                this.contents = contents;
                this.quality = quality;
            }

            // Adds it; true when all of it went in (nothing to add counts as true).
            public bool AddTo(Inventory into)
            {
                if (item == null || amount <= ItemStack.PartEpsilon)
                {
                    return true;
                }
                int whole = (int)System.Math.Floor(amount + 1e-4f);
                float part = System.Math.Max(0f, amount - whole);
                float before = into.AmountOf(item);
                into.Add(item, whole, contents, 0, quality, part);
                return into.AmountOf(item) - before >= amount - ItemStack.PartEpsilon;
            }
        }
    }
}
