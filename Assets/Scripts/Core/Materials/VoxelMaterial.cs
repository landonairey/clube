using UnityEngine;

namespace Clube.Core
{
    /// <summary>How ground of a material moves under gravity (GL308).</summary>
    public enum GroundFall
    {
        /// <summary>It stays where it is (plants, stumps, carved flat rock).</summary>
        Stays,

        /// <summary>It falls straight down into air below it (dirt, grass).</summary>
        Drops,

        /// <summary>It falls, and slides down sideways where the slope is steeper than 45° (sand).</summary>
        Slides,
    }

    /// <summary>
    /// How a material holds over air (GL327): how it falls once it lets go (<see cref="GroundFall"/>), and the stability it
    /// loses, in percent, for each sample it reaches out sideways or hangs under its neighbour. Ground standing on a solid
    /// column is 100% stable, ground resting on a sample keeps that sample's stability, and ground at 0% falls.
    /// </summary>
    public readonly struct GroundHold
    {
        public GroundHold(GroundFall fall, int stabilityLoss = 100)
        {
            Fall = fall;
            StabilityLoss = Mathf.Clamp(stabilityLoss, 0, 100);
        }

        public GroundFall Fall { get; }

        /// <summary>Percent lost per sample out or under: 0 holds while joined to the ground (rock), 100 never hangs (sand).</summary>
        public int StabilityLoss { get; }

        /// <summary>Whether anything can hold it over air.</summary>
        public bool CanHang => Fall != GroundFall.Stays && StabilityLoss < 100;
    }

    /// <summary>How dropped material of a kind piles up (GL17).</summary>
    public enum PileShape
    {
        /// <summary>Soft and medium ground (dirt, grass): a cone at its angle of repose.</summary>
        Cone,

        /// <summary>Hard material (stone, ore): a square block inside a build cell.</summary>
        Block,
    }

    /// <summary>What kind of material a <see cref="VoxelMaterial"/> is (M9).</summary>
    public enum VoxelMaterialCategory
    {
        /// <summary>Bulk ground: grass, dirt, stone.</summary>
        Aggregate,

        /// <summary>Holds a metal worth extracting: gold, silver, copper (3D, Chapter 5).</summary>
        Ore,

        /// <summary>Grows on the surface: wood and leaves (GL30).</summary>
        Plant,
    }

    /// <summary>
    /// The three kinds of ground a player keeps apart (GL114): what tools are made for (the pickaxe rock,
    /// the shovel soil, the hatchet plants) and which bin of the volume inventory mined material goes to.
    /// </summary>
    public enum MaterialKind
    {
        /// <summary>Stone, rock and ore.</summary>
        Rock,

        /// <summary>Soft ground: grass, dirt, clay.</summary>
        Soil,

        /// <summary>Wood and leaves.</summary>
        Plant,
    }

    /// <summary>
    /// One terrain material (M9): grass, dirt, stone, an ore. An asset, so new materials are
    /// added without code changes: make one, give it an unused <see cref="Id"/> and add it
    /// to the <see cref="MaterialRegistry"/>. Voxels store only the id (M10).
    /// </summary>
    /// <remarks>
    /// Where an ore generates is set per world (<see cref="OreSpec"/> in the terrain settings,
    /// O1), not here. Later chapters add to it rather than replace it, e.g. hidden mineral
    /// species (PR2).
    /// </remarks>
    [CreateAssetMenu(fileName = "VoxelMaterial", menuName = "Clube/Voxel Material")]
    public class VoxelMaterial : ScriptableObject
    {
        [Tooltip("Stored in every voxel of this material, and in saves, so never change it once used. Also its texture array layer.")]
        [SerializeField, Range(0, MaterialRegistry.MaxMaterials - 1)]
        private int id;

        [SerializeField]
        private string displayName = "Material";

        [SerializeField]
        private VoxelMaterialCategory category;

        [Tooltip("Surface texture, tiled over the terrain from every side (M11, M14). Square, the size of the other materials' textures.")]
        [SerializeField]
        private Texture2D albedo;

