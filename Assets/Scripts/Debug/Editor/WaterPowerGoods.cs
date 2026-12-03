using System.Collections.Generic;
using Clube.Core;
using Clube.Game;
using UnityEditor;
using UnityEngine;

namespace Clube.Debug.Editor
{
    /// <summary>
    /// Builds the water wheel and drive shaft (GL982, the first piece of DV2): <i>Clube → Items → Create water power goods</i>
    /// writes their low-poly models, placeable prefabs (<see cref="WaterWheel"/>, <see cref="PowerPart"/>,
    /// <see cref="PowerSpinner"/>), the items, a "Boards" group of every wood's boards, and the workbench recipes: the
    /// wheel from 100 boards, a 1 m shaft section from 5. Safe to run again after changing a shape.
    /// </summary>
    public static class WaterPowerGoods
    {
        private const string PrefabFolder = "Assets/Prefabs/Power";
        private const string WheelPrefab = PrefabFolder + "/Water Wheel.prefab";
        private const string ShaftPrefab = PrefabFolder + "/Drive Shaft.prefab";
        private const string WoodMaterial = "Assets/Materials/Stations/Wood.mat";
        private const string IronMaterial = "Assets/Materials/Stations/Anvil.mat";

        /// <summary>Any boards, for recipes that take whichever wood the player has (GL982).</summary>
        public const string BoardsGroupPath = GoodsAssets.ItemFolder + "/Boards (group).asset";

        private const int WheelBoards = 100, ShaftBoards = 5;
        private const float Labour = 1.25f;

        // The wheel's hub height and radius: the rim just meets the river bed it stands on.
        private const float HubHeight = 1.15f, Radius = 1.1f;
        private const float ShaftHeight = 0.6f;

        [MenuItem("Clube/Items/Create water power goods")]
        public static void CreateAll()
        {
            Create();
            ItemCatalogBuilder.RebuildAll();
            ItemIconBaker.Bake(false);
            AssetDatabase.SaveAssets();
        }

        /// <summary>The models, prefabs, items, group, recipes, workbench list, journals and prices.</summary>
        public static void Create()
        {
            if (!AssetDatabase.IsValidFolder(PrefabFolder))
            {
                AssetDatabase.CreateFolder("Assets/Prefabs", "Power");
            }
            LowPolyModels.Save("Water Wheel Frame", WheelFrame());
            LowPolyModels.Save("Water Wheel Rotor", WheelRotor());
            LowPolyModels.Save("Drive Shaft Trestles", ShaftTrestles());
            LowPolyModels.Save("Drive Shaft Log", ShaftLog());
            AssetDatabase.SaveAssets();

            GameObject wheelPrefab = MakePrefab(WheelPrefab, "Water Wheel", "Water Wheel Frame", "Water Wheel Rotor", HubHeight, PowerRole.Source,
                new Vector3(0f, HubHeight, 0f), new Vector3(2f * Radius + 0.1f, 2f * Radius + 0.1f, 0.9f), 30f);
            GameObject shaftPrefab = MakePrefab(ShaftPrefab, "Drive Shaft", "Drive Shaft Trestles", "Drive Shaft Log", ShaftHeight, PowerRole.Shaft,
                new Vector3(0f, ShaftHeight * 0.5f + 0.05f, 0f), new Vector3(0.5f, ShaftHeight + 0.1f, 0.96f), 120f);

            PlaceableDefinition wheel = WriteItem("Water wheel", "water-wheel", wheelPrefab, 1, 4f);
            PlaceableDefinition shaft = WriteItem("Drive shaft", "drive-shaft", shaftPrefab, 20, 0.5f);

            ItemDefinition oak = GoodsAssets.Item("Oak boards"), maple = GoodsAssets.Item("Maple boards"), yew = GoodsAssets.Item("Yew boards");
            ItemGroup boards = GoodsAssets.WriteGroup(BoardsGroupPath, "Boards", oak, maple, yew);

            var recipes = new List<Recipe>
            {
                Unlocked(GoodsAssets.WriteRecipe("Build water wheel", StationKind.Worktop, SkillType.Crafting, 10f, 80f, wheel, 1,
                    new ItemAmount(boards, WheelBoards))),
                Unlocked(GoodsAssets.WriteRecipe("Build drive shaft", StationKind.Worktop, SkillType.Crafting, 2f, 6f, shaft, 1,
                    new ItemAmount(boards, ShaftBoards))),
            };
            GoodsAssets.Offer(GoodsAssets.BenchPrefab, recipes);
            GoodsAssets.AddToJournals(recipes);

            var prices = AssetDatabase.LoadAssetAtPath<PriceList>(GoodsAssets.PricesPath);
            float board = GoodsAssets.ValueOf(prices, oak);
            GoodsAssets.Price(prices, new List<(ItemDefinition, float)>
            {
                (wheel, board * WheelBoards * Labour),
                (shaft, board * ShaftBoards * Labour),
            });
            AssetDatabase.SaveAssets();
        }

