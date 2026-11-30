using System;
using System.Collections.Generic;
using UnityEngine;

namespace Clube.Core
{
    /// <summary>What kind of station runs a <see cref="Recipe"/> (GL8, CR4).</summary>
    public enum StationKind
    {
        /// <summary>Smelts ore over time (GL10).</summary>
        Furnace,

        /// <summary>Works metal by striking it (GL11).</summary>
        Anvil,

        /// <summary>A stump or bench for working wood by hand (GL36).</summary>
        Worktop,

        /// <summary>An open fire of wood ringed with stone (GL52): the first smelter, before the furnace.</summary>
        Campfire,

        /// <summary>A surface rock chiselled flat on top (GL88): the stone worktop between the stump and the anvil.</summary>
        FlatRock,
    }

    /// <summary>How a <see cref="Recipe"/>'s work is measured.</summary>
    public enum RecipeWork
    {
        /// <summary>Seconds that pass on their own once it starts, like smelting.</summary>
        Time,

        /// <summary>Strikes the player makes, like hammering on the anvil.</summary>
        Strikes,
    }

    /// <summary>
    /// A number of one item: a recipe's input or output. An input may name a <see cref="Group"/> instead (GL903: any stick),
    /// which takes any mix of the group's members; <see cref="Item"/> then stands for the group (its icon).
    /// </summary>
    [Serializable]
    public struct ItemAmount
    {
        public ItemDefinition Item;

        [Min(1)]
        public int Count;

        [Tooltip("GL903: an input that takes any of these items, mixed (any stick). None: exactly the Item.")]
        public ItemGroup Group;

        public ItemAmount(ItemDefinition item, int count)
        {
            Item = item;
            Count = count;
            Group = null;
        }

        /// <summary>An input of any members of a group (GL903).</summary>
        public ItemAmount(ItemGroup group, int count)
        {
            Item = group != null ? group.First : null;
            Count = count;
            Group = group;
        }

        /// <summary>True when the item counts towards this amount: one of the group's members, else the item itself.</summary>
        public bool Accepts(ItemDefinition item)
        {
            return item != null && (Group != null ? Group.Contains(item) : item == Item);
        }

        /// <summary>True when it names an item or a group.</summary>
        public bool IsSet => Item != null || Group != null;

        /// <summary>What a recipe list calls it: the group's name ("Stick"), else the item's.</summary>
        public string DisplayName => Group != null ? Group.DisplayName : Item != null ? Item.DisplayName : "";
    }

    /// <summary>
    /// Turns items into other items at a station (GL8, first pass of CR1): its inputs, its
    /// output, which <see cref="StationKind"/> runs it, and how much work it takes, in seconds
    /// or strikes. An asset, so recipes are added without code changes; a
    /// <see cref="CraftingStation"/> runs it.
    /// </summary>
    /// <remarks>
    /// Later passes add what the full CR1 needs: required tools in hand, tech or skill,
    /// several outputs, and quality from the inputs (PR4, CR3).
    /// </remarks>
    [CreateAssetMenu(fileName = "Recipe", menuName = "Clube/Recipe")]
    public class Recipe : ScriptableObject
    {
        [SerializeField]
        private StationKind station;

        [SerializeField]
        private List<ItemAmount> inputs = new List<ItemAmount>();

        [SerializeField]
        private ItemAmount output;

        [SerializeField]
        private RecipeWork work;

        [Tooltip("Seconds (Time) or strikes (Strikes) the work takes.")]
        [SerializeField, Min(0.01f)]
        private float amount = 5f;

        [Tooltip("The skill finishing it trains (GL47), and how much experience it gives.")]
        [SerializeField]
        private SkillType experienceSkill;

        [SerializeField, Min(0f)]
        private float experience;

        [Tooltip("The skill level it needs before it can be made (GL48). None: it can always be made.")]
        [SerializeField]
        private SkillType unlockSkill;

        [SerializeField, Range(0, SkillSet.MaxLevel)]
        private int unlockLevel;

        [Tooltip("Times the quality of what it makes (GL151: maple whittles into sticks at 1.4). 1: as good as its inputs.")]
        [SerializeField, Range(0.1f, 2f)]
        private float qualityFactor = 1f;

        [Tooltip("Smelting (GL128, GL192): the mineral this recipe extracts. The output count is what pure mineral gives; ore makes its mineral share of it, and the metal comes out pure. None: the inputs' quality carries over.")]
        [SerializeField]
        private VoxelMaterial extracts;

        [Tooltip("Smelting (GL128): the mineral's share of typical ore, 0-1: what ore with no known contents counts as, and what the journal quotes.")]
        [SerializeField, Range(0.01f, 1f)]
        private float typicalGrade = 0.2f;

