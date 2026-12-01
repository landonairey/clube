namespace Clube.Core
{
    /// <summary>
    /// What an item's inventory icon is a picture of (GL612): icons are rendered from low-poly models, and this says
    /// which model. <see cref="Auto"/> picks by the item's kind (<see cref="ItemIconShapes.Resolve"/>), so a new item
    /// gets an icon without anyone drawing one; the rest are set on the item's asset where the kind isn't enough.
    /// </summary>
    public enum ItemIconShape
    {
        /// <summary>By kind: a tool is its model, a placeable its prefab, a material's drop a chunk or mound of it.</summary>
        Auto = 0,

        /// <summary>The item's own model: a tool, torch or bucket as held, a placeable's prefab.</summary>
        Model = 1,

        /// <summary>A faceted lump, as the loose stones on the ground: stone, ores, clay, coal.</summary>
        Chunk = 2,

        /// <summary>A low heap of loose stuff: dirt, sand.</summary>
        Mound = 3,

        /// <summary>A few small lumps together: crushed ore and stone.</summary>
        Gravel = 4,

        /// <summary>A short length of trunk, bark round it and rings on its ends.</summary>
        Log = 5,

        /// <summary>A sprig of a few leaves.</summary>
        Leaves = 6,

        /// <summary>A small stack of sawn planks.</summary>
        Boards = 7,

        /// <summary>A cast bar of metal.</summary>
        Ingot = 8,

        /// <summary>A rough dome of metal, as a smelt leaves it.</summary>
        Bun = 9,

        /// <summary>A fired brick.</summary>
        Brick = 10,

        /// <summary>A flat hide, legs and all.</summary>
        Hide = 11,

        /// <summary>A soft tuft of wool or fur.</summary>
        Tuft = 12,

        /// <summary>A thin stick.</summary>
        Stick = 13,

        /// <summary>No model: the icon stays the picture already on the asset (hand-painted).</summary>
        Painted = 14,

        /// <summary>A pearl (GL808, GL853): a truncated icosahedron (a football) with a rainbow sheen over its tint.</summary>
        Pearl = 15,

        /// <summary>Charred branch ends in a pile (GL818): burnt wood, not a stone.</summary>
        Charcoal = 16,

        /// <summary>A coil of rope: twine wound in rings, its loose end hanging.</summary>
        Coil = 17,

        /// <summary>An iron bloom (GL876): a lumpy, spongy mass of dark iron, pitted with pores and crusted with slag.</summary>
        Bloom = 18,

        /// <summary>An animal bone (GL877): a pale shaft with a pair of knobs at each end, laid across the icon.</summary>
        Bone = 19,

        /// <summary>A loose arrowhead (GL904): a flat, barbed point in its tint, stone, bone or metal.</summary>
        Arrowhead = 20,

        /// <summary>Leather straps (GL929): a few flat strips lying across one another in its tint.</summary>
        Straps = 21,
    }
}