        [Tooltip("Flat colour in the Debug colours display mode (M15), to check where each material is at a glance.")]
        [SerializeField]
        private Color debugColor = Color.grey;

        [Tooltip("The colour of things made from it that take it as their material (list inventory prototype, item 11: birch, maple and pine sticks), on their icons. Clear (alpha 0): the debug colour.")]
        [SerializeField]
        private Color craftedTint = Color.clear;

        [Tooltip("How hard it is to extract, relative to dirt = 1: how many hits of a tool it takes to break (GL3): each hit adds the tool's power, and it breaks once that reaches its hardness.")]
        [SerializeField, Min(0f)]
        private float hardness = 1f;

        [Tooltip("The item extracting it gives (O6).")]
        [SerializeField]
        private ItemDefinition drop;

        [Tooltip("How it piles up when dropped (GL17): a cone for soft ground, a block in the build cell for hard material.")]
        [SerializeField]
        private PileShape pileShape = PileShape.Cone;

        [Tooltip("Steepest slope a cone pile of it keeps, in degrees (its angle of repose).")]
        [SerializeField, Range(10f, 80f)]
        private float reposeAngle = 40f;

        [Tooltip("Picked up whole (GL25): a hit on a connected piece of it no bigger than this many samples collects the whole piece at once, one drop per sample. 0: never; it's broken like any ground.")]
        [SerializeField, Range(0, 32)]
        private int pickUpPieceSize;

        [Tooltip("Bare hands take it from a pile of any size (GL133): dropped stone and ore, the loose stages.")]
        [SerializeField]
        private bool pickedFromPiles;

        [Tooltip("The tool tier it takes to work it (GL145): 0 bare hands (dirt, grass, clay, leaves), 1 a hand axe (wood, stone, ore), 2 stone tools, 3 copper (maple), 4 bronze.")]
        [SerializeField, Range(0, 5)]
        private int toolTier;

        [Tooltip("A skill level it also takes (GL152: maple needs Woodcutting 3). None: no level.")]
        [SerializeField]
        private SkillType requiredSkill;

        [SerializeField, Range(0, SkillSet.MaxLevel)]
        private int requiredLevel;

        [Tooltip("How far it sways in the wind, 0-1 (leaves 1, so the tops of the trees move; the Clube/Terrain Materials shader).")]
        [SerializeField, Range(0f, 1f)]
        private float windSway;

        [Tooltip("What it becomes when a felled tree lands (GL350): leaves turn to fallen leaves, which lie still and decay. Empty: it stays as it is.")]
        [SerializeField]
        private VoxelMaterial fallenForm;

        [Tooltip("How much it shines, 0-1 (GL251: gold glints, so it's told from chalcopyrite): a metallic highlight and sparkles in the Clube/Terrain Materials shader.")]
        [SerializeField, Range(0f, 1f)]
        private float shine;

        [Tooltip("A rarer rock found in small clusters inside this one where it lies in the strata (GL906: flint in limestone). Empty: none.")]
        [SerializeField]
        private VoxelMaterial nodules;

        [Tooltip("Share of the 1.5 m cells of it in the strata that hold a cluster of its nodules (GL906).")]
        [SerializeField, Range(0f, 1f)]
        private float noduleShare = 0.5f;

        [Tooltip("How the journal draws it (GL627, GL628): specks of its colour in grey rock, angular crystals with a bright facet (magnetite), or filled in solid with its colour (coal).")]
        [SerializeField]
        private OreSketchStyle sketchStyle;

        [Tooltip("Whether it falls when nothing holds it up (GL308): dirt and grass drop straight down, sand also slides off slopes steeper than 45°.")]
        [SerializeField]
        private GroundFall fall;

        [Tooltip("Stability it loses, in percent, for each sample it reaches out sideways or hangs under its neighbour (GL327). " +
                 "Ground standing on a solid column is 100% stable and ground resting on a sample keeps that sample's stability; " +
                 "at 0% it falls. 0: it holds while it's joined to the ground at all (rock). 34: two samples out hold (dirt). " +
                 "100: it falls whenever there's air under it (sand). Only for ground that falls.")]
        [SerializeField, Range(0, 100)]
        private int stabilityLoss = 100;