        // Listed at the workbench from the start (Crafting 1), like the spinning wheel.
        private static Recipe Unlocked(Recipe recipe)
        {
            var serialized = new SerializedObject(recipe);
            serialized.FindProperty("unlockSkill").intValue = (int)SkillType.Crafting;
            serialized.FindProperty("unlockLevel").intValue = 1;
            serialized.FindProperty("qualityFactor").floatValue = 1f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return recipe;
        }

        private static PlaceableDefinition WriteItem(string name, string id, GameObject prefab, int stack, float volume)
        {
            PlaceableDefinition item = GoodsAssets.LoadOrCreate($"{GoodsAssets.ItemFolder}/{name}.asset", () => PlaceableDefinition.Create(id, name));
            var serialized = new SerializedObject(item);
            serialized.FindProperty("itemType").intValue = (int)ItemType.Tool;
            serialized.FindProperty("id").stringValue = id;
            serialized.FindProperty("displayName").stringValue = name;
            serialized.FindProperty("maxStack").intValue = stack;
            serialized.FindProperty("unitVolume").floatValue = volume;
            serialized.FindProperty("prefab").objectReferenceValue = prefab;
            serialized.FindProperty("dropsMix").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return item;
        }

        // A still body (frame or trestles) with a turning child (the rotor, its local z the axle) at the axle's height.
        private static GameObject MakePrefab(string path, string name, string bodyMesh, string rotorMesh, float axleHeight, PowerRole role,
            Vector3 colliderCentre, Vector3 colliderSize, float degreesPerSecond)
        {
            var root = new GameObject(name);
            try
            {
                Material wood = AssetDatabase.LoadAssetAtPath<Material>(WoodMaterial);
                Material iron = AssetDatabase.LoadAssetAtPath<Material>(IronMaterial);
                root.AddComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>($"Assets/Models/{bodyMesh}.asset");
                root.AddComponent<MeshRenderer>().sharedMaterials = new[] { wood, iron };
                var rotor = new GameObject("Rotor");
                rotor.transform.SetParent(root.transform, false);
                rotor.transform.localPosition = new Vector3(0f, axleHeight, 0f);
                rotor.AddComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>($"Assets/Models/{rotorMesh}.asset");
                rotor.AddComponent<MeshRenderer>().sharedMaterials = new[] { wood, iron };
                var box = root.AddComponent<BoxCollider>();
                box.center = colliderCentre;
                box.size = colliderSize;
                root.AddComponent<PlacedObject>();
                root.AddComponent<PowerPart>().SetRole(role);
                var spinner = new SerializedObject(root.AddComponent<PowerSpinner>());
                spinner.FindProperty("rotor").objectReferenceValue = rotor.transform;
                spinner.FindProperty("degreesPerSecond").floatValue = degreesPerSecond;
                spinner.ApplyModifiedPropertiesWithoutUndo();
                if (role == PowerRole.Source)
                {
                    root.AddComponent<WaterWheel>();
                }
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // Submeshes: 0 wood, 1 iron. Two posts either side of the wheel, on sill beams, with iron bearings at the hub.
        // The axle runs along z; everything keeps within 0.45 m of the cell's centre along it, so shafts fit beside.
        private static Mesh WheelFrame()
        {
            var model = new LowPolyModels.ModelBuilder(2);
            foreach (float z in new[] { -0.38f, 0.38f })
            {
                model.Box(0, new Vector3(0f, 0.06f, z), new Vector3(1.0f, 0.12f, 0.12f));
                model.Box(0, new Vector3(0f, (HubHeight + 0.12f) * 0.5f, z), new Vector3(0.14f, HubHeight + 0.12f, 0.12f));
                model.Box(0, new Vector3(-0.25f, 0.4f, z), new Vector3(0.08f, 0.75f, 0.08f), Quaternion.Euler(0f, 0f, -30f));
                model.Box(0, new Vector3(0.25f, 0.4f, z), new Vector3(0.08f, 0.75f, 0.08f), Quaternion.Euler(0f, 0f, 30f));
                model.Box(1, new Vector3(0f, HubHeight, z), new Vector3(0.2f, 0.16f, 0.14f));
            }
            return model.Build("Water Wheel Frame");
        }

        // The turning wheel about its hub (local origin): an axle through it, two sixteen-sided rims, eight spokes on each
        // side, and sixteen paddle boards between the rims.
        private static Mesh WheelRotor()
        {
            var model = new LowPolyModels.ModelBuilder(2);
            model.Box(0, Vector3.zero, new Vector3(0.12f, 0.12f, 0.9f));
            model.Box(1, Vector3.zero, new Vector3(0.24f, 0.24f, 0.5f));
            const int segments = 16;
            float chord = 2f * Radius * Mathf.Sin(Mathf.PI / segments) + 0.02f;
            foreach (float z in new[] { -0.24f, 0.24f })
            {
                for (int k = 0; k < segments; k++)
                {
                    float angle = (k + 0.5f) * 360f / segments;
                    float rad = angle * Mathf.Deg2Rad;
                    float inner = Radius * Mathf.Cos(Mathf.PI / segments) - 0.04f;
                    model.Box(0, new Vector3(inner * Mathf.Cos(rad), inner * Mathf.Sin(rad), z), new Vector3(0.08f, chord, 0.06f),
                        Quaternion.Euler(0f, 0f, angle));
                }
                for (int k = 0; k < 4; k++)
                {
                    model.Box(0, new Vector3(0f, 0f, z), new Vector3(2f * Radius - 0.1f, 0.06f, 0.05f), Quaternion.Euler(0f, 0f, k * 45f + 22.5f));
                }
            }
            for (int k = 0; k < segments; k++)
            {
                float angle = k * 360f / segments;
                float rad = angle * Mathf.Deg2Rad;
                float middle = Radius - 0.14f;
                model.Box(0, new Vector3(middle * Mathf.Cos(rad), middle * Mathf.Sin(rad), 0f), new Vector3(0.32f, 0.04f, 0.6f),
                    Quaternion.Euler(0f, 0f, angle));
            }
            return model.Build("Water Wheel Rotor");
        }

        // Two small A-frame trestles holding the log, inside the cell.
        private static Mesh ShaftTrestles()
        {
            var model = new LowPolyModels.ModelBuilder(2);
            foreach (float z in new[] { -0.3f, 0.3f })
            {
                model.Box(0, new Vector3(-0.1f, ShaftHeight * 0.5f, z), new Vector3(0.07f, ShaftHeight + 0.08f, 0.07f), Quaternion.Euler(0f, 0f, -14f));
                model.Box(0, new Vector3(0.1f, ShaftHeight * 0.5f, z), new Vector3(0.07f, ShaftHeight + 0.08f, 0.07f), Quaternion.Euler(0f, 0f, 14f));
                model.Box(0, new Vector3(0f, ShaftHeight * 0.45f, z), new Vector3(0.3f, 0.05f, 0.06f));
                model.Box(1, new Vector3(0f, ShaftHeight, z), new Vector3(0.2f, 0.08f, 0.1f));
            }
            return model.Build("Drive Shaft Trestles");
        }

        // A squared log the length of the cell, its corners planed (two boxes at 45°), with an iron collar at each end, so a
        // line of sections reads as one shaft.
        private static Mesh ShaftLog()
        {
            var model = new LowPolyModels.ModelBuilder(2);
            model.Box(0, Vector3.zero, new Vector3(0.12f, 0.12f, 0.98f));
            model.Box(0, Vector3.zero, new Vector3(0.12f, 0.12f, 0.98f), Quaternion.Euler(0f, 0f, 45f));
            foreach (float z in new[] { -0.44f, 0.44f })
            {
                model.Box(1, new Vector3(0f, 0f, z), new Vector3(0.16f, 0.16f, 0.06f));
            }
            return model.Build("Drive Shaft Log");
        }
    }
}
