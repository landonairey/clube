using System;
using System.Collections.Generic;

namespace Clube.Core
{
    /// <summary>
    /// A station that works its recipes on what's loaded into it (GL8, GL19): items go into
    /// its <see cref="Input"/> slots, it works one recipe at a time, and results stack in its
    /// <see cref="Output"/> slot until taken. A recipe starts as soon as its inputs are loaded
    /// and its result fits: on its own for time recipes (the furnace smelts a whole stack of ore
    /// bun after bun), on the next <see cref="Strike"/> for strike recipes (the anvil hammers
    /// one bun at a time). It stops when the inputs run out or the output is full.
    /// The inputs stay in their slots while they're worked and are used up only when the
    /// recipe finishes, so a struck bun is still a bun until the last strike; taking them out
    /// part way resets the work.
    /// </summary>
    /// <remarks>
    /// <para>Every recipe is a fixed batch (GL61): a set count of inputs makes a set count of
    /// outputs, and no inputs are held between runs, so whatever is loaded next starts clean. The
    /// count is scaled by the station's yield (GL127, GL128), which can come out as a decimal amount
    /// (GL136: 0.48 of a tin bun).</para>
    /// <para>A station that burns fuel (the furnace, GL35) only works time recipes while
    /// something burns: it takes the next item from its <see cref="Fuel"/> slot whenever the
    /// last one has burnt out and there's work to do. What's burning burns down either way.</para>
    /// <para>Plain data with no UI, like <see cref="Inventory"/>, so it's unit tested and the same
    /// model runs a furnace, an anvil, and later the kiln and alchemy bench (CR4).</para>
    /// </remarks>
    public sealed class CraftingStation
    {
        public const int DefaultInputSlots = 2;

        private readonly List<Recipe> recipes = new List<Recipe>();
        private float done;

        /// <param name="recipes">What it can make; recipes for another kind of station are left out.</param>
        /// <param name="burnsFuel">True for a station that needs fuel to work time recipes (GL35); it gets a <see cref="Fuel"/> slot.</param>
        /// <param name="upgradable">True for a station that takes upgrades fitted to it (GL703); it gets an <see cref="Upgrades"/> slot.</param>
        public CraftingStation(StationKind kind, IEnumerable<Recipe> recipes, int inputSlots = DefaultInputSlots, bool burnsFuel = false, bool upgradable = false)
        {
            Kind = kind;
            foreach (Recipe recipe in recipes)
            {
                if (recipe != null && recipe.Station == kind && recipe.Output.Item != null)
                {
                    this.recipes.Add(recipe);
                }
            }
            // An alloy also takes the ingot form of its inputs (GL700).
            foreach (Recipe recipe in new List<Recipe>(this.recipes))
            {
                this.recipes.AddRange(recipe.IngotVariants());
                this.recipes.AddRange(recipe.SwapVariants());
            }
            if (upgradable)
            {
                Upgrades = new Inventory(1) { Accepts = (_, item) => item.Upgrade.IsUpgrade && item.Upgrade.Station == Kind };
                Upgrades.Changed += OnFuelChanged;
            }
            Input = new Inventory(inputSlots);
            Output = new Inventory(1);
            Input.Changed += OnContentsChanged;
            Output.Changed += OnContentsChanged;
            if (burnsFuel)
            {
                Fuel = new Inventory(1);
                Fuel.Changed += OnFuelChanged;
            }
        }

        /// <summary>Raised after anything about the station changes, progress included.</summary>
        public event Action Changed;

        /// <summary>Raised when a recipe finishes (GL47), for the experience it gives.</summary>
        public event Action<Recipe> Completed;

        /// <summary>
        /// The skills of whoever uses the station (GL48): recipes they haven't unlocked never start.
        /// Null: every recipe can start.
        /// </summary>
        public SkillSet Learner { get; set; }

        /// <summary>Of the rock in a smelt, the share that stays in the bun in a furnace of heat 1 (GL377).</summary>
        public const float BaseSlag = 0.15f;

        /// <summary>Of the slag in metal, the share hammering it drives out (GL377).</summary>
        public const float ForgingSlagRemoved = 0.5f;

        public StationKind Kind { get; }

        /// <summary>The recipes it can make.</summary>
        public IReadOnlyList<Recipe> Recipes => recipes;

        /// <summary>
        /// What lists show (GL858, GL920): every recipe except the swap variants, so an item made from any of several woods
        /// is one entry, and one recipe for each <see cref="RecipeFamily"/> (its first here), so all the arrows are one entry.
        /// <see cref="VariantFor"/> picks the one to use.
        /// </summary>
        public List<Recipe> ListedRecipes()
        {
            var listed = new List<Recipe>();
            foreach (Recipe recipe in recipes)
            {
                if (Listed(recipe) == recipe)
                {
                    listed.Add(recipe);
                }
            }
            return listed;
        }