        [Tooltip("What a tool turns it into once broken (MF5, GL3), e.g. stone → cracked stone → loose stone. None: breaking it removes it and gives its drop.")]
        [SerializeField]
        private VoxelMaterial breaksInto;

        [Tooltip("Builds as whole square voxels (GL411: boards): a tap of Drop puts down one flat-faced cube on the aimed voxel instead of a rounded sample.")]
        [SerializeField]
        private bool buildsSquare;

        [Tooltip("A worktop (GL36): the player can use it where it stands, like a station, e.g. a tree stump.")]
        [SerializeField]
        private bool isWorktop;

        [Tooltip("Soft ground (GL39): grass, dirt, clay. Shovels reach wide on it; pickaxes only hit the one voxel aimed at. Everything else is hard.")]
        [SerializeField]
        private bool isSoft;

        [Tooltip("What it turns into left out on the ground (GL34), e.g. clay → brick. None: it never changes.")]
        [SerializeField]
        private VoxelMaterial driesInto;

        [Tooltip("In-game days it takes to dry once dropped on the ground.")]
        [SerializeField, Min(0f)]
        private float dryingDays = 2f;

        [Tooltip("What the mining journal says about it (GL73), for ores: how it looks and feels in the hand.")]
        [SerializeField]
        private MineralNotes notes = new MineralNotes();

        /// <summary>Makes a material in code (tests, tools); the game's materials are assets.</summary>
        public static VoxelMaterial Create(int id, string displayName, VoxelMaterialCategory category = VoxelMaterialCategory.Aggregate)
        {
            var material = CreateInstance<VoxelMaterial>();
            material.id = Mathf.Clamp(id, 0, MaterialRegistry.MaxMaterials - 1);
            material.displayName = displayName;
            material.category = category;
            material.name = displayName;
            return material;
        }

        public byte Id => (byte)id;

        public string DisplayName => displayName;

        public VoxelMaterialCategory Category => category;

        public Texture2D Albedo => albedo;

        public Color DebugColor => debugColor;

        /// <summary>The colour of items made from it that are named by their material (item 11: a birch stick is pale), on their icons.</summary>
        public Color CraftedTint => craftedTint.a > 0f ? craftedTint : debugColor;

        /// <summary>Sets <see cref="CraftedTint"/>, for materials made in code (tests).</summary>
        public VoxelMaterial WithCraftedTint(Color tint)
        {
            craftedTint = tint;
            return this;
        }

        /// <summary>
        /// Its name as a word before an item's (item 11): "Birch wood" makes a "Birch Stick". A name of several words drops
        /// its last, the kind of stuff it is; a one-word name stays.
        /// </summary>
        public string MaterialWord => ShortName(displayName);

        /// <summary>A name without its last word when it has more than one ("Maple wood" to "Maple", "Alpaca wool" to "Alpaca").</summary>
        public static string ShortName(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return name;
            }
            string trimmed = name.TrimEnd();
            int space = trimmed.LastIndexOf(' ');
            return space > 0 ? trimmed.Substring(0, space) : trimmed;
        }

        /// <summary>
        /// GL757: the colour it looks from far off, in linear space as shaders take it: its texture's mean, or its
        /// <see cref="DebugColor"/> without a readable texture. The debug colour is only a marker, far lighter than most textures.
        /// </summary>
        public Color MeanColor => MeanLinearColor(albedo, debugColor);

        /// <summary>A texture's mean colour in linear space, read from its smallest mip level; <paramref name="fallback"/> (sRGB) if it can't be read.</summary>
        public static Color MeanLinearColor(Texture2D texture, Color fallback)
        {
            if (texture == null || !texture.isReadable)
            {
                return fallback.linear;
            }
            Color32[] texels = texture.GetPixels32(texture.mipmapCount - 1);
            var sum = new Vector3();
            foreach (Color32 texel in texels)
            {
                Color colour = texel;
                colour = texture.isDataSRGB ? colour.linear : colour;
                sum += new Vector3(colour.r, colour.g, colour.b);
            }
            sum /= Mathf.Max(1, texels.Length);
            return new Color(sum.x, sum.y, sum.z);
        }

