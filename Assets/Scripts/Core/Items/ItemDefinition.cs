using UnityEngine;

namespace Clube.Core
{
    /// <summary>
    /// One kind of item (O6, I1): what extracting a material gives, what an
    /// <see cref="Inventory"/> holds, and later what recipes use. An asset, so items are added
    /// without code changes. Each <see cref="VoxelMaterial"/> links the item it drops.
    /// </summary>
    [CreateAssetMenu(fileName = "Item", menuName = "Clube/Item")]
    public class ItemDefinition : ScriptableObject
    {
        [Tooltip("What kind of thing it is, as its description says (list inventory prototype): Earth, Liquid, Organic, Tool, Weapon, Armor, Clothing, Jewelry or Smelt.")]
        [SerializeField]
        private ItemType itemType;

        [Tooltip("Stable id used in saves and recipes, e.g. \"copper-ore\". Never change it once used.")]
        [SerializeField]
        private string id = "item";

        [SerializeField]
        private string displayName = "Item";

        [Tooltip("Shown in inventories (Chapter 5).")]
        [SerializeField]
        private Texture2D icon;

        [Tooltip("What the icon is a picture of (GL612): icons are rendered from low-poly models (Clube > Items > Bake icons from models). Auto picks by kind: a tool or placeable is its model, a material's drop a chunk or mound of it. Painted keeps the picture above as it is.")]
        [SerializeField]
        private ItemIconShape iconShape = ItemIconShape.Auto;

        [Tooltip("The colour of the icon's model (GL612), for an item that is no material's drop (an ingot, a hide); a material's drop wears the material's texture, and this tints it.")]
        [SerializeField]
        private Color iconTint = Color.white;

        [Tooltip("How much the material's texture is enlarged on the icon's model (GL612): 1 shows the texture at the size of the ground; 3 makes an ore's flecks three times as big, so they show in a slot.")]
        [SerializeField, Range(0.25f, 6f)]
        private float iconTextureZoom = 1f;

        [Tooltip("How much the icon's texture is pushed in colour and contrast (GL612), 0-1: 0 as the ground looks, 1 for flecks that stand out of the stone.")]
        [SerializeField, Range(0f, 1f)]
        private float iconVividness;

        [Tooltip("Most of it one inventory slot holds (GL6). 1 for tools.")]
        [SerializeField, Min(1)]
        private int maxStack = 64;

        [Tooltip("Volume of one, in mined samples (GL33): ore is 1, the sample it came from. Stations turn volumes into volumes, so a bun is the volume of metal a smelt leaves.")]
        [SerializeField, Min(0.001f)]
        private float unitVolume = 1f;

        [Tooltip("Seconds one burns for as fuel in a furnace (GL35). 0: not a fuel.")]
        [SerializeField, Min(0f)]
        private float burnSeconds;

        [Tooltip("How clean it burns, 0-1 (GL502): a furnace's smelting yield is multiplied by the burning fuel's quality. Charcoal 1, wood less.")]
        [SerializeField, Range(0f, 1f)]
        private float fuelQuality = 1f;

        [Tooltip("For an item no material drops but that is made of one (crushed cassiterite, GL186): the item whose material counts as its own, for its purity and for refining. Empty for the rest.")]
        [SerializeField]
        private ItemDefinition purityAs;

        [Tooltip("What it's made of is unknown to the player (\"? ore\", GL76): its tooltip doesn't list its contents, though it still carries them.")]
        [SerializeField]
        private bool hidesContents;

        [Tooltip("Counted in whole items only (GL910: pearls): trade and split sliders step by one, and a part of one (in an old save) is dropped.")]
        [SerializeField]
        private bool wholeItems;

        [Tooltip("The quality it is gathered at (GL914: a bush's common stick, 0.8); 1 is ordinary.")]
        [SerializeField, Range(0.1f, 1f)]
        private float gatheredQuality = 1f;

        [Tooltip("A waxy or glassy lump (GL913, GL954: flint): how much of its terrain material's shine it shows in the icon and in the hand, 0-1.")]
        [SerializeField, Range(0f, 1f)]
        private float iconGloss;

        [Tooltip("Its quality reads as a grade word, Poor, Medium, Good, High Grade or PURE, not a % (GL795: sticks).")]
        [SerializeField]
        private bool qualityAsGrade;

        [Tooltip("GL824: every material that drops this item counts as this one in its contents (leaves from a bush, a birch, a maple, a pine or a fallen pile are all just Leaves), so stacks never split by source. Empty to keep each source.")]
        [SerializeField]
        private VoxelMaterial contentsAs;

        [Tooltip("Item 11: takes the material of what it's made from (sticks of birch, maple or pine wood). Stacks only with the same material, reads \"Birch Stick\" and is drawn in the material's crafted tint; still one collection in the list inventory. Its icon is baked white for the tint.")]
        [SerializeField]
        private bool namedByMaterial;

