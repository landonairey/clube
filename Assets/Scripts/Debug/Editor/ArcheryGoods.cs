using System;
using System.Collections.Generic;
using System.Linq;
using Clube.Core;
using Clube.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Clube.Debug.Editor
{
    /// <summary>
    /// Bows, arrowheads and arrows (GL904): <i>Clube → Items → Create bows and arrows</i> writes, from the rows in
    /// <see cref="ArcheryTuning"/>, the four bows (three sticks of one species and a string or twine, at the workbench),
    /// the seven arrowheads (stone, bone and flint at the workbench, the metals from an ingot at the anvil) and the 32 arrows (four
    /// shaft woods times eight tips, one stick and four arrowheads making four, or a stick alone four plain wooden ones),
    /// with their recipes; offers the recipes at the workbench and the anvil, adds them to each game scene's journal,
    /// prices everything from its inputs, then rebuilds the item catalog and bakes the icons. Safe to run again.
    /// </summary>
    public static class ArcheryGoods
    {
        private const string ItemFolder = "Assets/Config/Items";
        private const string RecipeFolder = "Assets/Config/Recipes";
        private const string PricesPath = "Assets/Config/Economy/Merchant prices.asset";
        private const string BlacksmithPath = "Assets/Config/Economy/Shops/Blacksmith.asset";
        private const string BenchPrefab = "Assets/Prefabs/Stations/Workbench.prefab";
        private const string AnvilPrefab = "Assets/Prefabs/Stations/Anvil.prefab";

        /// <summary>The scenes whose player journal lists every recipe.</summary>
        private static readonly string[] JournalScenes =
        {
            "Assets/Scenes/MapGen.unity", "Assets/Scenes/WorldLab.unity", "Assets/Scenes/ProceduralWorldLab.unity", "Assets/Scenes/Tutorial.unity",
        };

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
            ItemDefinition stringItem = Item("String"), twine = Item("Twine");
            var bench = new List<Recipe>();
            var anvil = new List<Recipe>();
            var priced = new List<(ItemDefinition Item, float Value)>();
            var blacksmith = new List<ItemDefinition>();

            foreach (ArcheryWood wood in ArcheryTuning.Woods)
            {
                ItemDefinition stick = Item(wood.StickAsset);
                BowDefinition bow = WriteBow(wood, stick);
                // 3 sticks of the one species and a string, or twine instead.
                Recipe recipe = WriteRecipe($"Make {ArcheryTuning.BowName(wood).ToLowerInvariant()}", StationKind.Worktop, SkillType.Crafting, 5f, 6f,
                    bow, 1, (stick, 3), (stringItem, 1));
                SetSwap(recipe, stringItem, twine);
                bench.Add(recipe);
                priced.Add((bow, (3f * ValueOf(prices, stick) + ValueOf(prices, stringItem)) * 2f));
            }

            var arrowheadValues = new Dictionary<string, float>();
            var arrowheadItems = new Dictionary<string, ItemDefinition>();
            foreach (Arrowhead head in Arrowheads)
            {
                ItemDefinition input = Item(head.Input);
                ItemDefinition arrowhead = WriteArrowhead(head);
                bool forged = head.Station == StationKind.Anvil;
                string verb = forged ? "Forge" : head.Material == "Stone" || head.Material == "Flint" ? "Knap" : "Carve";
                Recipe recipe = WriteRecipe($"{verb} {head.Material.ToLowerInvariant()} arrowheads", head.Station,
                    forged ? SkillType.Blacksmithing : SkillType.Crafting, forged ? 6f : 3f, forged ? 8f : 3f, arrowhead, head.Makes, (input, 1));
                (forged ? anvil : bench).Add(recipe);
                float value = ValueOf(prices, input) / head.Makes * Labour;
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
                        ? WriteRecipe(name, StationKind.Worktop, SkillType.Crafting, 2f, 2f, arrow, ArcheryTuning.ArrowsPerCraft, (stick, 1))
                        : WriteRecipe(name, StationKind.Worktop, SkillType.Crafting, 3f, 3f, arrow, ArcheryTuning.ArrowsPerCraft, (stick, 1),
                            (arrowhead, ArcheryTuning.ArrowheadsPerCraft));
                    bench.Add(recipe);
                    float tips = tip.IsPlain ? 0f : arrowheadValues[tip.Name] * ArcheryTuning.ArrowheadsPerCraft;
                    priced.Add((arrow, (ValueOf(prices, stick) + tips) / ArcheryTuning.ArrowsPerCraft * Labour));
                }
            }

            Offer(BenchPrefab, bench);
            Offer(AnvilPrefab, anvil);
            AssignFamilies();
            Price(prices, priced);
            AddToShop(BlacksmithPath, blacksmith);
            var all = new List<Recipe>(bench);
            all.AddRange(anvil);
            AddToJournals(all);
            AssetDatabase.SaveAssets();
            UnityEngine.Debug.Log($"Archery goods: {ArcheryTuning.Woods.Length} bows, {Arrowheads.Length} arrowheads, " +
                $"{ArcheryTuning.Woods.Length * ArcheryTuning.Tips.Length} arrows, {all.Count} recipes.");
            return all;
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
            RecipeFamily arrowheads = LoadOrCreate(ArrowheadFamilyPath, () => RecipeFamily.Create("Arrowheads", "Material"));
            RecipeFamily arrows = LoadOrCreate(ArrowFamilyPath, () => RecipeFamily.Create("Arrows", "Arrowhead", "Stick"));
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

        private static ItemDefinition Item(string name)
        {
            var item = AssetDatabase.LoadAssetAtPath<ItemDefinition>($"{ItemFolder}/{name}.asset");
            if (item == null)
            {
                throw new InvalidOperationException($"Archery goods: no item asset \"{name}\" in {ItemFolder}.");
            }
            return item;
        }

        // Loads the asset at path, or creates it from make() when there is none.
        private static T LoadOrCreate<T>(string path, Func<T> make) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                AssetDatabase.CreateAsset(make(), path);
                asset = AssetDatabase.LoadAssetAtPath<T>(path);
            }
            return asset;
        }

        private static BowDefinition WriteBow(ArcheryWood wood, ItemDefinition stick)
        {
            string name = ArcheryTuning.BowName(wood);
            BowDefinition bow = LoadOrCreate($"{ItemFolder}/{name}.asset",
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
            ItemDefinition item = LoadOrCreate($"{ItemFolder}/{name}.asset", () => ItemDefinition.Create(name.ToLowerInvariant().Replace(' ', '-'), name));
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
            ArrowDefinition arrow = LoadOrCreate($"{ItemFolder}/{name}.asset",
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

        // A recipe of exact inputs (never a group: a bow takes three sticks of its own species).
        private static Recipe WriteRecipe(string name, StationKind station, SkillType skill, float strikes, float experience,
            ItemDefinition output, int count, params (ItemDefinition Item, int Count)[] inputs)
        {
            Recipe recipe = LoadOrCreate($"{RecipeFolder}/{name}.asset",
                () => Recipe.Create(station, new ItemAmount(output, count), RecipeWork.Strikes, strikes));
            var serialized = new SerializedObject(recipe);
            serialized.FindProperty("station").intValue = (int)station;
            serialized.FindProperty("work").intValue = (int)RecipeWork.Strikes;
            serialized.FindProperty("amount").floatValue = strikes;
            serialized.FindProperty("output.Item").objectReferenceValue = output;
            serialized.FindProperty("output.Count").intValue = count;
            SerializedProperty list = serialized.FindProperty("inputs");
            list.arraySize = inputs.Length;
            for (int i = 0; i < inputs.Length; i++)
            {
                SerializedProperty input = list.GetArrayElementAtIndex(i);
                input.FindPropertyRelative("Item").objectReferenceValue = inputs[i].Item;
                input.FindPropertyRelative("Count").intValue = inputs[i].Count;
                input.FindPropertyRelative("Group").objectReferenceValue = null;
            }
            serialized.FindProperty("experienceSkill").intValue = (int)skill;
            serialized.FindProperty("experience").floatValue = experience;
            serialized.FindProperty("swapInput").objectReferenceValue = null;
            serialized.FindProperty("swapFor").arraySize = 0;
            serialized.FindProperty("swapOutputs").arraySize = 0;
            serialized.FindProperty("swapQualityFactors").arraySize = 0;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return recipe;
        }

        // The input other items may replace: the bow's string, which twine does as well.
        private static void SetSwap(Recipe recipe, ItemDefinition input, ItemDefinition other)
        {
            var serialized = new SerializedObject(recipe);
            serialized.FindProperty("swapInput").objectReferenceValue = input;
            SerializedProperty list = serialized.FindProperty("swapFor");
            list.arraySize = 1;
            list.GetArrayElementAtIndex(0).objectReferenceValue = other;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        // Adds the recipes a station prefab doesn't list yet.
        private static void Offer(string prefab, List<Recipe> recipes)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(prefab);
            try
            {
                var serialized = new SerializedObject(root.GetComponent<StationObject>());
                AddMissing(serialized.FindProperty("recipes"), recipes);
                serialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, prefab);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // Every game scene's journal lists every recipe (PlayerJournal), so the crafting journal can name them.
        private static void AddToJournals(List<Recipe> recipes)
        {
            foreach (string path in JournalScenes)
            {
                Scene open = SceneManager.GetSceneByPath(path);
                bool wasOpen = open.IsValid() && open.isLoaded;
                Scene scene = wasOpen ? open : EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                bool changed = false;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    foreach (PlayerJournal journal in root.GetComponentsInChildren<PlayerJournal>(true))
                    {
                        var serialized = new SerializedObject(journal);
                        changed |= AddMissing(serialized.FindProperty("recipes"), recipes);
                        serialized.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
                if (changed)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }
                if (!wasOpen && SceneManager.sceneCount > 1)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        // Appends the objects a list doesn't hold yet; true when it added any.
        private static bool AddMissing<T>(SerializedProperty list, List<T> values) where T : UnityEngine.Object
        {
            bool added = false;
            foreach (T value in values)
            {
                if (!ClothingGoods.Contains(list, value))
                {
                    list.arraySize++;
                    list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = value;
                    added = true;
                }
            }
            return added;
        }

        private static void AddToShop(string path, List<ItemDefinition> items)
        {
            var shop = new SerializedObject(AssetDatabase.LoadAssetAtPath<ShopSpecialty>(path));
            AddMissing(shop.FindProperty("buys"), items);
            shop.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Coins one of the item fetches at the merchant (its lot's coins over the lot); 0 when it isn't priced.</summary>
        private static float ValueOf(PriceList prices, ItemDefinition item)
        {
            return prices.TryGetLot(item, out int coins, out int lot) ? (float)coins / Mathf.Max(1, lot) : 0f;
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

        // Sets or adds each item's merchant price.
        private static void Price(PriceList prices, List<(ItemDefinition Item, float Value)> values)
        {
            var serialized = new SerializedObject(prices);
            SerializedProperty rows = serialized.FindProperty("prices");
            foreach ((ItemDefinition item, float value) in values)
            {
                (int coins, int lot) = LotFor(value);
                SerializedProperty row = null;
                for (int i = 0; i < rows.arraySize; i++)
                {
                    if (rows.GetArrayElementAtIndex(i).FindPropertyRelative("Item").objectReferenceValue == item)
                    {
                        row = rows.GetArrayElementAtIndex(i);
                        break;
                    }
                }
                if (row == null)
                {
                    rows.arraySize++;
                    row = rows.GetArrayElementAtIndex(rows.arraySize - 1);
                    row.FindPropertyRelative("Item").objectReferenceValue = item;
                }
                row.FindPropertyRelative("Coins").intValue = coins;
                row.FindPropertyRelative("Units").intValue = lot;
                row.FindPropertyRelative("ByVolume").boolValue = false;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