        public float Hardness => hardness;

        /// <summary>The item extracting it gives (O6), or null.</summary>
        public ItemDefinition Drop => drop;

        /// <summary>
        /// The material a tool turns it into once broken (MF5, GL3), or null when breaking it
        /// removes it (and gives its <see cref="Drop"/>).
        /// </summary>
        public VoxelMaterial BreaksInto => breaksInto;

        /// <summary>What it gives removed whole: the drop of the last stage of its break chain, or its own (loose stone gives stone).</summary>
        public ItemDefinition FinalDrop
        {
            get
            {
                ItemDefinition drop = Drop;
                for (VoxelMaterial stage = breaksInto; stage != null && stage != this; stage = stage.breaksInto)
                {
                    if (stage.Drop != null)
                    {
                        drop = stage.Drop;
                    }
                }
                return drop;
            }
        }

        /// <summary>True when the player can work at it where it stands (GL36), like a stump.</summary>
        public bool IsWorktop => isWorktop;

        /// <summary>Builds as whole square voxels (GL411: boards; <see cref="SquareVoxels"/>).</summary>
        public bool BuildsSquare => buildsSquare;

        /// <summary>True for soft ground (GL39): tools made for hard material only hit one voxel of it.</summary>
        public bool IsSoft => isSoft;

        /// <summary>
        /// True when tools treat it as wood (item 2): the plants themselves, and the boards a house is built of (the square
        /// voxels), so a pick is no better at a wall than at a trunk and a hatchet no worse.
        /// </summary>
        public bool WorksAsWood => category == VoxelMaterialCategory.Plant || buildsSquare;

        /// <summary>Which kind of ground it is (GL114): plants by category, soil when soft, otherwise rock.</summary>
        public MaterialKind Kind => category == VoxelMaterialCategory.Plant ? MaterialKind.Plant : isSoft ? MaterialKind.Soil : MaterialKind.Rock;

        /// <summary>What it turns into left out on the ground (GL34), or null when it never changes.</summary>
        public VoxelMaterial DriesInto => driesInto;

        /// <summary>In-game days it takes to dry once dropped (GL34).</summary>
        public float DryingDays => dryingDays;

        /// <summary>The mining journal's description of it (GL73).</summary>
        public MineralNotes Notes => notes;

        /// <summary>How it piles up when dropped (GL17).</summary>
        public PileShape PileShape => pileShape;

        /// <summary>Steepest slope of a cone pile, in degrees.</summary>
        public float ReposeAngle => reposeAngle;

        /// <summary>
        /// The largest connected piece of it (in samples) a hit picks up whole, like a stone
        /// lying on the grass (GL25); 0 when it's never picked up whole.
        /// </summary>
        public int PickUpPieceSize => pickUpPieceSize;

        /// <summary>True when bare hands take it from a pile of any size (GL133: dropped cobbles).</summary>
        public bool PickedFromPiles => pickedFromPiles;

        /// <summary>The tool tier it takes to work it (GL145): 0 for bare hands.</summary>
        public int ToolTier => toolTier;

        /// <summary>A skill it also takes (GL152), or <see cref="SkillType.None"/>.</summary>
        public SkillType RequiredSkill => requiredSkill;

        /// <summary>The level of <see cref="RequiredSkill"/> it takes.</summary>
        public int RequiredLevel => requiredLevel;

        /// <summary>How far it sways in the wind, 0-1: leaves sway, the ground does not.</summary>
        public float WindSway => windSway;

        /// <summary>What it becomes when a felled tree lands (GL350), or null to stay as it is.</summary>
        public VoxelMaterial FallenForm => fallenForm;