        [Tooltip("A bun's ingot (GL700): what hammering it makes. A furnace alloying with the bun takes the ingot in its place, and makes the lesser of the two forms. Empty for everything that has no ingot form (coal).")]
        [SerializeField]
        private ItemDefinition ingotForm;

        [Tooltip("Fitted to a station it makes it work better (GL703): a hammer on the flat rock cuts the strikes. Strike power 1: not an upgrade.")]
        [SerializeField]
        private StationUpgrade upgrade = new StationUpgrade(StationKind.FlatRock, 1f);

        [Tooltip("What it turns into when dropped (GL610, GL611). By kind: a tool, torch or bucket drops as its model, a placeable (campfire, furnace) as a canvas bag, the rest into the ground as their material. Set Bag for anything too small to find again (a pearl, a gem).")]
        [SerializeField]
        private DropForm dropForm = DropForm.ByKind;

        [Tooltip("Items 18-20: where it's worn (a shirt on the chest, leather boots on the feet); None for anything not worn.")]
        [SerializeField]
        private WearSlot wornOn;

        [Tooltip("Item 20: what it adds to the outfit, worn: each point is a point of disposition with shopkeepers (rags 0, cloth 2, leather 3).")]
        [SerializeField, Min(0)]
        private int outfitPoints;

        /// <summary>
        /// What it turns into when dropped (GL610, GL611): the asset's choice, or its kind's. An item that piles but that no
        /// material is placed from (an ingot, a hide) goes in a bag: the dropper's call, as it knows the materials.
        /// </summary>
        public DropForm DropsAs => dropForm != DropForm.ByKind ? dropForm : KindDropForm;

        /// <summary>What this kind of item drops as when its asset doesn't say.</summary>
        protected virtual DropForm KindDropForm => iconShape == ItemIconShape.Ingot ? DropForm.Model : DropForm.Pile; // an ingot is big enough to lie as itself (GL684)

        /// <summary>Sets <see cref="DropsAs"/>, for items made in code (tests).</summary>
        public ItemDefinition WithDropForm(DropForm form)
        {
            dropForm = form;
            return this;
        }

        /// <summary>Makes an item in code (tests, tools); the game's items are assets.</summary>
        public static ItemDefinition Create(string id, string displayName, int maxStack = 64)
        {
            return Create<ItemDefinition>(id, displayName, maxStack);
        }

        /// <summary>Makes an item of a derived kind in code (tests, tools).</summary>
        protected static T Create<T>(string id, string displayName, int maxStack) where T : ItemDefinition
        {
            var item = CreateInstance<T>();
            item.id = id;
            item.displayName = displayName;
            item.maxStack = Mathf.Max(1, maxStack);
            item.name = displayName;
            return item;
        }

        /// <summary>Sets the volume of one, for items made in code (tests, tools).</summary>
        /// <summary>
        /// A copy of this item under another id (made at run time), alike in name, icon and every
        /// setting but a different item to an inventory, so its stacks never merge with this one's:
        /// one "? ore" per hidden ore (GL90).
        /// </summary>
        public ItemDefinition Variant(string variantId)
        {
            var variant = Instantiate(this);
            variant.id = variantId;
            variant.name = $"{name} ({variantId})";
            return variant;
        }

        public ItemDefinition WithUnitVolume(float volume)
        {
            unitVolume = Mathf.Max(0.0001f, volume);
            return this;
        }

        public string Id => id;

        public string DisplayName => displayName;

        /// <summary>What kind of thing it is (Earth, Organic, Tool...).</summary>
        public ItemType Type => itemType;

        /// <summary>The type of this stack: the item's own, except where what it holds changes it (a bucket with water is a Liquid).</summary>
        public virtual ItemType TypeOf(ItemStack stack)
        {
            return itemType;
        }

        public Texture2D Icon => icon;

        /// <summary>What the icon is a picture of (GL612); <see cref="ItemIconShapes.Resolve"/> settles Auto.</summary>
        public ItemIconShape IconShape => iconShape;

        /// <summary>The colour of the icon's model (GL612), or the tint over its material's texture.</summary>
        public Color IconTint => iconTint;

        /// <summary>How much the material's texture is enlarged on the icon (GL612); 1 is the ground's own size.</summary>
        public float IconTextureZoom => iconTextureZoom;

        /// <summary>How much the icon's texture is pushed in colour and contrast, 0-1 (GL612).</summary>
        public float IconVividness => iconVividness;

        /// <summary>Sets the icon's shape and tint, for items made in code (tests).</summary>
        public ItemDefinition WithIcon(ItemIconShape shape, Color? tint = null)
        {
            iconShape = shape;
            iconTint = tint ?? iconTint;
            return this;
        }

        /// <summary>Most of it one inventory slot holds (GL6).</summary>
        public int MaxStack => maxStack;

