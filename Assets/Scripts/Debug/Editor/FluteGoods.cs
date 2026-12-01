using System;
using System.Collections.Generic;
using Clube.Core;
using UnityEditor;
using UnityEngine;

namespace Clube.Debug.Editor
{
    /// <summary>
    /// The flutes (GL932): <i>Clube → Items → Create flutes</i> writes a birch, pine, maple and yew flute, each carved from one
    /// stick of its species with any carving knife (the "Carving knife" group, <see cref="CarvingKnifeGoods"/>), both used up,
    /// at a stump or the workbench; the Common Stick makes none. Then their journal entries and prices, the item catalog and
    /// the icons. Needs the carving knives. Safe to run again.
    /// </summary>
    public static class FluteGoods
    {
        // What the crafter adds to the value of the inputs, as a share.
        private const float Labour = 1.25f;

        // One flute: its wood (the name its items share), the stick asset it's carved from, and how high it plays.
        private static readonly (string Wood, string Stick, float Pitch)[] Flutes =
        {
            ("Birch", "Stick", 1.12f),
            ("Pine", "Pine stick", 1f),
            ("Maple", "Maple stick", 0.94f),
            ("Yew", "Yew stick", 0.84f),
        };

        [MenuItem("Clube/Items/Create flutes")]
        public static void CreateAll()
        {
            Create();
            ItemCatalogBuilder.RebuildAll();
            ItemIconBaker.Bake(false);
            AssetDatabase.SaveAssets();
        }

        /// <summary>For <c>-executeMethod</c> in batch mode: creates everything, then quits (1 on an error).</summary>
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

        /// <summary>The items, recipes, station lists, journals and prices.</summary>
        public static void Create()
        {
            ItemGroup knives = CarvingKnifeGoods.Group;
            if (knives == null)
            {
                throw new InvalidOperationException("No carving knife group: run Clube → Items → Create carving knives first.");
            }
            var prices = AssetDatabase.LoadAssetAtPath<PriceList>(GoodsAssets.PricesPath);
            var recipes = new List<Recipe>();
            var priced = new List<(ItemDefinition, float)>();
            foreach ((string wood, string stickName, float pitch) in Flutes)
            {
                ItemDefinition stick = GoodsAssets.Item(stickName);
                FluteDefinition flute = WriteFlute(wood, stick, pitch);
                Recipe recipe = GoodsAssets.WriteRecipe($"Carve {wood.ToLowerInvariant()} flute", StationKind.Worktop, SkillType.Crafting,
                    6f, 10f, flute, 1, new ItemAmount(knives, 1), new ItemAmount(stick, 1));
                var unlock = new SerializedObject(recipe);
                unlock.FindProperty("unlockSkill").intValue = (int)SkillType.Crafting;
                unlock.FindProperty("unlockLevel").intValue = 2;
                unlock.ApplyModifiedPropertiesWithoutUndo();
                recipes.Add(recipe);
                priced.Add((flute, (GoodsAssets.ValueOf(prices, knives.First) + GoodsAssets.ValueOf(prices, stick)) * Labour));
            }
            GoodsAssets.Offer(GoodsAssets.BenchPrefab, recipes);
            GoodsAssets.OfferAtStumps(recipes);
            GoodsAssets.AddToJournals(recipes);
            GoodsAssets.Price(prices, priced);
            AssetDatabase.SaveAssets();
        }

        private static FluteDefinition WriteFlute(string wood, ItemDefinition stick, float pitch)
        {
            string name = $"{wood} flute";
            FluteDefinition flute = GoodsAssets.LoadOrCreate($"{GoodsAssets.ItemFolder}/{name}.asset",
                () => FluteDefinition.Create(name.ToLowerInvariant().Replace(' ', '-'), name, stick, pitch));
            var serialized = new SerializedObject(flute);
            serialized.FindProperty("itemType").intValue = (int)ItemType.Tool;
            serialized.FindProperty("maxStack").intValue = 1;
            serialized.FindProperty("iconShape").intValue = (int)ItemIconShape.Auto;
            serialized.FindProperty("iconTint").colorValue = stick.IconTint;
            serialized.FindProperty("wood").objectReferenceValue = stick;
            serialized.FindProperty("pitch").floatValue = pitch;
            // On the ground it hits as a bare hand does; playing never wears it.
            serialized.FindProperty("power").floatValue = 0.5f;
            serialized.FindProperty("maxHits").intValue = 100;
            serialized.FindProperty("hitsOnAnything").intValue = 0;
            serialized.FindProperty("tier").intValue = 0;
            serialized.FindProperty("aimedOnly").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return flute;
        }
    }
}