        [Tooltip("An alloy that takes a bun or its ingot for each input that has an ingot form (GL700): copper bun and tin ingot make a bronze bun, copper ingot and tin ingot a bronze ingot (the lesser of the two forms). The station derives these variants itself.")]
        [SerializeField]
        private bool takesIngotForms;

        [Tooltip("The swap variants are separate entries in a station's list (GL858: the torch's coal for charcoal differs in kind from one wood for another). Off: one entry, the station picks the variant the player's items fill.")]
        [SerializeField]
        private bool swapsListedApart;

        [Tooltip("An input other items may replace (GL813-GL816): birch wood, where pine and maple wood do as well. The station derives one variant for each item in Swap For.")]
        [SerializeField]
        private ItemDefinition swapInput;

        [SerializeField]
        private List<ItemDefinition> swapFor = new List<ItemDefinition>();

        [Tooltip("Item 11: the quality factor of each Swap For item's variant, in the same order (maple whittles into sticks at 1.4). Missing or 0: the recipe's own.")]
        [SerializeField]
        private List<float> swapQualityFactors = new List<float>();

        [Tooltip("Item 11: what each Swap For item's variant makes, in the same order (maple wood saws into maple boards). Missing or empty: the recipe's own output.")]
        [SerializeField]
        private List<ItemDefinition> swapOutputs = new List<ItemDefinition>();

        [Tooltip("Item 14: the output is its first input changed, and keeps that input's wear and quality: a bucket of salt water boiled on a fire comes out a bucket of as much fresh water.")]
        [SerializeField]
        private bool keepsWear;

        [Tooltip("A second input other items may replace (GL833: boards of any wood and wool from any animal in one recipe). The station derives a variant for every combination.")]
        [SerializeField]
        private ItemDefinition swapInput2;

        [SerializeField]
        private List<ItemDefinition> swapFor2 = new List<ItemDefinition>();

        [Tooltip("GL920: the station entry it is listed under with others (Arrows), picked by dropdowns. None: its own entry.")]
        [SerializeField]
        private RecipeFamily family;

        [Tooltip("GL920: its option on each of the family's axes, in order (\"Steel\", \"Yew\").")]
        [SerializeField]
        private List<string> familyChoices = new List<string>();

        /// <summary>The family a station lists it under (GL920), or null for a recipe with an entry of its own.</summary>
        public RecipeFamily Family => family;

        /// <summary>Its option on one of the family's axes (GL920: "Steel" for the arrowhead); empty when it names none.</summary>
        public string FamilyChoice(int axis)
        {
            return axis >= 0 && axis < familyChoices.Count && familyChoices[axis] != null ? familyChoices[axis] : "";
        }

        /// <summary>How many options it names.</summary>
        public int FamilyChoiceCount => familyChoices.Count;

        /// <summary>Puts it in a family with its options (GL920), for recipes made in code (tests).</summary>
        public Recipe WithFamily(RecipeFamily recipeFamily, params string[] choices)
        {
            family = recipeFamily;
            familyChoices = new List<string>(choices);
            return this;
        }

        /// <summary>The recipe this one was derived from by swapping an input (GL858), null for any other. Lists show the parent only.</summary>
        public Recipe SwapParent { get; private set; }

        /// <summary>
        /// The short names of the items it takes in its swap slots (item 11), for a station's choice of wood: "Birch" for the
        /// plain stick recipe, "Maple" for its maple variant, "Maple, Alpaca" with two swaps. Empty for a recipe with no swaps.
        /// </summary>
        public string VariantLabel => variantLabel ?? LabelOf(swapInput, swapInput2);

        // Set on a swap variant: the items it takes. Not serialized, so a copy starts without it.
        [NonSerialized]
        private string variantLabel;

        /// <summary>True when the output keeps its first input's wear and quality (item 14: boiling salt water in its bucket).</summary>
        public bool KeepsWear => keepsWear;

        /// <summary>Sets <see cref="KeepsWear"/>, for recipes made in code (tests).</summary>
        public Recipe WithKeepsWear()
        {
            keepsWear = true;
            return this;
        }

        private static string LabelOf(ItemDefinition one, ItemDefinition two)
        {
            string label = one != null ? VoxelMaterial.ShortName(one.DisplayName) : "";
            if (two != null)
            {
                label += (label.Length > 0 ? ", " : "") + VoxelMaterial.ShortName(two.DisplayName);
            }
            return label;
        }

        /// <summary>
        /// Lets <c>other</c> replace <c>input</c> making <paramref name="output"/> at <paramref name="qualityFactor"/> (item 11),
        /// for recipes made in code (tests). 0 and null keep the recipe's own.
        /// </summary>
        public Recipe WithSwap(ItemDefinition input, ItemDefinition other, float qualityFactor, ItemDefinition output = null)
        {
            WithSwap(input, other);
            if (swapInput == input)
            {
                while (swapQualityFactors.Count < swapFor.Count - 1)
                {
                    swapQualityFactors.Add(0f);
                }
                while (swapOutputs.Count < swapFor.Count - 1)
                {
                    swapOutputs.Add(null);
                }
                swapQualityFactors.Add(qualityFactor);
                swapOutputs.Add(output);
            }
            return this;
        }