        /// <summary>Sets <see cref="FallenForm"/> (tests).</summary>
        public VoxelMaterial WithFallenForm(VoxelMaterial form)
        {
            fallenForm = form;
            return this;
        }

        /// <summary>How much it shines, 0-1 (GL251): gold does, the rest of the ground is matt.</summary>
        public float Shine => shine;

        /// <summary>The rarer rock found in small clusters inside it in the strata (GL906: flint in limestone), or null.</summary>
        public VoxelMaterial Nodules => nodules;

        /// <summary>Share of its 1.5 m cells in the strata holding a cluster of <see cref="Nodules"/> (GL906).</summary>
        public float NoduleShare => nodules != null ? Mathf.Clamp01(noduleShare) : 0f;

        /// <summary>Sets <see cref="Nodules"/> (tests).</summary>
        public VoxelMaterial WithNodules(VoxelMaterial material, float share)
        {
            nodules = material;
            noduleShare = Mathf.Clamp01(share);
            return this;
        }

        /// <summary>How the journal's sketch of it is filled in (GL627, GL628).</summary>
        public OreSketchStyle SketchStyle => sketchStyle;

        /// <summary>Sets <see cref="SketchStyle"/> (tests).</summary>
        public VoxelMaterial WithSketchStyle(OreSketchStyle style)
        {
            sketchStyle = style;
            return this;
        }

        /// <summary>Whether it falls when nothing holds it up (GL308).</summary>
        public GroundFall Fall => fall;

        /// <summary>How it falls and how far it holds over air (GL327).</summary>
        public GroundHold Hold => new GroundHold(fall, stabilityLoss);

        /// <summary>
        /// How rough its surface is drawn, 0-1 (GL268): rock fully (bumps and cracks on stone faces), soft ground a little,
        /// plants not at all (the shader moves and shades the surface by it; the voxels are unchanged). Sawn boards (GL411) are smooth.
        /// </summary>
        public float Relief => buildsSquare ? 0f : Kind == MaterialKind.Rock ? 1f : Kind == MaterialKind.Soil ? 0.35f : 0f;

        /// <summary>Sets what it takes to work it (GL145, GL152), for materials made in code (tests).</summary>
        public VoxelMaterial WithToolTier(int tier, SkillType skill = SkillType.None, int level = 0)
        {
            toolTier = Mathf.Clamp(tier, 0, 5);
            requiredSkill = skill;
            requiredLevel = Mathf.Clamp(level, 0, SkillSet.MaxLevel);
            return this;
        }

        /// <summary>Sets how it piles, for materials made in code (tests, tools).</summary>
        public VoxelMaterial WithPile(PileShape shape, float angle = 40f)
        {
            pileShape = shape;
            reposeAngle = Mathf.Clamp(angle, 10f, 80f);
            return this;
        }

        /// <summary>Sets the largest piece picked up whole, for materials made in code (tests, tools).</summary>
        public VoxelMaterial WithPickUp(int pieceSize)
        {
            pickUpPieceSize = Mathf.Clamp(pieceSize, 0, 32);
            return this;
        }

        /// <summary>Lets hands take it from any pile (GL133), for materials made in code (tests).</summary>
        public VoxelMaterial WithPickedFromPiles()
        {
            pickedFromPiles = true;
            return this;
        }

        /// <summary>Marks it soft ground, for materials made in code (tests, tools).</summary>
        public VoxelMaterial WithSoft(bool soft = true)
        {
            isSoft = soft;
            return this;
        }

        /// <summary>Sets how it dries, for materials made in code (tests, tools).</summary>
        public VoxelMaterial WithDrying(VoxelMaterial into, float days)
        {
            driesInto = into;
            dryingDays = Mathf.Max(0f, days);
            return this;
        }

        /// <summary>Sets how it breaks, for materials made in code (tests, tools).</summary>
        public VoxelMaterial WithBreaking(float hardness, ItemDefinition drop = null, VoxelMaterial breaksInto = null)
        {
            this.hardness = Mathf.Max(0f, hardness);
            this.drop = drop;
            this.breaksInto = breaksInto;
            return this;
        }
    }
}