        /// <summary>Volume of one, in mined samples (GL33).</summary>
        public float UnitVolume => unitVolume;

        /// <summary>Seconds one burns for as fuel (GL35); 0 when it isn't a fuel.</summary>
        public float BurnSeconds => burnSeconds;

        public bool IsFuel => burnSeconds > 0f;

        /// <summary>How clean it burns as fuel, 0-1 (GL502): a factor in the smelting yield.</summary>
        public float FuelQuality => fuelQuality;

        /// <summary>
        /// The item whose material counts as this one's own (GL186): crushed cassiterite is pure when it's all
        /// cassiterite. Null for an item that is its own (stone, clay), or has no purity.
        /// </summary>
        public ItemDefinition PurityAs => purityAs;

        /// <summary>Sets <see cref="PurityAs"/>, for items made in code (tests).</summary>
        public ItemDefinition WithPurityAs(ItemDefinition item)
        {
            purityAs = item;
            return this;
        }

        /// <summary>The ingot a bun hammers into (GL700), or null.</summary>
        public ItemDefinition IngotForm => ingotForm;

        /// <summary>Sets <see cref="IngotForm"/>, for items made in code (tests).</summary>
        public ItemDefinition WithIngotForm(ItemDefinition ingot)
        {
            ingotForm = ingot;
            return this;
        }

        /// <summary>What fitting it to a station does (GL703); not an upgrade when <see cref="StationUpgrade.IsUpgrade"/> is false.</summary>
        public StationUpgrade Upgrade => upgrade;

        /// <summary>Sets <see cref="Upgrade"/>, for items made in code (tests).</summary>
        public ItemDefinition WithUpgrade(StationUpgrade value)
        {
            upgrade = value;
            return this;
        }

        /// <summary>The one material its sources count as in its contents (GL824), or null to keep each source apart.</summary>
        public VoxelMaterial ContentsAs => contentsAs;

        /// <summary>Sets <see cref="ContentsAs"/>, for items made in code (tests).</summary>
        public ItemDefinition WithContentsAs(VoxelMaterial material)
        {
            contentsAs = material;
            return this;
        }

        /// <summary>Where it's worn (items 18, 19); <see cref="WearSlot.None"/> for anything not worn.</summary>
        public WearSlot WornOn => wornOn;

        /// <summary>True for something worn on the body (a garment, armor).</summary>
        public bool IsWorn => wornOn != WearSlot.None;

        /// <summary>What it adds to the outfit while worn (item 20): points of disposition with shopkeepers.</summary>
        public int OutfitPoints => outfitPoints;

        /// <summary>Sets where it's worn and its outfit points, for items made in code (tests, tools).</summary>
        public ItemDefinition WithWear(WearSlot slot, int points = 0)
        {
            wornOn = slot;
            outfitPoints = Mathf.Max(0, points);
            return this;
        }

        /// <summary>True for an item that takes the material it's made from as its own (item 11: a Birch Stick).</summary>
        public bool NamedByMaterial => namedByMaterial;

        /// <summary>Sets <see cref="NamedByMaterial"/>, for items made in code (tests).</summary>
        public ItemDefinition WithNamedByMaterial()
        {
            namedByMaterial = true;
            return this;
        }

        /// <summary>True when the player can't see what it's made of (GL76).</summary>
        public bool HidesContents => hidesContents;

        /// <summary>True when it only comes in whole items (GL910: pearls): a stack of it never holds a part item.</summary>
        public bool WholeItems => wholeItems;

        /// <summary>Sets <see cref="WholeItems"/>, for items made in code (tests).</summary>
        public ItemDefinition WithWholeItems(bool value = true)
        {
            wholeItems = value;
            return this;
        }

        /// <summary>The quality it is gathered from the world at (GL914).</summary>
        public float GatheredQuality => gatheredQuality;

        /// <summary>How much of its material's shine its textured model shows, 0-1 (GL913, GL954).</summary>
        public float IconGloss => iconGloss;

        /// <summary>True when its quality reads as a grade word, not a % (GL795: sticks).</summary>
        public bool QualityAsGrade => qualityAsGrade;

        /// <summary>Sets <see cref="QualityAsGrade"/>, for items made in code (tests).</summary>
        public ItemDefinition WithQualityAsGrade(bool value = true)
        {
            qualityAsGrade = value;
            return this;
        }

        /// <summary>Sets its volume and burn time, for items made in code (tests, tools).</summary>
        public ItemDefinition With(float unitVolume = 1f, float burnSeconds = 0f, float fuelQuality = 1f)
        {
            this.fuelQuality = Mathf.Clamp01(fuelQuality);
            this.unitVolume = Mathf.Max(0.001f, unitVolume);
            this.burnSeconds = Mathf.Max(0f, burnSeconds);
            return this;
        }
    }
}