        /// <summary>
        /// The listed recipe that stands for <paramref name="recipe"/> (GL858, GL920): its swap parent, else the first recipe
        /// here of its family, else itself. Null for null.
        /// </summary>
        public Recipe Listed(Recipe recipe)
        {
            if (recipe == null)
            {
                return null;
            }
            if (recipe.SwapParent != null)
            {
                return recipe.SwapParent;
            }
            if (recipe.Family != null)
            {
                foreach (Recipe other in recipes)
                {
                    if (other.Family == recipe.Family && other.SwapParent == null)
                    {
                        return other;
                    }
                }
            }
            return recipe;
        }

        /// <summary>
        /// True when <paramref name="items"/> and what is loaded hold every input of the recipe (GL920: a choice the player
        /// can't make shows greyed).
        /// </summary>
        public bool CanFill(Recipe recipe, Inventory items)
        {
            if (recipe == null)
            {
                return false;
            }
            foreach (ItemAmount each in recipe.Inputs)
            {
                ItemAmount input = Narrowed(each);
                if (input.IsSet && (items != null ? items.Count(input) : 0) + Input.Count(input) < input.Count)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// A listed recipe and the others its entry offers: its swap variants (item 11: the plain stick recipe, then its maple
        /// and pine ones), or every recipe here of its family (GL920: each arrowhead this station can work). Just the recipe
        /// when it has none.
        /// </summary>
        public List<Recipe> Choices(Recipe listed)
        {
            var choices = new List<Recipe>();
            if (listed == null)
            {
                return choices;
            }
            if (listed.Family != null && listed.SwapParent == null)
            {
                foreach (Recipe recipe in recipes)
                {
                    if (recipe.Family == listed.Family && recipe.SwapParent == null)
                    {
                        choices.Add(recipe);
                    }
                }
                return choices;
            }
            choices.Add(listed);
            foreach (Recipe recipe in recipes)
            {
                if (recipe.SwapParent == listed)
                {
                    choices.Add(recipe);
                }
            }
            return choices;
        }

        /// <summary>
        /// What a run of the recipe would make with what's loaded now (item 11): its output item, carrying the material of
        /// the wood loaded when it's named by its material (a Maple Stick). One item, for names and icons.
        /// </summary>
        public ItemStack ResultPreview(Recipe recipe)
        {
            return recipe == null || recipe.Output.Item == null ? ItemStack.Empty : new ItemStack(recipe.Output.Item, 1, MadeOf(recipe));
        }

        /// <summary>
        /// The one of <paramref name="listed"/>'s <see cref="Choices"/> that <paramref name="items"/> (plus what is
        /// already loaded) fill best (GL858, GL920): a complete set wins, else the most inputs held, ties to the first.
        /// </summary>
        public Recipe VariantFor(Recipe listed, Inventory items)
        {
            if (listed == null || items == null)
            {
                return listed;
            }
            Recipe best = listed;
            int bestScore = -1;
            foreach (Recipe recipe in Choices(listed))
            {
                // A complete set beats any partial one (GL920: sticks and two stone arrowheads make plain arrows).
                int score = CanFill(recipe, items) ? 1 << 20 : 0;
                foreach (ItemAmount input in recipe.Inputs)
                {
                    if (input.IsSet)
                    {
                        score += Math.Min(input.Count, items.Count(input) + Input.Count(input));
                    }
                }
                if (score > bestScore)
                {
                    best = recipe;
                    bestScore = score;
                }
            }
            return best;
        }

        /// <summary>
        /// The recipe the player picked (ML1), when several share inputs (sticks and stone make a
        /// spear, a hatchet or a hammer): only it starts. Null: the first recipe whose inputs are
        /// loaded starts, as before. Setting one this station doesn't make clears it. Picking a different recipe from the
        /// one under way drops that work, progress and strikes (GL841): the next strike starts the new one. Clearing the
        /// pick (the panel reopening) leaves the work alone.
        /// </summary>
        public Recipe Chosen
        {
            get => chosen;
            set
            {
                chosen = value != null && recipes.Contains(value) ? value : null;
                if (chosen != null && Active != null && Active != chosen)
                {
                    Active = null;
                    done = 0f;
                }
                Changed?.Invoke();
            }
        }

        private Recipe chosen;

        /// <summary>What's loaded to be worked.</summary>
        public Inventory Input { get; }

        /// <summary>One slot of finished results.</summary>
        public Inventory Output { get; }

        /// <summary>One slot of fuel waiting to burn (GL35); null for a station that needs none.</summary>
        public Inventory Fuel { get; }

        public bool BurnsFuel => Fuel != null;

        /// <summary>One slot for an upgrade fitted to the station (GL703: a hammer on the flat rock); null for a station that takes none.</summary>
        public Inventory Upgrades { get; }

        /// <summary>
        /// How much work one strike does (GL699, GL703): a Blacksmithing recipe goes
        /// <see cref="SkillStrikePerLevel"/> faster for each level of the smith, and an upgrade fitted to the station
        /// multiplies that. 1 with no skills and no upgrade.
        /// </summary>
        public float StrikePower(Recipe recipe)
        {
            float power = 1f;
            if (recipe != null && recipe.ExperienceSkill == SkillType.Blacksmithing && Learner != null)
            {
                power += SkillStrikePerLevel * Learner.Level(SkillType.Blacksmithing);
            }
            if (Upgrades != null && !Upgrades[0].IsEmpty)
            {
                power *= Math.Max(1f, Upgrades[0].Item.Upgrade.StrikePower);
            }
            return power;
        }

        /// <summary>Strike power each Blacksmithing level adds to a Blacksmithing recipe (GL699): at level 10 it takes half the strikes.</summary>
        public const float SkillStrikePerLevel = 0.1f;

        /// <summary>
        /// How hot it works (GL98): time recipes go this many times faster, on the same fuel per second, so
        /// a hotter furnace (clay over stone) smelts quicker and on less fuel. 1 is the stone furnace.
        /// </summary>
        public float Heat { get; set; } = 1f;

        /// <summary>
        /// How well the station is built, 0-1 (GL127): a share of every recipe's yield, so a 50% furnace makes
        /// half as many buns from the same ore. Set with its <see cref="Heat"/> when it's placed.
        /// </summary>
        public float Quality { get; set; } = 1f;

        /// <summary>Seconds the fuel burning now has left; 0 when nothing burns.</summary>
        public float BurnLeft { get; private set; }

        /// <summary>Seconds the fuel burning now lasts in all.</summary>
        public float BurnTotal { get; private set; }

        /// <summary>How much of the fuel burning now is left, 1-0: the burn-down bar.</summary>
        public float BurnFraction => BurnTotal > 0f ? BurnLeft / BurnTotal : 0f;

        public bool IsBurning => BurnLeft > 0f;

        /// <summary>
        /// The fuel's quality factor on smelting yield (GL502): the fuel burning now, else the fuel waiting in the
        /// slot, else 1 (a station that burns nothing).
        /// </summary>
        public float FuelFactor
        {
            get
            {
                if (!BurnsFuel)
                {
                    return 1f;
                }
                if (IsBurning)
                {
                    return burningFuelFactor;
                }
                return HasFuel ? Fuel[0].Item.FuelQuality : 1f;
            }
        }

        private float burningFuelFactor = 1f;

        /// <summary>The recipe being worked, or null when idle.</summary>
        public Recipe Active { get; private set; }

        public bool IsBusy => Active != null;

        /// <summary>True while a time recipe is under way but waits for fuel.</summary>
        public bool NeedsFuel => BurnsFuel && Active != null && Active.Work == RecipeWork.Time && !IsBurning && !HasFuel;

        /// <summary>How far the active recipe is, 0-1; 0 when idle.</summary>
        public float Progress => Active != null ? Math.Min(1f, done / Active.Amount) : 0f;

        /// <summary>Strikes still needed by an active strike recipe; 0 otherwise.</summary>
        public int StrikesLeft => Active != null && Active.Work == RecipeWork.Strikes
            ? Math.Max(0, (int)Math.Ceiling((Active.Amount - done) / StrikePower(Active) - 1e-4f))
            : 0;

        private bool HasFuel => Fuel != null && !Fuel[0].IsEmpty;

        /// <summary>True when the recipe can be made here: unlocked for the <see cref="Learner"/>, or crafting is free (GL918).</summary>
        public bool IsUnlocked(Recipe recipe)
        {
            return CraftingCheats.Free || recipe.IsUnlockedFor(Learner);
        }

        /// <summary>True when lists show the recipe (<see cref="Recipe.IsInSightFor"/>); every one while crafting is free (GL918).</summary>
        public bool IsInSight(Recipe recipe)
        {
            return CraftingCheats.Free || recipe.IsInSightFor(Learner);
        }

        /// <summary>
        /// Loads one of another inventory's stacks (the player's): fuel goes into the
        /// <see cref="Fuel"/> slot unless a recipe here uses it, everything else into
        /// <see cref="Input"/>. Returns how many moved.
        /// </summary>
        public int Load(Inventory from, int slot, int count = int.MaxValue)
        {
            ItemStack stack = from[slot];
            if (stack.IsEmpty)
            {
                return 0;
            }
            bool fuel = BurnsFuel && stack.Item.IsFuel && !UsesAsInput(stack.Item);
            // Part of a stack when asked (GL176), else all of it.
            return from.MoveTo(slot, fuel ? Fuel : Input, count);
        }

        /// <summary>
        /// True for a station that works on its own once loaded (a smelter: it has a time recipe),
        /// so what's loaded stays when the player leaves. Worktops and anvils only work while used.
        /// </summary>
        public bool WorksUnattended
        {
            get
            {
                foreach (Recipe recipe in recipes)
                {
                    if (recipe.Work == RecipeWork.Time)
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        /// <summary>
        /// Moves what's left in the input slots into another inventory (the player's, GL60), as
        /// much as fits, each joining only a stack of its own quality there (GL256); the rest stays. Returns how many
        /// items moved.
        /// </summary>
        public int ReturnInputs(Inventory to)
        {
            int moved = 0;
            for (int slot = 0; slot < Input.SlotCount; slot++)
            {
                moved += Input.MoveTo(slot, to, keepApart: true);
            }
            return moved;
        }

        /// <summary>True when one of its recipes takes the item in.</summary>
        public bool UsesAsInput(ItemDefinition item)
        {
            foreach (Recipe recipe in recipes)
            {
                foreach (ItemAmount input in recipe.Inputs)
                {
                    if (input.Accepts(item))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        // GL966: the member of a group input the player picked (the stick's wood, the cordage); absent, any member does.
        private readonly Dictionary<ItemGroup, ItemDefinition> groupPicks = new Dictionary<ItemGroup, ItemDefinition>();

        /// <summary>The member of <paramref name="group"/> picked for its inputs here (GL966: Maple stick), or null for any.</summary>
        public ItemDefinition GroupPick(ItemGroup group)
        {
            return group != null && groupPicks.TryGetValue(group, out ItemDefinition item) ? item : null;
        }

        /// <summary>Picks the member of <paramref name="group"/> its inputs here take (GL966); null takes any member again.</summary>
        public void SetGroupPick(ItemGroup group, ItemDefinition item)
        {
            if (group == null)
            {
                return;
            }
            if (item == null || !group.Contains(item))
            {
                groupPicks.Remove(group);
            }
            else
            {
                groupPicks[group] = item;
            }
            Changed?.Invoke();
        }

        /// <summary>An input as loading reads it (GL966): a group input with a picked member takes only that member.</summary>
        public ItemAmount Narrowed(ItemAmount input)
        {
            ItemDefinition pick = GroupPick(input.Group);
            return pick != null ? new ItemAmount(pick, input.Count) : input;
        }

        // True when the recipe takes the item once group picks narrow its inputs (GL966: birch sticks leave for maple).
        private bool TakesNarrowed(Recipe recipe, ItemDefinition item)
        {
            foreach (ItemAmount input in recipe.Inputs)
            {
                if (input.IsSet && Narrowed(input).Accepts(item))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Loads a recipe from another inventory (the player's, GL80, GL140): whatever in the input slots
        /// the recipe doesn't take goes back there first, then each input gets one batch, and then each
        /// is topped up to a full stack from what's there, onto the stacks already loaded. Returns how many
        /// items moved in.
        /// </summary>
        public int LoadFor(Recipe recipe, Inventory from)
        {
            if (recipe == null || from == null)
            {
                return 0;
            }
            for (int slot = 0; slot < Input.SlotCount; slot++)
            {
                ItemDefinition item = Input[slot].Item;
                if (item != null && !TakesNarrowed(recipe, item))
                {
                    Input.MoveTo(slot, from, keepApart: true);
                }
            }
            int moved = 0;
            foreach (ItemAmount each in recipe.Inputs)
            {
                ItemAmount input = Narrowed(each);
                int missing = input.Count - Input.Count(input);
                if (input.IsSet && missing > 0)
                {
                    moved += from.MoveItemTo(input, missing, Input);
                }
            }
            // A full stack of each (GL140), onto what each input already holds so every input keeps its slot; only stacks
            // of the same quality, so a worse stack never tops up a refined one (GL256).
            foreach (ItemAmount each in recipe.Inputs)
            {
                ItemAmount input = Narrowed(each);
                if (!input.IsSet)
                {
                    continue;
                }
                foreach (int slot in from.SlotsByQuality(input))
                {
                    ItemStack stack = from[slot];
                    if (stack.Count == 0)
                    {
                        continue;
                    }
                    int placed = stack.Count - Input.AddToStacks(stack.Item, stack.Count, stack.Contents, stack.Quality, keepApart: true);
                    moved += from.RemoveAt(slot, placed);
                }
                // The part of an item a stack had over its whole ones goes along with them (GL371: 6.07 gold buttons all go
                // in, not 6 with 0.07 left behind).
                for (int slot = 0; slot < from.SlotCount; slot++)
                {
                    ItemStack rest = from[slot];
                    if (input.Accepts(rest.Item) && rest.Count == 0 && rest.Part > 0f)
                    {
                        from.MoveTo(slot, Input, keepApart: true);
                    }
                }
            }
            return moved;
        }

        /// <summary>The recipe that would start next with what's loaded, or null.</summary>
        public Recipe Ready(RecipeWork work)
        {
            // A chosen recipe is the only one that starts; others sharing its inputs wait (ML1).
            if (Chosen != null)
            {
                if (Chosen.Work == work && IsUnlocked(Chosen) && Chosen.HasInputs(Input) && OutputFits(Chosen))
                {
                    return Chosen;
                }
                // A smelter that has used up the picked recipe's ore goes on to whatever else is loaded (GL197: two
                // ores in the two input slots both get smelted). Worktops and anvils still wait, so a spear never
                // starts in place of the hatchet the player picked.
                if (work != RecipeWork.Time || Chosen.HasInputs(Input))
                {
                    return null;
                }
            }
            return Best(recipe => recipe.Work == work && IsUnlocked(recipe) && recipe.HasInputs(Input) && OutputFits(recipe));
        }

        // Of the recipes that pass, the one that uses the most of what's loaded (GL81): the most
        // different inputs, then the most items, so sticks and stone make a stone pick, not a
        // spear. Ties go to the first listed.
        private Recipe Best(Func<Recipe, bool> passes)
        {
            Recipe best = null;
            int bestKinds = -1;
            int bestCount = -1;
            foreach (Recipe recipe in recipes)
            {
                if (!passes(recipe))
                {
                    continue;
                }
                int kinds = recipe.Inputs.Count;
                int count = 0;
                foreach (ItemAmount input in recipe.Inputs)
                {
                    count += input.Count;
                }
                if (kinds > bestKinds || (kinds == bestKinds && count > bestCount))
                {
                    best = recipe;
                    bestKinds = kinds;
                    bestCount = count;
                }
            }
            return best;
        }

        /// <summary>
        /// What the station is about to make (GL58): the recipe under way, else the one the player
        /// picked, else the unlocked one that uses the most of what's loaded (GL81), whether or not its result
        /// fits yet. Null when nothing is loaded for any recipe. While crafting is free, only the picked one (GL918).
        /// </summary>
        public Recipe Upcoming
        {
            get
            {
                if (CraftingCheats.Free)
                {
                    return Chosen;
                }
                if (Active != null)
                {
                    return Active;
                }
                if (Chosen != null && (Chosen.Work != RecipeWork.Time || Chosen.HasInputs(Input) || !HoldsAnyOther(Chosen)))
                {
                    return IsUnlocked(Chosen) ? Chosen : null;
                }
                return Best(recipe => IsUnlocked(recipe) && recipe.HasInputs(Input));
            }
        }

        /// <summary>
        /// Lets time pass: burns fuel, and starts and works time recipes, as many as the time covers. While crafting is
        /// free (GL918) nothing is worked, so nothing loaded is used up; a fire already lit still burns down.
        /// </summary>
        public void Tick(float seconds)
        {
            while (seconds > 0f && !CraftingCheats.Free)
            {
                if (Active == null && !TryStart(RecipeWork.Time))
                {
                    break;
                }
                if (Active.Work != RecipeWork.Time)
                {
                    break;
                }
                // A finished run waiting for room in the output (GL359): nothing to do until it's taken.
                if (done + 1e-4f >= Active.Amount && !OutputFits(Active))
                {
                    break;
                }
                if (BurnsFuel && !IsBurning && !Ignite())
                {
                    break;
                }
                float heat = Math.Max(0.01f, Heat);
                float step = Math.Min(seconds, (Active.Amount - done) / heat);
                if (BurnsFuel)
                {
                    step = Math.Min(step, BurnLeft);
                    Burn(step);
                }
                seconds -= step;
                Work(step * heat);
            }

            // Idle (or waiting): the fire burns down all the same.
            if (seconds > 0f && IsBurning)
            {
                Burn(Math.Min(seconds, BurnLeft));
                Changed?.Invoke();
            }
        }

        /// <summary>
        /// One strike: starts a strike recipe if none is under way, then works it. While crafting is free (GL918) it makes
        /// the picked recipe's batch at once, time recipes too. False when there was nothing to strike.
        /// </summary>
        public bool Strike()
        {
            if (CraftingCheats.Free)
            {
                return MakeFree();
            }
            if (Active == null && !TryStart(RecipeWork.Strikes))
            {
                return false;
            }
            if (Active.Work != RecipeWork.Strikes)
            {
                return false;
            }
            Work(StrikePower(Active));
            return true;
        }

        // GL918: the picked recipe's whole batch, as from top-quality inputs. Inputs and fuel stay as they are, and any work
        // under way is dropped so it can't use them up later.
        private bool MakeFree()
        {
            Recipe made = Chosen;
            if (made == null || !OutputFits(made))
            {
                return false;
            }
            Active = null;
            done = 0f;
            Output.Add(made.Output.Item, made.Output.Count, quality: 1f, anyQuality: BlendsInOutput(made.Output.Item));
            Completed?.Invoke(made);
            Changed?.Invoke();
            return true;
        }

        // The inputs stay put until the recipe finishes (Work).
        private bool TryStart(RecipeWork work)
        {
            Recipe recipe = Ready(work);
            if (recipe == null)
            {
                return false;
            }
            Active = recipe;
            done = 0f;
            Changed?.Invoke();
            return true;
        }

        // Lights the next fuel item; false when there's none.
        private bool Ignite()
        {
            if (!HasFuel)
            {
                return false;
            }
            // Mixed fuel burns for its quality's share (GL124): grass with dirt in it burns shorter.
            // A part item burns for its part and is used up (GL432: 0.14 of a leaf burned forever, since taking a whole
            // item from it took nothing).
            float amount = Math.Min(1f, Fuel[0].Amount);
            burningFuelFactor = Fuel[0].Item.FuelQuality;
            float seconds = Fuel[0].Item.BurnSeconds * Fuel[0].Quality * amount;
            Fuel.RemoveAmount(0, amount);
            BurnLeft = BurnTotal = seconds;
            return BurnLeft > 0f;
        }

        private void Burn(float seconds)
        {
            BurnLeft = Math.Max(0f, BurnLeft - seconds);
            if (BurnLeft <= 0f)
            {
                BurnTotal = 0f;
            }
        }

        /// <summary>
        /// True for a result that joins what's waiting in the output at any quality, blending by amount (GL385): materials
        /// (buns, ingots, charcoal), not tools or things to build.
        /// </summary>
        public static bool BlendsInOutput(ItemDefinition item)
        {
            return item != null && item.MaxStack > 1 && !(item is PlaceableDefinition) && !(item is ToolDefinition);
        }

        /// <summary>
        /// True when the recipe's result fits on what's already waiting in <see cref="Output"/>:
        /// an empty slot, or the same item with room for the whole count. A different item there
        /// (tin buns left in the campfire) holds the recipe back until it's taken.
        /// </summary>
        public bool OutputFits(Recipe recipe)
        {
            ItemStack waiting = Output[0];
            if (waiting.IsEmpty)
            {
                return true;
            }
            // The same item, with room, and at the quality this run would make (GL359: an ingot hammered after a Blacksmithing
            // level-up is better than the ones waiting, doesn't stack with them, and was lost).
            ItemDefinition item = recipe.Output.Item;
            if (BlendsInOutput(item))
            {
                // Materials blend whatever their quality (GL385: each smelt's purity differs, and buns of 0.94 then 0.95
                // jammed the furnace at 1.75).
                return Inventory.Combines(waiting, item, MadeOf(recipe)) && item.MaxStack - waiting.Amount + 1e-4f >= recipe.Output.Count * YieldOf(recipe);
            }
            Composition madeOf = MadeOf(recipe);
            return waiting.Item == recipe.Output.Item
                && Inventory.Stacks(waiting, recipe.Output.Item, madeOf, ResultQuality(recipe))
                && waiting.Space >= recipe.Output.Count;
        }

        /// <summary>
        /// What a run of the recipe yields of its output count with what's loaded now (GL127, GL128): the station's
        /// <see cref="Quality"/>, times, for a smelt, the extracted mineral's share of the ore (GL192): a smelt's count
        /// is what pure mineral gives, so a yield never passes 100% and no metal comes from nothing. 1 for a plain
        /// recipe at a station of full quality.
        /// </summary>
        public float YieldOf(Recipe recipe)
        {
            if (CraftingCheats.Free)
            {
                return 1f;
            }
            float yield = Math.Max(0f, Quality);
            if (recipe != null && recipe.Extracts != null)
            {
                // Smelting only: the fuel's quality counts too (GL502).
                yield *= Math.Min(1f, Concentration(recipe)) * FuelFactor;
            }
            return yield;
        }

        /// <summary>How good a Blacksmithing recipe's result can be at a level (GL129): 50% at level 0 up to 100% at level 10.</summary>
        public static float SmithingQuality(int level)
        {
            return 0.5f + 0.05f * Math.Min(10, Math.Max(0, level));
        }

        // What a finished run gives (GL136): materials, its count at the current yield as a decimal amount; anything made
        // whole (a stone hammer, an anvil, GL842, GL843), its full count, the yield going into its quality instead.
        private float TakeYield(Recipe recipe)
        {
            return BlendsInOutput(recipe.Output.Item) ? recipe.Output.Count * YieldOf(recipe) : recipe.Output.Count;
        }

        /// <summary>
        /// How good a run's result comes out (GL842, GL843): <see cref="OutputQuality"/>, and for something made whole (a tool,
        /// a thing to build) the station's yield on top, since it can't come out as part of one: a stone hammer made on an
        /// 80% stump is one 80% hammer, not 0.8 of a hammer; an anvil is as good as its ingot (and the smith) let it be.
        /// </summary>
        public float ResultQuality(Recipe recipe)
        {
            if (CraftingCheats.Free)
            {
                return 1f;
            }
            if (recipe.KeepsWear)
            {
                // The same thing changed, not made (item 14: a bucket of salt water boiled fresh): as good as it was.
                return InputQuality(recipe);
            }
            float quality = OutputQuality(recipe);
            return BlendsInOutput(recipe.Output.Item) ? quality : quality * YieldOf(recipe);
        }

        // The extracted mineral's share of what's loaded for the recipe, by count (GL128); an input with no
        // contents counts as typical ore.
        private float Concentration(Recipe recipe)
        {
            float total = 0f;
            int count = 0;
            foreach (ItemAmount input in recipe.Inputs)
            {
                Composition contents = Input.ContentsOf(input);
                float share = contents != null ? contents.FractionOf(recipe.Extracts) : recipe.TypicalGrade;
                total += share * input.Count;
                count += input.Count;
            }
            return count > 0 ? total / count : recipe.TypicalGrade;
        }

        /// <summary>
        /// Of the rock in a smelt, the share that stays in the bun as slag (GL377): 15% in a furnace of heat 1, less in a
        /// hotter one, and up to 60% less again by Smelting 10. So a bun is only pure from pure ore, and richer ore, a
        /// hotter furnace and a better smelter all make a purer bun.
        /// </summary>
        public static float SlagCarried(float heat, int smeltingLevel)
        {
            float skill = 1f - 0.06f * Math.Min(10, Math.Max(0, smeltingLevel));
            return BaseSlag / Math.Max(0.25f, heat) * skill;
        }

        /// <summary>How pure a smelt's metal is from ore whose mineral share is <paramref name="concentration"/> (GL377).</summary>
        public static float SmeltPurity(float concentration, float heat, int smeltingLevel)
        {
            float mineral = Math.Max(0f, Math.Min(1f, concentration));
            float slag = (1f - mineral) * SlagCarried(heat, smeltingLevel);
            return mineral + slag > 0f ? mineral / (mineral + slag) : 1f;
        }

        /// <summary>
        /// How good a hammered result is (GL129, GL377): hammering drives out half the slag left in the metal, and nothing
        /// comes out better than the smith (<see cref="SmithingQuality"/>).
        /// </summary>
        public static float ForgedQuality(float inputQuality, int blacksmithingLevel)
        {
            float driven = 1f - (1f - Math.Min(1f, inputQuality)) * (1f - ForgingSlagRemoved);
            return Math.Min(Math.Max(inputQuality, driven), SmithingQuality(blacksmithingLevel));
        }

        // How good the result is: smelted metal is as pure as its ore lets it be (GL377), a smith's work is no better than the
        // smith (GL129) though it drives out slag, and anything else is as good as its inputs (GL118).
        private float OutputQuality(Recipe recipe)
        {
            if (recipe.Extracts != null)
            {
                int smelting = Learner != null ? Learner.Level(SkillType.Smelting) : 0;
                return SmeltPurity(Concentration(recipe), Heat, smelting);
            }
            float quality = InputQuality(recipe) * recipe.QualityFactor;
            if (recipe.ExperienceSkill == SkillType.Blacksmithing)
            {
                int level = Learner != null ? Learner.Level(SkillType.Blacksmithing) : 0;
                quality = Math.Min(recipe.QualityFactor * ForgedQuality(InputQuality(recipe), level), SmithingQuality(level));
            }
            return quality;
        }

        private void Work(float amount)
        {
            done += amount;
            if (done + 1e-4f >= Active.Amount)
            {
                // Done, but its result has nowhere to go: it waits, inputs and all, until the output is taken (GL359). Taking
                // them first and adding a result that didn't fit lost both.
                if (!OutputFits(Active))
                {
                    done = Active.Amount;
                    Changed?.Invoke();
                    return;
                }
                // Finished: the inputs turn into the result.
                Recipe finished = Active;
                Active = null;
                done = 0f;
                // Something built (a furnace) keeps what it was made of, so a mix of 76% clay makes one
                // that works at 76% (GL100, MaterialRegistry.Quality).
                Composition madeOf = MadeOf(finished);
                float quality = ResultQuality(finished);
                float made = TakeYield(finished);
                int wear = finished.KeepsWear ? InputWear(finished) : 0;
                foreach (ItemAmount input in finished.Inputs)
                {
                    Input.Remove(input);
                }
                int whole = (int)Math.Floor(made + 1e-4f);
                Output.Add(finished.Output.Item, whole, madeOf, wear, quality, made - whole, anyQuality: BlendsInOutput(finished.Output.Item));
                Completed?.Invoke(finished);
            }
            Changed?.Invoke();
        }

        /// <summary>
        /// What a run's result is made of: something built (a furnace) keeps what it was made of, so a mix of 76% clay makes
        /// one that works at 76% (GL100); an item named by its material (item 11) takes its inputs' main material, so birch
        /// wood whittles into birch sticks. Null for anything else.
        /// </summary>
        private Composition MadeOf(Recipe recipe)
        {
            if (CraftingCheats.Free)
            {
                // As from pure inputs (GL918): no record of a mix, which reads as full quality.
                return null;
            }
            ItemDefinition item = recipe.Output.Item;
            if (item is PlaceableDefinition { DropsMix: false })
            {
                return InputContents(recipe);
            }
            if (item != null && item.NamedByMaterial)
            {
                VoxelMaterial material = Composition.MainMaterial(InputContents(recipe));
                return material != null ? Composition.From(new Content(material, 1f)) : null;
            }
            return null;
        }

        // The wear of the first loaded stack of the recipe's first input (item 14: the water in a bucket of salt water).
        private int InputWear(Recipe recipe)
        {
            if (recipe.Inputs.Count == 0)
            {
                return 0;
            }
            ItemAmount first = recipe.Inputs[0];
            for (int i = 0; i < Input.SlotCount; i++)
            {
                if (first.Accepts(Input[i].Item))
                {
                    return Input[i].Wear;
                }
            }
            return 0;
        }

        // How well a recipe's result is made (GL118): its inputs' quality, weighted by how many of each it takes,
        // so a spear from sticks of 60% wood is a 60% spear.
        private float InputQuality(Recipe recipe)
        {
            float total = 0f;
            int count = 0;
            foreach (ItemAmount input in recipe.Inputs)
            {
                total += Input.QualityOf(input) * input.Count;
                count += input.Count;
            }
            return count > 0 ? total / count : 1f;
        }

        // What a recipe's inputs are made of, blended by count; null when none carries contents.
        private Composition InputContents(Recipe recipe)
        {
            Composition blended = null;
            float volume = 0f;
            foreach (ItemAmount input in recipe.Inputs)
            {
                Composition contents = Input.ContentsOf(input);
                if (contents != null)
                {
                    blended = Composition.Blend(blended, volume, contents, input.Count);
                    volume += input.Count;
                }
            }
            return blended;
        }

        // Inputs taken out, or the output filled, part way through: the work starts over.
        private void OnContentsChanged()
        {
            // Other inputs swapped in for the picked recipe's (chalcopyrite for cassiterite, GL142): let what's
            // loaded pick the recipe again.
            if (!CraftingCheats.Free && chosen != null && !HoldsAnyOf(chosen) && HoldsAnything())
            {
                chosen = null;
            }
            bool finishedWaiting = Active != null && done + 1e-4f >= Active.Amount;
            if (Active != null && (!Active.HasInputs(Input) || (!OutputFits(Active) && !finishedWaiting)))
            {
                Active = null;
                done = 0f;
            }
            else if (finishedWaiting && OutputFits(Active))
            {
                // A run that finished while the output was full completes as soon as it's taken (GL359).
                Work(0f);
                return;
            }
            Changed?.Invoke();
        }

        private bool HoldsAnyOf(Recipe recipe)
        {
            foreach (ItemAmount input in recipe.Inputs)
            {
                if (input.IsSet && Input.Count(input) > 0)
                {
                    return true;
                }
            }
            return false;
        }

        // True when the input slots hold something the recipe doesn't take (another ore beside the picked one).
        private bool HoldsAnyOther(Recipe recipe)
        {
            for (int slot = 0; slot < Input.SlotCount; slot++)
            {
                ItemDefinition item = Input[slot].Item;
                if (item != null && !recipe.Takes(item))
                {
                    return true;
                }
            }
            return false;
        }

        private bool HoldsAnything()
        {
            for (int slot = 0; slot < Input.SlotCount; slot++)
            {
                if (!Input[slot].IsEmpty)
                {
                    return true;
                }
            }
            return false;
        }

        private void OnFuelChanged()
        {
            Changed?.Invoke();
        }
    }
}
