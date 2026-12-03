using System.Collections.Generic;
using Clube.Core;
using Clube.Game;
using UnityEditor;
using UnityEngine;

namespace Clube.Debug.Editor
{
    /// <summary>
    /// Builds the grind wheel (GL983) and the pulverized ores (GL984): <i>Clube → Items → Create grind wheel goods</i>
    /// writes a Pulverized material and item for every ore (appended after the other materials, falling and piling like
    /// sand, with a placeholder texture so its icon and model wear it), the grinding table (raw ore to crushed, crushed to
    /// pulverized, stone to crushed stone), the wheel's low-poly model and placeable prefab (<see cref="GrindWheel"/>, a
    /// machine <see cref="PowerPart"/>, a <see cref="PowerSpinner"/> turning the runner stone), its item and the workbench
    /// recipe: 50 boards of any wood and 50 stone. Safe to run again.
    /// </summary>
    public static class GrindWheelGoods
    {
        private const string PrefabPath = "Assets/Prefabs/Power/Grind Wheel.prefab";
        private const string MaterialFolder = "Assets/Config/Materials";
        private const string RegistryPath = MaterialFolder + "/MaterialRegistry.asset";
        private const string TextureFolder = "Assets/Textures/Terrain";
        private const string TablePath = GoodsAssets.ItemFolder + "/Grinding table.asset";
        private const string WoodMaterial = "Assets/Materials/Stations/Wood.mat";
        private const string IronMaterial = "Assets/Materials/Stations/Anvil.mat";
        private const string StoneMaterial = "Assets/Materials/Stations/Millstone.mat";

        private const int Boards = 50, Stones = 50;
        private const float Labour = 1.25f;

        // The stones: the bed stone fixed in the frame, the runner turning on it, both filling most of the 1 m square.
        private const float BedTop = 0.32f, RunnerHeight = 0.2f, StoneRadius = 0.44f;

        /// <summary>Each ore: its raw and crushed items, and the debug colour of its powder.</summary>
        private static readonly (string Raw, string Crushed, Color Colour)[] Ores =
        {
            ("Cassiterite", "Crushed cassiterite", new Color(0.4f, 0.36f, 0.33f)),
            ("Chalcopyrite", "Crushed chalcopyrite", new Color(0.58f, 0.5f, 0.36f)),
            ("Malachite", "Crushed malachite", new Color(0.44f, 0.56f, 0.4f)),
            ("Magnetite", "Crushed magnetite", new Color(0.3f, 0.3f, 0.32f)),
            ("Hematite", "Crushed hematite", new Color(0.54f, 0.38f, 0.35f)),
            ("Silver ore", "Crushed silver ore", new Color(0.62f, 0.62f, 0.65f)),
            ("Gold ore", "Crushed gold ore", new Color(0.6f, 0.54f, 0.4f)),
        };

        [MenuItem("Clube/Items/Create grind wheel goods")]
        public static void CreateAll()
        {
            Create();
            MaterialTextureTools.BuildTextureArrays();
            ItemCatalogBuilder.RebuildAll();
            ItemIconBaker.Bake(false);
            AssetDatabase.SaveAssets();
        }

