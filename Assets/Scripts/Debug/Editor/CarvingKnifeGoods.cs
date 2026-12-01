using System.Collections.Generic;
using Clube.Core;
using UnityEditor;
using UnityEngine;

namespace Clube.Debug.Editor
{
    /// <summary>
    /// The carving knives (GL931): <i>Clube → Items → Create carving knives</i> writes, from the rows below, a flint, copper,
    /// bronze, iron and steel knife (small tools, each better than the one before), their recipes (the flint or the metal's
    /// ingot and one cordage; flint to bronze at a stump or the workbench, iron and steel at the workbench only), the
    /// "Carving knife" group for recipes that take any of them (the flutes, GL932), and their prices; then rebuilds the item
    /// catalog and bakes the icons. Needs the cordage goods (<see cref="CordageGoods"/>). Safe to run again.
    /// </summary>
    public static class CarvingKnifeGoods
    {
        private const string GroupPath = GoodsAssets.ItemFolder + "/Carving knives (group).asset";

        /// <summary>The "Carving knife" group: any of the five knives (GL932's flutes take one).</summary>
        public static ItemGroup Group => AssetDatabase.LoadAssetAtPath<ItemGroup>(GroupPath);

        // What the crafter adds to the value of the inputs, as a share.
        private const float Labour = 1.25f;

        // One knife: its material (the asset it's cut from), how it works, how it's mended, when it unlocks and where it's made.
        private struct Knife
        {
            public string Material, Input;
            public float Power, HitsPerSecond, WearLost, Strikes, Experience;
            public int Hits, Unlock;
            public bool AtStumps;
        }

        private static readonly Knife[] Knives =
        {
            new Knife { Material = "Flint", Input = "Flint", Power = 0.6f, HitsPerSecond = 2.4f, Hits = 60, Unlock = 2, Strikes = 4f, Experience = 8f, AtStumps = true },
            new Knife { Material = "Copper", Input = "Copper ingot", Power = 0.7f, HitsPerSecond = 2.5f, Hits = 100, WearLost = 0.25f, Unlock = 3, Strikes = 6f, Experience = 12f, AtStumps = true },
            new Knife { Material = "Bronze", Input = "Bronze ingot", Power = 0.8f, HitsPerSecond = 2.65f, Hits = 160, WearLost = 0.1f, Unlock = 4, Strikes = 6f, Experience = 16f, AtStumps = true },
            new Knife { Material = "Iron", Input = "Iron ingot", Power = 0.9f, HitsPerSecond = 2.8f, Hits = 240, WearLost = 0.08f, Unlock = 5, Strikes = 8f, Experience = 20f },
            new Knife { Material = "Steel", Input = "Steel ingot", Power = 1f, HitsPerSecond = 3f, Hits = 360, WearLost = 0.05f, Unlock = 6, Strikes = 10f, Experience = 26f },
        };

        [MenuItem("Clube/Items/Create carving knives")]
        public static void CreateAll()
        {
            Create();
            ItemCatalogBuilder.RebuildAll();
            ItemIconBaker.Bake(false);
            AssetDatabase.SaveAssets();
        }

        /// <summary>The items, group, recipes, station lists, journals, shop and prices.</summary>
        public static void Create()
        {
            var prices = AssetDatabase.LoadAssetAtPath<PriceList>(GoodsAssets.PricesPath);
            ItemGroup cordage = CordageGoods.Group;
            var items = new List<ItemDefinition>();
            var bench = new List<Recipe>();
            var stumps = new List<Recipe>();
            var metal = new List<ItemDefinition>();
            var priced = new List<(ItemDefinition, float)>();

            foreach (Knife knife in Knives)
            {
                ItemDefinition input = GoodsAssets.Item(knife.Input);
                bool flint = knife.Material == "Flint";
                ToolDefinition item = WriteKnife(knife, flint ? null : input);
                items.Add(item);
                Recipe recipe = GoodsAssets.WriteRecipe($"Make {item.Id.Replace('-', ' ')}", StationKind.Worktop, SkillType.Crafting,
                    knife.Strikes, knife.Experience, item, 1, new ItemAmount(input, 1), new ItemAmount(cordage, 1));
                var unlock = new SerializedObject(recipe);
                unlock.FindProperty("unlockSkill").intValue = (int)SkillType.Crafting;
                unlock.FindProperty("unlockLevel").intValue = knife.Unlock;
                unlock.ApplyModifiedPropertiesWithoutUndo();
                bench.Add(recipe);
                if (knife.AtStumps)
                {
                    stumps.Add(recipe);
                }
                if (!flint)
                {
                    metal.Add(item);
                }
                priced.Add((item, (GoodsAssets.ValueOf(prices, input) + GoodsAssets.ValueOf(prices, cordage.First)) * Labour));
            }

            GoodsAssets.WriteGroup(GroupPath, "Carving knife", items.ToArray());
            GoodsAssets.Offer(GoodsAssets.BenchPrefab, bench);
            GoodsAssets.OfferAtStumps(stumps);
            GoodsAssets.AddToJournals(bench);
            GoodsAssets.AddToShop(GoodsAssets.BlacksmithPath, metal);
            GoodsAssets.Price(prices, priced);
            AssetDatabase.SaveAssets();
        }

        // A carving knife: a one-sample blade (like the hand axe) that works only what a hand axe can.
        private static ToolDefinition WriteKnife(Knife knife, ItemDefinition repair)
        {
            string name = $"{knife.Material} carving knife";
            string id = name.ToLowerInvariant().Replace(' ', '-');
            ToolDefinition tool = GoodsAssets.LoadOrCreate($"{GoodsAssets.ItemFolder}/{name}.asset",
                () => ToolDefinition.Create(id, name, 1, knife.Power));
            var serialized = new SerializedObject(tool);
            serialized.FindProperty("itemType").intValue = (int)ItemType.Tool;
            serialized.FindProperty("maxStack").intValue = 1;
            serialized.FindProperty("iconShape").intValue = (int)ItemIconShape.Auto;
            serialized.FindProperty("impactSize").intValue = 1;
            serialized.FindProperty("power").floatValue = knife.Power;
            serialized.FindProperty("maxHits").intValue = knife.Hits;
            serialized.FindProperty("hitsPerSecond").floatValue = knife.HitsPerSecond;
            serialized.FindProperty("hitsOnAnything").intValue = 0;
            serialized.FindProperty("tier").intValue = 1;
            serialized.FindProperty("aimedOnly").boolValue = true;
            serialized.FindProperty("repairItem").objectReferenceValue = repair;
            serialized.FindProperty("wearLostPerRepair").floatValue = repair != null ? knife.WearLost : 0.25f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return tool;
        }
    }
}
