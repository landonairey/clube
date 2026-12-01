using System;
using System.Collections.Generic;
using System.Linq;
using Clube.Core;
using Clube.Game;
using UnityEditor;
using UnityEngine;

namespace Clube.Debug.Editor
{
    /// <summary>
    /// Bows, arrowheads and arrows (GL904): <i>Clube → Items → Create bows and arrows</i> writes, from the rows in
    /// <see cref="ArcheryTuning"/>, the four bows (three sticks of one species and any cordage, at the workbench),
    /// the seven arrowheads (stone, bone and flint at the workbench, the metals from an ingot at the anvil) and the 32 arrows (four
    /// shaft woods times eight tips, one stick and four arrowheads making four, or a stick alone four plain wooden ones),
    /// with their recipes; offers the recipes at the workbench and the anvil, adds them to each game scene's journal,
    /// prices everything from its inputs, then rebuilds the item catalog and bakes the icons. Safe to run again.
    /// </summary>
    public static class ArcheryGoods
    {
        private const string ItemFolder = GoodsAssets.ItemFolder;
        private const string RecipeFolder = GoodsAssets.RecipeFolder;
        private const string PricesPath = GoodsAssets.PricesPath;
        private const string BlacksmithPath = GoodsAssets.BlacksmithPath;
        private const string BenchPrefab = GoodsAssets.BenchPrefab;
        private const string AnvilPrefab = GoodsAssets.AnvilPrefab;

        // How each arrowhead is made: from what, how many one makes, where, and its colour.
        private struct Arrowhead
        {
            public string Material, Input;
            public int Makes;
            public StationKind Station;
            public Color Tint;
        }

        private static readonly Arrowhead[] Arrowheads =
        {
            new Arrowhead { Material = "Stone", Input = "Stone", Makes = 4, Station = StationKind.Worktop, Tint = new Color(0.5f, 0.5f, 0.52f) },
            new Arrowhead { Material = "Bone", Input = "Bone", Makes = 6, Station = StationKind.Worktop, Tint = new Color(0.86f, 0.82f, 0.7f) },
            // GL906: flint, 1 → 8, knapped like stone: bluish grey.
            new Arrowhead { Material = "Flint", Input = "Flint", Makes = 8, Station = StationKind.Worktop, Tint = new Color(0.4f, 0.44f, 0.5f) },
            new Arrowhead { Material = "Copper", Input = "Copper ingot", Makes = 24, Station = StationKind.Anvil, Tint = new Color(0.8f, 0.43f, 0.25f) },
            new Arrowhead { Material = "Bronze", Input = "Bronze ingot", Makes = 24, Station = StationKind.Anvil, Tint = new Color(0.72f, 0.46f, 0.2f) },
            new Arrowhead { Material = "Iron", Input = "Iron ingot", Makes = 24, Station = StationKind.Anvil, Tint = new Color(0.55f, 0.57f, 0.6f) },
            new Arrowhead { Material = "Steel", Input = "Steel ingot", Makes = 24, Station = StationKind.Anvil, Tint = new Color(0.7f, 0.74f, 0.8f) },
        };

        /// <summary>Arrows one stack holds.</summary>
        public const int ArrowStack = 64;

        // What the crafter adds to the value of the inputs, as a share.
        private const float Labour = 1.25f;

        /// <summary>Makes everything, then rebuilds the item catalog and bakes the icons.</summary>
        [MenuItem("Clube/Items/Create bows and arrows")]
        public static void CreateAll()
        {
            Create();
            ItemCatalogBuilder.RebuildAll();
            ItemIconBaker.Bake(false);
            AssetDatabase.SaveAssets();
        }

