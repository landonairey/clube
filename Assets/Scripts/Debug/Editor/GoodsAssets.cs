using System;
using System.Collections.Generic;
using Clube.Core;
using Clube.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Clube.Debug.Editor
{
    /// <summary>
    /// What the scripts that write items and recipes (<see cref="ArcheryGoods"/>, <see cref="CordageGoods"/>,
    /// <see cref="CarvingKnifeGoods"/>) share: loading or making assets, writing a recipe, offering it at station prefabs,
    /// stumps and journals, pricing items and adding them to a shop. Everything is safe to run again.
    /// </summary>
    internal static class GoodsAssets
    {
        public const string ItemFolder = "Assets/Config/Items";
        public const string RecipeFolder = "Assets/Config/Recipes";
        public const string PricesPath = "Assets/Config/Economy/Merchant prices.asset";
        public const string BlacksmithPath = "Assets/Config/Economy/Shops/Blacksmith.asset";
        public const string BenchPrefab = "Assets/Prefabs/Stations/Workbench.prefab";
        public const string AnvilPrefab = "Assets/Prefabs/Stations/Anvil.prefab";

        /// <summary>The scenes with a player: their journals list every recipe and their stumps offer the worktop ones.</summary>
        private static readonly string[] GameScenes =
        {
            "Assets/Scenes/MapGen.unity", "Assets/Scenes/WorldLab.unity", "Assets/Scenes/ProceduralWorldLab.unity", "Assets/Scenes/Tutorial.unity",
        };

        /// <summary>The item asset of that file name; throws when there is none.</summary>
        public static ItemDefinition Item(string name)
        {
            var item = AssetDatabase.LoadAssetAtPath<ItemDefinition>($"{ItemFolder}/{name}.asset");
            if (item == null)
            {
                throw new InvalidOperationException($"No item asset \"{name}\" in {ItemFolder}.");
            }
            return item;
        }

        /// <summary>Loads the asset at path, or creates it from <paramref name="make"/> when there is none.</summary>
        public static T LoadOrCreate<T>(string path, Func<T> make) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                AssetDatabase.CreateAsset(make(), path);
                asset = AssetDatabase.LoadAssetAtPath<T>(path);
            }
            return asset;
        }

        /// <summary>A recipe worked by strikes, with no swaps; an input may name a group (GL903). The unlock is left as it is.</summary>
        public static Recipe WriteRecipe(string name, StationKind station, SkillType skill, float strikes, float experience,
            ItemDefinition output, int count, params ItemAmount[] inputs)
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
                input.FindPropertyRelative("Group").objectReferenceValue = inputs[i].Group;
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

        /// <summary>An item group asset with exactly these members (GL903).</summary>
        public static ItemGroup WriteGroup(string path, string displayName, params ItemDefinition[] members)
        {
            ItemGroup group = LoadOrCreate(path, () => ItemGroup.Create(displayName, members));
            var serialized = new SerializedObject(group);
            serialized.FindProperty("displayName").stringValue = displayName;
            SerializedProperty list = serialized.FindProperty("members");
            list.arraySize = members.Length;
            for (int i = 0; i < members.Length; i++)
            {
                list.GetArrayElementAtIndex(i).objectReferenceValue = members[i];
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return group;
        }

        /// <summary>Adds the recipes a station prefab doesn't list yet.</summary>
        public static void Offer(string prefab, List<Recipe> recipes)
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

        /// <summary>Every game scene's journal lists the recipes (PlayerJournal), so the crafting journal can name them.</summary>
        public static void AddToJournals(List<Recipe> recipes)
        {
            AddInScenes<PlayerJournal>(recipes);
        }

        /// <summary>Every game scene's stumps offer the recipes (<see cref="StumpWorktops"/>).</summary>
        public static void OfferAtStumps(List<Recipe> recipes)
        {
            AddInScenes<StumpWorktops>(recipes);
        }

        // Adds the recipes to the "recipes" list of every T in the game scenes, saving the scenes it changes.
        private static void AddInScenes<T>(List<Recipe> recipes) where T : Component
        {
            foreach (string path in GameScenes)
            {
                Scene open = SceneManager.GetSceneByPath(path);
                bool wasOpen = open.IsValid() && open.isLoaded;
                Scene scene = wasOpen ? open : EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                bool changed = false;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    foreach (T component in root.GetComponentsInChildren<T>(true))
                    {
                        var serialized = new SerializedObject(component);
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

        /// <summary>Adds the items a shop doesn't buy yet.</summary>
        public static void AddToShop(string path, List<ItemDefinition> items)
        {
            var shop = new SerializedObject(AssetDatabase.LoadAssetAtPath<ShopSpecialty>(path));
            AddMissing(shop.FindProperty("buys"), items);
            shop.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Coins one of the item fetches at the merchant (its lot's coins over the lot); 0 when it isn't priced.</summary>
        public static float ValueOf(PriceList prices, ItemDefinition item)
        {
            return prices.TryGetLot(item, out int coins, out int lot) ? (float)coins / Mathf.Max(1, lot) : 0f;
        }

        /// <summary>Sets or adds each item's merchant price, from its value in coins.</summary>
        public static void Price(PriceList prices, List<(ItemDefinition Item, float Value)> values)
        {
            var serialized = new SerializedObject(prices);
            SerializedProperty rows = serialized.FindProperty("prices");
            foreach ((ItemDefinition item, float value) in values)
            {
                (int coins, int lot) = ArcheryGoods.LotFor(value);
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
