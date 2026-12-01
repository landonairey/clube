using System.Collections.Generic;
using Clube.Core;
using UnityEditor;
using UnityEngine;

namespace Clube.Debug.Editor
{
    /// <summary>
    /// Cordage (GL929, GL930): <i>Clube → Items → Create cordage goods</i> writes Leather straps (1 leather makes 4 at a
    /// stump or the workbench) and Gut (a carcass drop, <c>AnimalSpeciesTable.GutId</c>), the "Cordage" group of string,
    /// twine, leather straps and gut, and makes the bows take any of it; prices the new items, then rebuilds the item
    /// catalog and bakes the icons. Safe to run again.
    /// </summary>
    public static class CordageGoods
    {
        private const string GroupPath = GoodsAssets.ItemFolder + "/Cordage (group).asset";

        private static readonly Color Leather = new Color(0.56f, 0.32f, 0.15f);
        private static readonly Color GutPink = new Color(0.85f, 0.6f, 0.55f);

        /// <summary>The "Cordage" group, which recipes that tie something take (made by <see cref="Create"/>).</summary>
        public static ItemGroup Group => AssetDatabase.LoadAssetAtPath<ItemGroup>(GroupPath);

        [MenuItem("Clube/Items/Create cordage goods")]
        public static void CreateAll()
        {
            Create();
            ItemCatalogBuilder.RebuildAll();
            ItemIconBaker.Bake(false);
            AssetDatabase.SaveAssets();
        }

        /// <summary>The items, group, recipes, station lists, journals and prices.</summary>
        public static void Create()
        {
            var prices = AssetDatabase.LoadAssetAtPath<PriceList>(GoodsAssets.PricesPath);
            ItemDefinition straps = WriteItem("leather-straps", "Leather straps", ItemIconShape.Straps, Leather);
            ItemDefinition gut = WriteItem(AnimalSpeciesTable.GutId, "Gut", ItemIconShape.Coil, GutPink);
            GoodsAssets.WriteGroup(GroupPath, "Cordage",
                GoodsAssets.Item("String"), GoodsAssets.Item("Twine"), straps, gut);

            Recipe cut = GoodsAssets.WriteRecipe("Cut leather straps", StationKind.Worktop, SkillType.Crafting, 2f, 2f,
                straps, 4, new ItemAmount(GoodsAssets.Item("Leather"), 1));
            var recipes = new List<Recipe> { cut };
            GoodsAssets.Offer(GoodsAssets.BenchPrefab, recipes);
            GoodsAssets.OfferAtStumps(recipes);
            GoodsAssets.AddToJournals(recipes);

            foreach (ArcheryWood wood in ArcheryTuning.Woods)
            {
                ArcheryGoods.WriteBowRecipe(wood);
            }

            // A strip is a quarter of a leather's 12 coins and the cutting.
            GoodsAssets.Price(prices, new List<(ItemDefinition, float)> { (straps, 4f), (gut, 3f) });
            AssetDatabase.SaveAssets();
        }

        private static ItemDefinition WriteItem(string id, string name, ItemIconShape shape, Color tint)
        {
            ItemDefinition item = GoodsAssets.LoadOrCreate($"{GoodsAssets.ItemFolder}/{name}.asset", () => ItemDefinition.Create(id, name));
            var serialized = new SerializedObject(item);
            serialized.FindProperty("itemType").intValue = (int)ItemType.Organic;
            serialized.FindProperty("maxStack").intValue = 64;
            serialized.FindProperty("iconShape").intValue = (int)shape;
            serialized.FindProperty("iconTint").colorValue = tint;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return item;
        }
    }
}