        /// <summary>For batch mode (<c>-executeMethod</c>): <see cref="CreateAll"/>, then quits.</summary>
        public static void CreateAllAndQuit()
        {
            try
            {
                CreateAll();
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>The items, recipes, station lists, journals and prices; returns the recipes written.</summary>
        public static List<Recipe> Create()
        {
            var prices = AssetDatabase.LoadAssetAtPath<PriceList>(PricesPath);
            ItemDefinition stringItem = Item("String");
            var bench = new List<Recipe>();
            var anvil = new List<Recipe>();
            var priced = new List<(ItemDefinition Item, float Value)>();
            var blacksmith = new List<ItemDefinition>();

            foreach (ArcheryWood wood in ArcheryTuning.Woods)
            {
                ItemDefinition stick = Item(wood.StickAsset);
                BowDefinition bow = WriteBow(wood, stick);
                bench.Add(WriteBowRecipe(wood));
                priced.Add((bow, (3f * GoodsAssets.ValueOf(prices, stick) + GoodsAssets.ValueOf(prices, stringItem)) * 2f));
            }

            var arrowheadValues = new Dictionary<string, float>();
            var arrowheadItems = new Dictionary<string, ItemDefinition>();
            foreach (Arrowhead head in Arrowheads)
            {
                ItemDefinition input = Item(head.Input);
                ItemDefinition arrowhead = WriteArrowhead(head);
                bool forged = head.Station == StationKind.Anvil;
                string verb = forged ? "Forge" : head.Material == "Stone" || head.Material == "Flint" ? "Knap" : "Carve";
                Recipe recipe = GoodsAssets.WriteRecipe($"{verb} {head.Material.ToLowerInvariant()} arrowheads", head.Station,
                    forged ? SkillType.Blacksmithing : SkillType.Crafting, forged ? 6f : 3f, forged ? 8f : 3f, arrowhead, head.Makes, new ItemAmount(input, 1));
                (forged ? anvil : bench).Add(recipe);
                float value = GoodsAssets.ValueOf(prices, input) / head.Makes * Labour;
                arrowheadValues[head.Material] = value;
                arrowheadItems[head.Material] = arrowhead;
                priced.Add((arrowhead, value));
                if (forged)
                {
                    blacksmith.Add(arrowhead);
                }
            }

            foreach (ArcheryWood wood in ArcheryTuning.Woods)
            {
                ItemDefinition stick = Item(wood.StickAsset);
                foreach (ArcheryTip tip in ArcheryTuning.Tips)
                {
                    ItemDefinition arrowhead = tip.IsPlain ? null : arrowheadItems[tip.Name];
                    ArrowDefinition arrow = WriteArrow(wood, tip, stick, arrowhead);
                    string name = $"Make {ArcheryTuning.ArrowAssetName(wood, tip).ToLowerInvariant()}s";
                    Recipe recipe = tip.IsPlain
                        ? GoodsAssets.WriteRecipe(name, StationKind.Worktop, SkillType.Crafting, 2f, 2f, arrow, ArcheryTuning.ArrowsPerCraft, new ItemAmount(stick, 1))
                        : GoodsAssets.WriteRecipe(name, StationKind.Worktop, SkillType.Crafting, 3f, 3f, arrow, ArcheryTuning.ArrowsPerCraft, new ItemAmount(stick, 1),
                            new ItemAmount(arrowhead, ArcheryTuning.ArrowheadsPerCraft));
                    bench.Add(recipe);
                    float tips = tip.IsPlain ? 0f : arrowheadValues[tip.Name] * ArcheryTuning.ArrowheadsPerCraft;
                    priced.Add((arrow, (GoodsAssets.ValueOf(prices, stick) + tips) / ArcheryTuning.ArrowsPerCraft * Labour));
                }
            }

            GoodsAssets.Offer(BenchPrefab, bench);
            GoodsAssets.Offer(AnvilPrefab, anvil);
            AssignFamilies();
            GoodsAssets.Price(prices, priced);
            GoodsAssets.AddToShop(BlacksmithPath, blacksmith);
            var all = new List<Recipe>(bench);
            all.AddRange(anvil);
            GoodsAssets.AddToJournals(all);
            AssetDatabase.SaveAssets();
            UnityEngine.Debug.Log($"Archery goods: {ArcheryTuning.Woods.Length} bows, {Arrowheads.Length} arrowheads, " +
                $"{ArcheryTuning.Woods.Length * ArcheryTuning.Tips.Length} arrows, {all.Count} recipes.");
            return all;
        }

        /// <summary>A bow's recipe: three sticks of its own species (never a group) and any one cordage (GL930).</summary>
        public static Recipe WriteBowRecipe(ArcheryWood wood)
        {
            return GoodsAssets.WriteRecipe($"Make {ArcheryTuning.BowName(wood).ToLowerInvariant()}", StationKind.Worktop, SkillType.Crafting, 5f, 6f,
                Item($"{ArcheryTuning.BowName(wood)}"), 1, new ItemAmount(Item(wood.StickAsset), 3), new ItemAmount(CordageGoods.Group, 1));
        }

        private const string ArrowheadFamilyPath = RecipeFolder + "/Arrowheads (family).asset";
        private const string ArrowFamilyPath = RecipeFolder + "/Arrows (family).asset";

        /// <summary>
        /// GL920: puts the arrowhead recipes in the Arrowheads family (a Material dropdown) and the arrow recipes in the Arrows
        /// family (Arrowhead and Stick dropdowns), so each station lists one entry for each, and orders them in the station
        /// lists as the dropdowns show them (flint after bone). The recipes, items and ids are unchanged. Safe to run again.
        /// </summary>
        [MenuItem("Clube/Items/Group arrow recipes")]
        public static void AssignFamilies()
        {
            RecipeFamily arrowheads = GoodsAssets.LoadOrCreate(ArrowheadFamilyPath, () => RecipeFamily.Create("Arrowheads", "Material"));
            RecipeFamily arrows = GoodsAssets.LoadOrCreate(ArrowFamilyPath, () => RecipeFamily.Create("Arrows", "Arrowhead", "Stick"));
            var headRecipes = new List<Recipe>();
            foreach (Arrowhead head in Arrowheads)
            {
                bool forged = head.Station == StationKind.Anvil;
                string verb = forged ? "Forge" : head.Material == "Stone" || head.Material == "Flint" ? "Knap" : "Carve";
                Recipe recipe = RecipeAt($"{verb} {head.Material.ToLowerInvariant()} arrowheads");
                SetFamily(recipe, arrowheads, head.Material);
                headRecipes.Add(recipe);
            }
            var arrowRecipes = new List<Recipe>();
            foreach (ArcheryWood wood in ArcheryTuning.Woods)
            {
                foreach (ArcheryTip tip in ArcheryTuning.Tips)
                {
                    Recipe recipe = RecipeAt($"Make {ArcheryTuning.ArrowAssetName(wood, tip).ToLowerInvariant()}s");
                    SetFamily(recipe, arrows, tip.IsPlain ? "None" : tip.Name, wood.Name);
                    arrowRecipes.Add(recipe);
                }
            }
            InOrder(BenchPrefab, headRecipes);
            InOrder(BenchPrefab, arrowRecipes);
            InOrder(AnvilPrefab, headRecipes);
            AssetDatabase.SaveAssets();
        }

        private static Recipe RecipeAt(string name)
        {
            var recipe = AssetDatabase.LoadAssetAtPath<Recipe>($"{RecipeFolder}/{name}.asset");
            if (recipe == null)
            {
                throw new InvalidOperationException($"Archery goods: no recipe \"{name}\" in {RecipeFolder}.");
            }
            return recipe;
        }

        private static void SetFamily(Recipe recipe, RecipeFamily family, params string[] choices)
        {
            var serialized = new SerializedObject(recipe);
            serialized.FindProperty("family").objectReferenceValue = family;
            SerializedProperty list = serialized.FindProperty("familyChoices");
            list.arraySize = choices.Length;
            for (int i = 0; i < choices.Length; i++)
            {
                list.GetArrayElementAtIndex(i).stringValue = choices[i];
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        // Moves the given recipes a station lists into the given order, where the first of them stands; others stay put.
        private static void InOrder(string prefab, List<Recipe> order)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(prefab);
            try
            {
                var serialized = new SerializedObject(root.GetComponent<StationObject>());
                SerializedProperty list = serialized.FindProperty("recipes");
                var current = new List<UnityEngine.Object>();
                for (int i = 0; i < list.arraySize; i++)
                {
                    current.Add(list.GetArrayElementAtIndex(i).objectReferenceValue);
                }
                int at = current.FindIndex(r => order.Contains(r as Recipe));
                if (at < 0)
                {
                    return;
                }
                var listed = order.FindAll(r => current.Contains(r));
                var rest = current.FindAll(r => !order.Contains(r as Recipe));
                int before = current.Take(at).Count(r => !order.Contains(r as Recipe));
                var result = new List<UnityEngine.Object>(rest.Take(before));
                result.AddRange(listed);
                result.AddRange(rest.Skip(before));
                for (int i = 0; i < result.Count; i++)
                {
                    list.GetArrayElementAtIndex(i).objectReferenceValue = result[i];
                }
                serialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, prefab);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static ItemDefinition Item(string name) => GoodsAssets.Item(name);

        private static BowDefinition WriteBow(ArcheryWood wood, ItemDefinition stick)
        {
            string name = ArcheryTuning.BowName(wood);
            BowDefinition bow = GoodsAssets.LoadOrCreate($"{ItemFolder}/{name}.asset",
                () => BowDefinition.Create(name.ToLowerInvariant().Replace(' ', '-'), name, stick, wood.Range, wood.ArrowSpeed));
            var serialized = new SerializedObject(bow);
            serialized.FindProperty("itemType").intValue = (int)ItemType.Weapon;
            serialized.FindProperty("maxStack").intValue = 1;
            serialized.FindProperty("iconShape").intValue = (int)ItemIconShape.Auto;
            serialized.FindProperty("iconTint").colorValue = stick.IconTint;
            serialized.FindProperty("wood").objectReferenceValue = stick;
            serialized.FindProperty("range").floatValue = wood.Range;
            serialized.FindProperty("arrowSpeed").floatValue = wood.ArrowSpeed;
            // On the ground it hits as a bare hand does, which doesn't wear it; only shots do (GL916).
            serialized.FindProperty("power").floatValue = 0.5f;
            serialized.FindProperty("maxHits").intValue = wood.Shots;
            serialized.FindProperty("hitsOnAnything").intValue = 0;
            serialized.FindProperty("tier").intValue = 0;
            serialized.FindProperty("aimedOnly").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return bow;
        }

        private static ItemDefinition WriteArrowhead(Arrowhead head)
        {
            string name = $"{head.Material} arrowhead";
            ItemDefinition item = GoodsAssets.LoadOrCreate($"{ItemFolder}/{name}.asset", () => ItemDefinition.Create(name.ToLowerInvariant().Replace(' ', '-'), name));
            var serialized = new SerializedObject(item);
            serialized.FindProperty("itemType").intValue = (int)ItemType.Weapon;
            serialized.FindProperty("maxStack").intValue = 64;
            serialized.FindProperty("iconShape").intValue = (int)ItemIconShape.Arrowhead;
            serialized.FindProperty("iconTint").colorValue = head.Tint;
            serialized.FindProperty("dropForm").intValue = (int)DropForm.Bag;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return item;
        }

        private static ArrowDefinition WriteArrow(ArcheryWood wood, ArcheryTip tip, ItemDefinition stick, ItemDefinition arrowhead)
        {
            string name = ArcheryTuning.ArrowAssetName(wood, tip);
            float damage = ArcheryTuning.ArrowDamage(wood, tip);
            ArrowDefinition arrow = GoodsAssets.LoadOrCreate($"{ItemFolder}/{name}.asset",
                () => ArrowDefinition.Create(ArcheryTuning.ArrowId(wood, tip), name, stick, arrowhead, damage, ArrowStack));
            var serialized = new SerializedObject(arrow);
            serialized.FindProperty("displayName").stringValue = ArcheryTuning.ArrowName(wood, tip);
            serialized.FindProperty("itemType").intValue = (int)ItemType.Weapon;
            serialized.FindProperty("maxStack").intValue = ArrowStack;
            serialized.FindProperty("iconShape").intValue = (int)ItemIconShape.Model;
            serialized.FindProperty("shaft").objectReferenceValue = stick;
            serialized.FindProperty("tip").objectReferenceValue = arrowhead;
            serialized.FindProperty("damage").floatValue = damage;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return arrow;
        }

        /// <summary>
        /// The lot that prices one item nearest to <paramref name="value"/> coins: whole coins for one when it's worth
        /// a coin or more (to the nearest coin), else one coin for as many as come nearest.
        /// </summary>
        public static (int Coins, int Lot) LotFor(float value)
        {
            if (value <= 0f)
            {
                return (0, 1);
            }
            if (value >= 1f)
            {
                return ((int)Math.Round(value, MidpointRounding.AwayFromZero), 1);
            }
            return (1, Mathf.Max(1, (int)Math.Round(1f / value, MidpointRounding.AwayFromZero)));
        }
    }
}
