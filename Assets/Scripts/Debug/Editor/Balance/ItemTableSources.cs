using System.Collections.Generic;
using System.Linq;
using Clube.Core;
using UnityEditor;

namespace Clube.Debug.Editor
{
    /// <summary>One way an item is made: the recipe (a swap or ingot variant included) and the listed recipe it comes from.</summary>
    public readonly struct ItemRecipe
    {
        /// <summary>The recipe as it is made: its inputs, output and work.</summary>
        public readonly Recipe Recipe;

        /// <summary>The recipe asset stations list (the same as <see cref="Recipe"/> unless that is a derived variant).</summary>
        public readonly Recipe Listed;

        public ItemRecipe(Recipe recipe, Recipe listed)
        {
            Recipe = recipe;
            Listed = listed;
        }
    }

    /// <summary>
    /// Everything the item table reads (GL922), loaded from the live assets: every <see cref="ItemDefinition"/>, every
    /// <see cref="Recipe"/> with its derived variants, the master <see cref="PriceList"/>, the shops, the terrain materials,
    /// which stations offer each recipe and what is made on a boulder (<see cref="BoulderActionIndex"/>). Nothing here is typed by hand, so new items (knives, flutes) show up as they are added.
    /// </summary>
    public sealed class ItemTableSources
    {
        private readonly Dictionary<ItemDefinition, List<ItemRecipe>> recipesByOutput = new Dictionary<ItemDefinition, List<ItemRecipe>>();

        private List<(ItemDefinition Item, ItemWay Way)> boulderWays;

        /// <summary>Every item asset, sorted by name.</summary>
        public IReadOnlyList<ItemDefinition> Items { get; private set; }

        /// <summary>The price list every shop prices from (the Merchant prices asset); null when the project has none.</summary>
        public PriceList Prices { get; private set; }

        /// <summary>Every shop, sorted by name.</summary>
        public IReadOnlyList<ShopSpecialty> Shops { get; private set; }

        /// <summary>Every terrain material asset, sorted by name.</summary>
        public IReadOnlyList<VoxelMaterial> Materials { get; private set; }

        /// <summary>Which named stations offer each recipe.</summary>
        public StationRecipeIndex Stations { get; private set; }

        /// <summary>The ways a boulder makes <paramref name="item"/> (knapping, crushing); empty when it doesn't.</summary>
        public IEnumerable<ItemWay> BoulderWaysFor(ItemDefinition item)
        {
            return boulderWays.Where(made => made.Item == item).Select(made => made.Way);
        }

        /// <summary>Loads everything from the project's assets.</summary>
        public static ItemTableSources Load()
        {
            var sources = new ItemTableSources
            {
                Items = LoadAll<ItemDefinition>().OrderBy(item => item.DisplayName).ThenBy(item => item.Id).ToList(),
                Prices = LoadAll<PriceList>().OrderByDescending(list => list.Prices.Count).FirstOrDefault(),
                Shops = LoadAll<ShopSpecialty>().OrderBy(shop => shop.ShopName).ToList(),
                Materials = LoadAll<VoxelMaterial>().OrderBy(material => material.DisplayName).ToList(),
                Stations = StationRecipeIndex.Build(),
            };
            // After the prices, which it values the inputs with.
            sources.boulderWays = BoulderActionIndex.Build(sources);
            foreach (Recipe recipe in LoadAll<Recipe>().OrderBy(recipe => recipe.name))
            {
                sources.AddRecipe(recipe, recipe);
                foreach (Recipe variant in recipe.SwapVariants().Concat(recipe.IngotVariants()))
                {
                    sources.AddRecipe(variant, recipe);
                }
            }
            return sources;
        }

        /// <summary>The ways <paramref name="item"/> is made; empty when no recipe makes it.</summary>
        public IReadOnlyList<ItemRecipe> RecipesFor(ItemDefinition item)
        {
            return recipesByOutput.TryGetValue(item, out List<ItemRecipe> list) ? list : (IReadOnlyList<ItemRecipe>)System.Array.Empty<ItemRecipe>();
        }

        /// <summary>What the price list pays for one <paramref name="item"/> at ordinary quality, unworn; false when it isn't bought.</summary>
        public bool TryGetValue(ItemDefinition item, out float coinsEach)
        {
            coinsEach = 0f;
            if (Prices == null || item == null || !Prices.TryGetLot(item, out int coins, out int lot))
            {
                return false;
            }
            coinsEach = coins / (float)lot;
            return true;
        }

        private void AddRecipe(Recipe recipe, Recipe listed)
        {
            ItemDefinition output = recipe.Output.Item;
            if (output == null)
            {
                return;
            }
            if (!recipesByOutput.TryGetValue(output, out List<ItemRecipe> list))
            {
                list = new List<ItemRecipe>();
                recipesByOutput[output] = list;
            }
            list.Add(new ItemRecipe(recipe, listed));
        }

        private static IEnumerable<T> LoadAll<T>() where T : UnityEngine.Object
        {
            return AssetDatabase.FindAssets("t:" + typeof(T).Name)
                .Select(guid => AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(asset => asset != null)
                .Distinct();
        }
    }
}