        /// <summary>The materials, items, table, model, prefab, recipe, workbench list, journals and prices.</summary>
        public static void Create()
        {
            var prices = AssetDatabase.LoadAssetAtPath<PriceList>(GoodsAssets.PricesPath);
            var rows = new List<GrindingTable.Row>();
            var priced = new List<(ItemDefinition, float)>();
            var pulverized = new List<ItemDefinition>();
            foreach ((string raw, string crushedName, Color colour) in Ores)
            {
                ItemDefinition rawItem = GoodsAssets.Item(raw);
                ItemDefinition crushed = GoodsAssets.Item(crushedName);
                string name = "Pulverized " + raw.ToLowerInvariant();
                ItemDefinition powder = WritePowder(name, rawItem);
                WriteMaterial(name, colour, powder);
                rows.Add(new GrindingTable.Row(rawItem, crushed, true));
                rows.Add(new GrindingTable.Row(crushed, powder, true));
                pulverized.Add(powder);
                // A fifth more than the crushed ore: a second grind, a little richer.
                priced.Add((powder, GoodsAssets.ValueOf(prices, crushed) * 1.2f));
            }
            ItemDefinition stone = GoodsAssets.Item("Stone");
            ItemDefinition crushedStone = GoodsAssets.Item("Crushed stone");
            rows.Add(new GrindingTable.Row(stone, crushedStone, false));
            GrindingTable table = WriteTable(rows, crushedStone);

            WriteStoneMaterial();
            LowPolyModels.Save("Grind Wheel Frame", Frame());
            LowPolyModels.Save("Grind Wheel Runner", Runner());
            AssetDatabase.SaveAssets();
            GameObject prefab = MakePrefab(table);
            PlaceableDefinition wheel = WriteWheelItem(prefab);

            var boards = AssetDatabase.LoadAssetAtPath<ItemGroup>(WaterPowerGoods.BoardsGroupPath);
            var recipes = new List<Recipe>
            {
                Unlocked(GoodsAssets.WriteRecipe("Build grind wheel", StationKind.Worktop, SkillType.Crafting, 10f, 80f, wheel, 1,
                    new ItemAmount(boards, Boards), new ItemAmount(stone, Stones))),
            };
            GoodsAssets.Offer(GoodsAssets.BenchPrefab, recipes);
            GoodsAssets.AddToJournals(recipes);

            float board = GoodsAssets.ValueOf(prices, GoodsAssets.Item("Oak boards"));
            priced.Add((wheel, (board * Boards + GoodsAssets.ValueOf(prices, stone) * Stones) * Labour));
            GoodsAssets.Price(prices, priced);
            AssetDatabase.SaveAssets();
        }

        // A pulverized ore: a sand-like heap in the inventory, whose purity is its ore's, as a crushed ore's is (GL186).
        private static ItemDefinition WritePowder(string name, ItemDefinition raw)
        {
            string id = name.ToLowerInvariant().Replace(' ', '-');
            ItemDefinition item = GoodsAssets.LoadOrCreate($"{GoodsAssets.ItemFolder}/{name}.asset", () => ItemDefinition.Create(id, name, 256));
            var serialized = new SerializedObject(item);
            serialized.FindProperty("id").stringValue = id;
            serialized.FindProperty("displayName").stringValue = name;
            serialized.FindProperty("maxStack").intValue = 256;
            serialized.FindProperty("unitVolume").floatValue = 1f;
            serialized.FindProperty("purityAs").objectReferenceValue = raw;
            serialized.FindProperty("iconShape").intValue = (int)ItemIconShape.Mound;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return item;
        }

        // Its ground form, after every other material: an ore (so a stack of it pours whole, not split by its minerals) that
        // falls and piles like sand (copied from crushed stone, GL571) and gives the pulverized item back.
        private static void WriteMaterial(string name, Color colour, ItemDefinition drop)
        {
            string path = $"{MaterialFolder}/{name}.asset";
            var registry = AssetDatabase.LoadAssetAtPath<MaterialRegistry>(RegistryPath);
            var material = AssetDatabase.LoadAssetAtPath<VoxelMaterial>(path);
            int id = material != null ? material.Id : NextId(registry);
            if (material == null)
            {
                AssetDatabase.CopyAsset($"{MaterialFolder}/Crushed stone.asset", path);
                material = AssetDatabase.LoadAssetAtPath<VoxelMaterial>(path);
            }
            string key = name.ToLowerInvariant();
            MaterialTextureTools.Regenerate(key);
            var serialized = new SerializedObject(material);
            serialized.FindProperty("id").intValue = id;
            serialized.FindProperty("displayName").stringValue = name;
            serialized.FindProperty("category").intValue = (int)VoxelMaterialCategory.Ore;
            serialized.FindProperty("albedo").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureFolder}/{key}.png");
            serialized.FindProperty("debugColor").colorValue = colour;
            serialized.FindProperty("drop").objectReferenceValue = drop;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var list = new SerializedObject(registry);
            SerializedProperty materials = list.FindProperty("materials");
            for (int i = 0; i < materials.arraySize; i++)
            {
                if (materials.GetArrayElementAtIndex(i).objectReferenceValue == material)
                {
                    return;
                }
            }
            materials.arraySize++;
            materials.GetArrayElementAtIndex(materials.arraySize - 1).objectReferenceValue = material;
            list.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(registry);
        }