        /// <summary>
        /// The recipes that take another item where this one takes <c>swapInput</c> or <c>swapInput2</c> (GL813-GL816,
        /// GL833): everything else the same, named after the items they take, one for every combination. Empty for a
        /// recipe with no swaps.
        /// </summary>
        public List<Recipe> SwapVariants()
        {
            var variants = new List<Recipe>();
            if (swapInput == null && swapInput2 == null)
            {
                return variants;
            }
            List<ItemDefinition> first = WithAlternatives(swapInput, swapFor);
            List<ItemDefinition> second = WithAlternatives(swapInput2, swapFor2);
            foreach (ItemDefinition one in first)
            {
                foreach (ItemDefinition two in second)
                {
                    if (one == swapInput && two == swapInput2)
                    {
                        continue;
                    }
                    Recipe variant = Instantiate(this);
                    variant.SwapParent = swapsListedApart ? null : this;
                    variant.swapsListedApart = false;
                    variant.swapInput = null;
                    variant.swapFor = new List<ItemDefinition>();
                    variant.swapInput2 = null;
                    variant.swapFor2 = new List<ItemDefinition>();
                    variant.swapQualityFactors = new List<float>();
                    variant.swapOutputs = new List<ItemDefinition>();
                    variant.variantLabel = LabelOf(one, two);
                    // Item 11: each wood its own quality (maple sticks at 1.4) and, where it differs, its own output.
                    int at = one != swapInput ? swapFor.IndexOf(one) : -1;
                    if (at >= 0 && at < swapQualityFactors.Count && swapQualityFactors[at] > 0f)
                    {
                        variant.qualityFactor = swapQualityFactors[at];
                    }
                    if (at >= 0 && at < swapOutputs.Count && swapOutputs[at] != null)
                    {
                        variant.output = new ItemAmount(swapOutputs[at], output.Count);
                    }
                    string label = "";
                    for (int i = 0; i < variant.inputs.Count; i++)
                    {
                        ItemDefinition item = variant.inputs[i].Item;
                        ItemDefinition replacement = item == null ? null : item == swapInput ? one : item == swapInput2 ? two : null;
                        if (replacement != null && replacement != item)
                        {
                            variant.inputs[i] = new ItemAmount(replacement, variant.inputs[i].Count);
                            label += (label.Length > 0 ? ", " : "") + replacement.DisplayName;
                        }
                    }
                    variant.name = $"{name} ({label})";
                    variants.Add(variant);
                }
            }
            return variants;
        }

        // The input first, then the items that may replace it; just null (no swap) for a recipe with none.
        private static List<ItemDefinition> WithAlternatives(ItemDefinition input, List<ItemDefinition> others)
        {
            var all = new List<ItemDefinition> { input };
            if (input != null)
            {
                foreach (ItemDefinition other in others)
                {
                    if (other != null && other != input && !all.Contains(other))
                    {
                        all.Add(other);
                    }
                }
            }
            return all;
        }

        /// <summary>
        /// Lets <c>other</c> replace <c>input</c> in this recipe (GL813), for recipes made in code (tests). A second,
        /// different input takes the second swap (GL833).
        /// </summary>
        public Recipe WithSwap(ItemDefinition input, ItemDefinition other)
        {
            if (swapInput == null || swapInput == input)
            {
                swapInput = input;
                swapFor.Add(other);
            }
            else
            {
                swapInput2 = input;
                swapFor2.Add(other);
            }
            return this;
        }

        /// <summary>True for an alloy that also takes the ingot form of its inputs (GL700).</summary>
        public bool TakesIngotForms => takesIngotForms;

        /// <summary>Sets <see cref="TakesIngotForms"/>, for recipes made in code (tests).</summary>
        public Recipe WithIngotForms()
        {
            takesIngotForms = true;
            return this;
        }