        private static int NextId(MaterialRegistry registry)
        {
            int highest = 0;
            foreach (VoxelMaterial material in registry.Materials)
            {
                if (material != null)
                {
                    highest = Mathf.Max(highest, material.Id);
                }
            }
            if (highest + 1 >= MaterialRegistry.MaxMaterials)
            {
                throw new System.InvalidOperationException("No material ids left.");
            }
            return highest + 1;
        }

        private static GrindingTable WriteTable(List<GrindingTable.Row> rows, ItemDefinition crushedStone)
        {
            GrindingTable table = GoodsAssets.LoadOrCreate(TablePath, () => GrindingTable.Create(crushedStone));
            var serialized = new SerializedObject(table);
            serialized.FindProperty("crushedStone").objectReferenceValue = crushedStone;
            SerializedProperty list = serialized.FindProperty("rows");
            list.arraySize = rows.Count;
            for (int i = 0; i < rows.Count; i++)
            {
                SerializedProperty row = list.GetArrayElementAtIndex(i);
                row.FindPropertyRelative("Input").objectReferenceValue = rows[i].Input;
                row.FindPropertyRelative("Output").objectReferenceValue = rows[i].Output;
                row.FindPropertyRelative("Crushes").boolValue = rows[i].Crushes;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return table;
        }

        // The millstones' grey, a copy of the workbench's wood material in stone's colour.
        private static void WriteStoneMaterial()
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(StoneMaterial) != null)
            {
                return;
            }
            var wood = AssetDatabase.LoadAssetAtPath<Material>(WoodMaterial);
            var stone = new Material(wood) { name = "Millstone" };
            stone.SetColor("_BaseColor", new Color(0.56f, 0.55f, 0.53f));
            stone.SetTexture("_BaseMap", null);
            AssetDatabase.CreateAsset(stone, StoneMaterial);
        }

        private static PlaceableDefinition WriteWheelItem(GameObject prefab)
        {
            const string name = "Grind wheel", id = "grind-wheel";
            PlaceableDefinition item = GoodsAssets.LoadOrCreate($"{GoodsAssets.ItemFolder}/{name}.asset", () => PlaceableDefinition.Create(id, name));
            var serialized = new SerializedObject(item);
            serialized.FindProperty("itemType").intValue = (int)ItemType.Tool;
            serialized.FindProperty("id").stringValue = id;
            serialized.FindProperty("displayName").stringValue = name;
            serialized.FindProperty("maxStack").intValue = 1;
            serialized.FindProperty("unitVolume").floatValue = 3f;
            serialized.FindProperty("prefab").objectReferenceValue = prefab;
            serialized.FindProperty("dropsMix").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return item;
        }

        // Listed at the workbench from the start (Crafting 1), like the water wheel.
        private static Recipe Unlocked(Recipe recipe)
        {
            var serialized = new SerializedObject(recipe);
            serialized.FindProperty("unlockSkill").intValue = (int)SkillType.Crafting;
            serialized.FindProperty("unlockLevel").intValue = 1;
            serialized.FindProperty("qualityFactor").floatValue = 1f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return recipe;
        }

        // The frame and bed stone stand still; the runner stone turns about the upright axle (the rotor's local z points up,
        // as a power spinner turns about local z), its mesh in a child turned back so it's modelled y-up.
        private static GameObject MakePrefab(GrindingTable table)
        {
            var root = new GameObject("Grind Wheel");
            try
            {
                Material[] looks =
                {
                    AssetDatabase.LoadAssetAtPath<Material>(WoodMaterial),
                    AssetDatabase.LoadAssetAtPath<Material>(StoneMaterial),
                    AssetDatabase.LoadAssetAtPath<Material>(IronMaterial),
                };
                root.AddComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>("Assets/Models/Grind Wheel Frame.asset");
                root.AddComponent<MeshRenderer>().sharedMaterials = looks;
                var rotor = new GameObject("Rotor");
                rotor.transform.SetParent(root.transform, false);
                rotor.transform.localPosition = new Vector3(0f, BedTop, 0f);
                rotor.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                var runner = new GameObject("Runner");
                runner.transform.SetParent(rotor.transform, false);
                runner.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                runner.AddComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>("Assets/Models/Grind Wheel Runner.asset");
                runner.AddComponent<MeshRenderer>().sharedMaterials = looks;
                var box = root.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 0.5f, 0f);
                box.size = new Vector3(0.98f, 1f, 0.98f);
                root.AddComponent<PlacedObject>();
                root.AddComponent<PowerPart>().SetRole(PowerRole.Machine);
                var spinner = new SerializedObject(root.AddComponent<PowerSpinner>());
                spinner.FindProperty("rotor").objectReferenceValue = rotor.transform;
                spinner.FindProperty("degreesPerSecond").floatValue = 45f;
                spinner.ApplyModifiedPropertiesWithoutUndo();
                var wheel = new SerializedObject(root.AddComponent<GrindWheel>());
                wheel.FindProperty("table").objectReferenceValue = table;
                wheel.ApplyModifiedPropertiesWithoutUndo();
                return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // Submeshes: 0 wood, 1 stone, 2 iron. A square sill of beams at the cell's edges, the bed stone on it, and a gallows of
        // two posts and a crossbeam holding the axle's iron bearing above the runner.
        private static UnityEngine.Mesh Frame()
        {
            var model = new LowPolyModels.ModelBuilder(3);
            foreach (float side in new[] { -0.44f, 0.44f })
            {
                model.Box(0, new Vector3(side, 0.05f, 0f), new Vector3(0.1f, 0.1f, 0.98f));
                model.Box(0, new Vector3(0f, 0.05f, side), new Vector3(0.78f, 0.1f, 0.1f));
                model.Box(0, new Vector3(side, 0.55f, 0f), new Vector3(0.1f, 1.1f, 0.1f));
            }
            model.Box(0, new Vector3(0f, 1.05f, 0f), new Vector3(0.98f, 0.1f, 0.12f));
            model.Box(2, new Vector3(0f, 0.97f, 0f), new Vector3(0.14f, 0.08f, 0.14f));
            Disc(model, 1, 0.08f, BedTop - 0.025f, StoneRadius); // a dark seam between the stones
            return model.Build("Grind Wheel Frame");
        }

        // The runner stone about its axle (local origin at the bed stone's face): a thick disc with an iron eye, the upright
        // axle up to the bearing, and a wooden sweep arm across the top.
        private static UnityEngine.Mesh Runner()
        {
            var model = new LowPolyModels.ModelBuilder(3);
            Disc(model, 1, 0.01f, RunnerHeight, StoneRadius - 0.02f);
            model.Box(2, new Vector3(0f, RunnerHeight + 0.01f, 0f), new Vector3(0.16f, 0.03f, 0.16f));
            model.Box(2, new Vector3(0f, 0.4f, 0f), new Vector3(0.07f, 0.66f, 0.07f));
            model.Box(0, new Vector3(0f, RunnerHeight + 0.06f, 0f), new Vector3(0.7f, 0.06f, 0.08f));
            return model.Build("Grind Wheel Runner");
        }

        // A sixteen-sided disc from y0 to y1: eight boxes turned about the upright.
        private static void Disc(LowPolyModels.ModelBuilder model, int submesh, float y0, float y1, float radius)
        {
            float width = 2f * radius * Mathf.Tan(Mathf.PI / 16f) + 0.01f;
            for (int k = 0; k < 8; k++)
            {
                model.Box(submesh, new Vector3(0f, (y0 + y1) * 0.5f, 0f), new Vector3(width, y1 - y0, 2f * radius), Quaternion.Euler(0f, k * 22.5f, 0f));
            }
        }
    }
}