        /// <summary>
        /// The recipes an alloy that <see cref="TakesIngotForms"/> also makes (GL700): one for every way of swapping
        /// some of its inputs for their ingot form (<see cref="ItemDefinition.IngotForm"/>), everything else the same.
        /// It makes the ingot form of its output only when every input that has one is an ingot; any bun in it makes a bun.
        /// Empty for any other recipe.
        /// </summary>
        public List<Recipe> IngotVariants()
        {
            var variants = new List<Recipe>();
            if (!takesIngotForms || output.Item == null)
            {
                return variants;
            }
            var formed = new List<int>();
            for (int i = 0; i < inputs.Count; i++)
            {
                if (inputs[i].Item != null && inputs[i].Item.IngotForm != null)
                {
                    formed.Add(i);
                }
            }
            if (formed.Count == 0 || output.Item.IngotForm == null)
            {
                return variants;
            }
            int all = (1 << formed.Count) - 1;
            for (int mask = 1; mask <= all; mask++)
            {
                Recipe variant = Instantiate(this);
                variant.takesIngotForms = false;
                for (int bit = 0; bit < formed.Count; bit++)
                {
                    if ((mask & (1 << bit)) != 0)
                    {
                        ItemAmount input = inputs[formed[bit]];
                        variant.inputs[formed[bit]] = new ItemAmount(input.Item.IngotForm, input.Count);
                    }
                }
                if (mask == all)
                {
                    variant.output = new ItemAmount(output.Item.IngotForm, output.Count);
                }
                variant.name = $"{name} ({(mask == all ? "ingots" : "bun and ingot")})";
                variants.Add(variant);
            }
            return variants;
        }

        /// <summary>Makes a recipe in code (tests); the game's recipes are assets.</summary>
        public static Recipe Create(StationKind station, ItemAmount output, RecipeWork work, float amount, params ItemAmount[] inputs)
        {
            var recipe = CreateInstance<Recipe>();
            recipe.station = station;
            recipe.output = output;
            recipe.work = work;
            recipe.amount = Mathf.Max(0.01f, amount);
            recipe.inputs.AddRange(inputs);
            recipe.name = output.Item != null ? output.Item.DisplayName : "Recipe";
            return recipe;
        }

        /// <summary>Sets the experience it gives, for recipes made in code (tests).</summary>
        public Recipe WithExperience(SkillType skillType, float amount)
        {
            experienceSkill = skillType;
            experience = Mathf.Max(0f, amount);
            return this;
        }

        /// <summary>Sets the mineral it extracts and its typical grade (GL128), for recipes made in code (tests).</summary>
        public Recipe WithExtraction(VoxelMaterial mineral, float grade)
        {
            extracts = mineral;
            typicalGrade = Mathf.Clamp(grade, 0.01f, 1f);
            return this;
        }

        /// <summary>Sets the level it needs, for recipes made in code (tests).</summary>
        public Recipe WithUnlock(SkillType skillType, int level)
        {
            unlockSkill = skillType;
            unlockLevel = Mathf.Clamp(level, 0, SkillSet.MaxLevel);
            return this;
        }

        public StationKind Station => station;

        /// <summary>Times the quality of what it makes (GL151).</summary>
        public float QualityFactor => qualityFactor;

        /// <summary>Sets <see cref="QualityFactor"/>, for recipes made in code (tests).</summary>
        public Recipe WithQualityFactor(float factor)
        {
            qualityFactor = Mathf.Clamp(factor, 0.1f, 2f);
            return this;
        }

        /// <summary>The mineral a smelting recipe extracts (GL128), or null.</summary>
        public VoxelMaterial Extracts => extracts;

        /// <summary>The extracted mineral's share of typical ore (GL128).</summary>
        public float TypicalGrade => typicalGrade;

        /// <summary>The skill finishing it trains (GL47); <see cref="SkillType.None"/> for none.</summary>
        public SkillType ExperienceSkill => experienceSkill;

        /// <summary>Experience finishing it gives.</summary>
        public float Experience => experience;

        /// <summary>The skill it needs a level in (GL48); <see cref="SkillType.None"/> when anyone can make it.</summary>
        public SkillType UnlockSkill => unlockSkill;

        public int UnlockLevel => unlockLevel;

        /// <summary>True when a player with these skills can make it; always with no skills given.</summary>
        public bool IsUnlockedFor(SkillSet skills)
        {
            return skills == null || skills.Has(unlockSkill, unlockLevel);
        }

        /// <summary>
        /// True when the recipe is unlocked or needs at most one more level (GL450): station lists show these and hide
        /// recipes further off, to keep the list short.
        /// </summary>
        public bool IsInSightFor(SkillSet skills)
        {
            return skills == null || skills.Level(unlockSkill) + 1 >= unlockLevel;
        }

        public IReadOnlyList<ItemAmount> Inputs => inputs;

        public ItemAmount Output => output;

        public RecipeWork Work => work;

        /// <summary>Seconds or strikes, by <see cref="Work"/>.</summary>
        public float Amount => amount;

        /// <summary>True when the item is one of its inputs.</summary>
        public bool Takes(ItemDefinition item)
        {
            foreach (ItemAmount input in inputs)
            {
                if (input.Accepts(item))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>True when the inventory holds every input (a group input in any mix of its members, GL903).</summary>
        public bool HasInputs(Inventory inventory)
        {
            foreach (ItemAmount input in inputs)
            {
                if (!input.IsSet || inventory.Count(input) < input.Count)
                {
                    return false;
                }
            }
            return true;
        }
    }
}
