using System.Collections.Generic;
using System.IO;
using Clube.Core;
using UnityEditor;
using UnityEngine;

namespace Clube.Debug.Editor
{
    /// <summary>
    /// Editor tools for terrain material textures (M11):
    /// <list type="bullet">
    /// <item><i>Build texture array</i> packs every registry material's albedo into the
    /// registry's texture array, one layer per id. Run it after changing materials or textures.</item>
    /// <item><i>Generate placeholder textures</i> paints simple tileable noise textures for the
    /// starting materials (grass, dirt, stone and the three ores in stone), and cracked and
    /// loose stages of stone and copper (GL3), until real art exists.</item>
    /// </list>
    /// The texture array asset is generated, not tracked in git (it is over 50 MB): when the Editor
    /// opens and a registry has none, it is built from the albedos.
    /// </summary>
    public static class MaterialTextureTools
    {
        [InitializeOnLoadMethod]
        private static void BuildMissingTextureArrays()
        {
            // Waits for the first import to finish, so the albedos are loaded.
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    return;
                }
                foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(MaterialRegistry)))
                {
                    var registry = AssetDatabase.LoadAssetAtPath<MaterialRegistry>(AssetDatabase.GUIDToAssetPath(guid));
                    if (registry != null && registry.Textures == null)
                    {
                        BuildTextureArray(registry);
                    }
                }
            };
        }

        private const string PlaceholderFolder = "Assets/Textures/Terrain";
        private const int PlaceholderSize = 128;

        // Cracked and loose stages: fine enough to read per voxel at 4 voxels per metre.
        private const int DetailSize = 512;

        /// <summary>How broken a placeholder looks: whole, cracked or loose rubble (GL3).</summary>
        private enum Wear
        {
            Whole,
            Cracked,
            Loose,
            Bark,
            Leaves,
            Bricks,
            Cobbles,
            Planks,
            /// <summary>Coarse interlocking mineral grains (GL755): the base, mix and fleck colours are its three minerals.</summary>
            Grains,
            /// <summary>Stone with thin, faint hairline cracks: a claimed boulder's crack lines (backlog 2026-11-24b item 6).</summary>
            Hairline,
            /// <summary>Bark with thin loops of twine round it: a claimed stump's twine (backlog 2026-11-24b item 13).</summary>
            Rope,
        }

        private static readonly Color StoneBase = new Color(0.45f, 0.45f, 0.47f);
        private static readonly Color StoneMix = new Color(0.60f, 0.60f, 0.62f);
        // Chalcopyrite reads coppery orange next to gold's yellow (GL346; was brass yellow, 0.86, 0.72, 0.22).
        internal static readonly Color ChalcopyriteFleck = new Color(0.90f, 0.52f, 0.16f);
        private static readonly Color MalachiteFleck = new Color(0.48f, 0.66f, 0.30f);
        // Magnetite is black with a grey-lit edge on each square crystal (GL678; was steel blue, GL627: black specks read as cassiterite's
        // dark brown ones, and near coal); hematite reddish (GL621).
        internal static readonly Color MagnetiteFleck = new Color(0.05f, 0.05f, 0.06f);
        private static readonly Color MagnetiteFacet = new Color(0.30f, 0.30f, 0.33f);
        internal static readonly Color HematiteFleck = new Color(0.58f, 0.16f, 0.12f);
        private const float MalachiteFleckScale = 1.7f;

        // Natural colours for the placeholders: a base, a second colour mixed in by noise, for
        // ores the colour of the flecks scattered through stone, and how broken it looks (GL3).
        private static readonly Dictionary<string, (Color Base, Color Mix, Color? Fleck, Wear Wear)> Placeholders =
            new Dictionary<string, (Color, Color, Color?, Wear)>
            {
                { "grass", (new Color(0.30f, 0.50f, 0.18f), new Color(0.45f, 0.62f, 0.25f), null, Wear.Whole) },
                { "dirt", (new Color(0.40f, 0.28f, 0.18f), new Color(0.52f, 0.38f, 0.25f), null, Wear.Whole) },
                { "stone", (new Color(0.45f, 0.45f, 0.47f), new Color(0.60f, 0.60f, 0.62f), null, Wear.Whole) },
                { "gold", (new Color(0.45f, 0.45f, 0.47f), new Color(0.60f, 0.60f, 0.62f), new Color(0.95f, 0.78f, 0.25f), Wear.Whole) },
                { "silver", (new Color(0.45f, 0.45f, 0.47f), new Color(0.60f, 0.60f, 0.62f), new Color(0.88f, 0.90f, 0.95f), Wear.Whole) },
                { "chalcopyrite", (new Color(0.45f, 0.45f, 0.47f), new Color(0.60f, 0.60f, 0.62f), ChalcopyriteFleck, Wear.Whole) },
                { "malachite", (new Color(0.45f, 0.45f, 0.47f), new Color(0.60f, 0.60f, 0.62f), MalachiteFleck, Wear.Whole) },
                { "cracked stone", (StoneBase, StoneMix, null, Wear.Cracked) },
                { "loose stone", (StoneBase, StoneMix, null, Wear.Cobbles) },
                { "cracked chalcopyrite", (StoneBase, StoneMix, ChalcopyriteFleck, Wear.Cracked) },
                { "loose chalcopyrite", (StoneBase, StoneMix, ChalcopyriteFleck, Wear.Loose) },
                { "cracked malachite", (StoneBase, StoneMix, MalachiteFleck, Wear.Cracked) },
                { "loose malachite", (StoneBase, StoneMix, MalachiteFleck, Wear.Loose) },
                // Rock (id 10) is no longer a material (surface rocks are stone, 2026-10-20); kept so the entries after it keep their seeds.
                { "rock", (new Color(0.38f, 0.37f, 0.36f), new Color(0.55f, 0.53f, 0.5f), null, Wear.Whole) },
                // Birch (GL150): pale bark.
                { "wood", (new Color(0.82f, 0.80f, 0.74f), new Color(0.66f, 0.63f, 0.57f), null, Wear.Bark) },
                { "leaves", (new Color(0.22f, 0.32f, 0.2f), new Color(0.37f, 0.47f, 0.31f), null, Wear.Leaves) },
                { "clay", (new Color(0.62f, 0.45f, 0.33f), new Color(0.70f, 0.55f, 0.42f), null, Wear.Whole) },
                { "brick", (new Color(0.62f, 0.28f, 0.18f), new Color(0.70f, 0.36f, 0.24f), null, Wear.Bricks) },
                // Added last, so the entries above keep their seeds and textures.
                { "cassiterite", (new Color(0.45f, 0.45f, 0.47f), new Color(0.60f, 0.60f, 0.62f), new Color(0.22f, 0.15f, 0.10f), Wear.Whole) },
                // Maple (GL150, GL168): the old brown bark, and autumn leaves, a muted amber with a little red.
                { "maple wood", (new Color(0.36f, 0.25f, 0.16f), new Color(0.48f, 0.35f, 0.23f), null, Wear.Bark) },
                { "maple leaves", (new Color(0.46f, 0.3f, 0.16f), new Color(0.61f, 0.45f, 0.25f), null, Wear.Leaves) },
                // Sand (GL308): pale, fine-grained, on river and lake beds and shores.
                { "sand", (new Color(0.78f, 0.70f, 0.52f), new Color(0.86f, 0.79f, 0.62f), null, Wear.Whole) },
                { "refractory brick", (new Color(0.84f, 0.72f, 0.54f), new Color(0.9f, 0.8f, 0.62f), null, Wear.Bricks) },
                // Fallen leaves (GL350): the leaves' colours, a little duller, lying still.
                { "fallen leaves", (new Color(0.24f, 0.31f, 0.2f), new Color(0.38f, 0.44f, 0.3f), null, Wear.Leaves) },
                { "fallen maple leaves", (new Color(0.44f, 0.3f, 0.17f), new Color(0.57f, 0.43f, 0.26f), null, Wear.Leaves) },
                // Boards (GL411): sawn planks a voxel wide, oak a warm light brown, maple a redder brown.
                { "oak boards", (new Color(0.62f, 0.47f, 0.3f), new Color(0.71f, 0.56f, 0.37f), null, Wear.Planks) },
                { "maple boards", (new Color(0.56f, 0.35f, 0.22f), new Color(0.65f, 0.43f, 0.28f), null, Wear.Planks) },
                // Crushed stone (GL571): grey gravel, lighter than stone, lying loose like sand. Added last, so no seed moves.
                { "crushed stone", (new Color(0.55f, 0.55f, 0.57f), new Color(0.68f, 0.67f, 0.66f), null, Wear.Loose) },
                // The iron ores and coal (GL621, GL622), after the rest, so no seed moves: magnetite's crystals steel blue (GL627), hematite's
                // specks reddish, coal a black seam.
                { "magnetite", (StoneBase, StoneMix, MagnetiteFleck, Wear.Whole) },
                { "hematite", (StoneBase, StoneMix, HematiteFleck, Wear.Whole) },
                { "coal", (new Color(0.1f, 0.1f, 0.11f), new Color(0.2f, 0.2f, 0.22f), new Color(0.34f, 0.34f, 0.38f), Wear.Whole) },
                // Dead grass (GL633): the trodden grass of a walking path, "more yellow/brown in color". Added last, so no seed moves.
                { "dead grass", (new Color(0.52f, 0.44f, 0.22f), new Color(0.66f, 0.58f, 0.31f), null, Wear.Whole) },
                // Limestone (GL677): cream-grey rock, muted to sit just lighter and warmer than stone (GL756; was 0.74, 0.72, 0.64 to 0.84, 0.82, 0.74).
                // Added last, so no seed moves.
                { "limestone", (new Color(0.55f, 0.54f, 0.49f), new Color(0.65f, 0.63f, 0.57f), null, Wear.Whole) },
                // Pine (GL721): grey-brown furrowed bark, dark blue-green needles, and the needles' rusty fall. Added last, so no seed moves.
                { "pine wood", (new Color(0.3f, 0.22f, 0.16f), new Color(0.42f, 0.33f, 0.25f), null, Wear.Bark) },
                { "pine needles", (new Color(0.08f, 0.2f, 0.12f), new Color(0.16f, 0.3f, 0.18f), null, Wear.Leaves) },
                { "fallen pine needles", (new Color(0.4f, 0.27f, 0.15f), new Color(0.52f, 0.37f, 0.22f), null, Wear.Leaves) },
                // Sandstone and granite (GL737), the canyons' strata. Added last, so no seed moves.
                // Sandstone: a dusty tan between the dirt and the stone (GL756; was an orange 0.72, 0.47, 0.3 to 0.84, 0.6, 0.4).
                { "sandstone", (new Color(0.47f, 0.41f, 0.34f), new Color(0.56f, 0.5f, 0.42f), null, Wear.Whole) },
                // Granite: interlocking grains of dull pink feldspar, pale quartz and black mica (GL755), where cassiterite is plain
                // stone with round dark specks; no brighter than stone (GL756).
                { "granite", (new Color(0.48f, 0.43f, 0.41f), new Color(0.55f, 0.54f, 0.52f), new Color(0.33f, 0.31f, 0.31f), Wear.Grains) },
                // Claimed worksites (prototype, backlog 2026-11-24 item 8): a stump's twine bands, a boulder's cracks and its lighter
                // worked top. Added last, so no seed moves.
                // Backlog 2026-11-24b items 6 and 13: bark with thin loops of twine; stone with hairline cracks, not a dark band (after the
                // quest's boulder sketch); and a worked top only gently lighter than stone.
                { "stump twine", (new Color(0.4f, 0.31f, 0.22f), new Color(0.52f, 0.42f, 0.31f), null, Wear.Rope) },
                { "boulder crack", (StoneBase, StoneMix, null, Wear.Hairline) },
                { "worked stone", (new Color(0.5f, 0.5f, 0.52f), new Color(0.65f, 0.65f, 0.67f), null, Wear.Whole) },
                // Yew (GL902): olive bark ("a yellow, greenish, brownish color"), dense dark-green needles, and olive boards.
                // Added last, so no seed moves.
                { "yew wood", (new Color(0.4f, 0.37f, 0.18f), new Color(0.53f, 0.5f, 0.27f), null, Wear.Bark) },
                { "yew needles", (new Color(0.05f, 0.16f, 0.07f), new Color(0.11f, 0.24f, 0.11f), null, Wear.Leaves) },
                { "yew boards", (new Color(0.58f, 0.54f, 0.28f), new Color(0.66f, 0.62f, 0.35f), null, Wear.Planks) },
                // Flint (GL906): "a bluish gray color with waxy luster", dark blue-grey with smooth paler patches; its sheen is the
                // material's shine. Added last, so no seed moves.
                { "flint", (new Color(0.3f, 0.34f, 0.4f), new Color(0.44f, 0.48f, 0.55f), null, Wear.Whole) },
                // Pulverized ores (GL984): fine powder like sand (no pebbles), the stone's grey tinted by its ore and flecked
                // with it. Added last, so no seed moves.
                { "pulverized cassiterite", (new Color(0.42f, 0.39f, 0.37f), new Color(0.52f, 0.5f, 0.48f), new Color(0.22f, 0.15f, 0.1f), Wear.Whole) },
                { "pulverized chalcopyrite", (new Color(0.5f, 0.45f, 0.36f), new Color(0.6f, 0.55f, 0.44f), ChalcopyriteFleck, Wear.Whole) },
                { "pulverized malachite", (new Color(0.42f, 0.5f, 0.4f), new Color(0.52f, 0.6f, 0.48f), MalachiteFleck, Wear.Whole) },
                { "pulverized magnetite", (new Color(0.3f, 0.3f, 0.32f), new Color(0.42f, 0.42f, 0.45f), MagnetiteFleck, Wear.Whole) },
                { "pulverized hematite", (new Color(0.5f, 0.38f, 0.36f), new Color(0.6f, 0.47f, 0.44f), HematiteFleck, Wear.Whole) },
                { "pulverized silver ore", (new Color(0.52f, 0.52f, 0.54f), new Color(0.64f, 0.64f, 0.67f), new Color(0.86f, 0.87f, 0.9f), Wear.Whole) },
                { "pulverized gold ore", (new Color(0.52f, 0.48f, 0.4f), new Color(0.62f, 0.58f, 0.48f), new Color(0.95f, 0.75f, 0.2f), Wear.Whole) },
            };

        [MenuItem("Clube/Materials/Build texture array")]
        public static void BuildTextureArrays()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(MaterialRegistry)))
            {
                var registry = AssetDatabase.LoadAssetAtPath<MaterialRegistry>(AssetDatabase.GUIDToAssetPath(guid));
                BuildTextureArray(registry);
            }
        }

        /// <summary>Packs the registry's albedos into its texture array asset, next to the registry.</summary>
        public static void BuildTextureArray(MaterialRegistry registry)
        {
            int size = 0;
            int layers = 0;
            foreach (VoxelMaterial material in registry.Materials)
            {
                if (material == null)
                {
                    continue;
                }
                layers = Mathf.Max(layers, material.Id + 1);
                if (material.Albedo != null)
                {
                    size = Mathf.Max(size, material.Albedo.width);
                }
            }
            if (layers == 0)
            {
                UnityEngine.Debug.LogWarning($"{registry.name} has no materials; no texture array built.", registry);
                return;
            }
            size = size > 0 ? size : PlaceholderSize;

            var array = new Texture2DArray(size, size, layers, TextureFormat.RGBA32, true)
            {
                name = registry.name + " Textures",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4,
            };
            for (int layer = 0; layer < layers; layer++)
            {
                VoxelMaterial material = registry.Get((byte)layer);
                array.SetPixels(LayerPixels(material, size), layer, 0);
            }
            array.Apply(updateMipmaps: true, makeNoLongerReadable: false);

            string path = Path.ChangeExtension(AssetDatabase.GetAssetPath(registry), null) + " Textures.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2DArray>(path);
            if (existing != null)
            {
                // Keeps the asset's GUID, so materials that point at it stay connected.
                EditorUtility.CopySerialized(array, existing);
                Object.DestroyImmediate(array);
                array = existing;
            }
            else
            {
                AssetDatabase.CreateAsset(array, path);
            }

            Undo.RecordObject(registry, "Build texture array");
            registry.Textures = array;
            EditorUtility.SetDirty(registry);
            AssetDatabase.SaveAssets();
            UnityEngine.Debug.Log($"Built {path}: {layers} layers of {size}×{size}.", registry);
        }

        // A material's albedo scaled to the array size, or its debug colour where there's no texture.
        private static Color[] LayerPixels(VoxelMaterial material, int size)
        {
            var pixels = new Color[size * size];
            Texture2D albedo = material != null ? material.Albedo : null;
            if (albedo == null || !albedo.isReadable)
            {
                if (albedo != null)
                {
                    UnityEngine.Debug.LogWarning($"'{albedo.name}' isn't readable; enable Read/Write in its import settings.", albedo);
                }
                Color fill = material != null ? material.DebugColor : Color.magenta;
                for (int i = 0; i < pixels.Length; i++)
                {
                    pixels[i] = fill;
                }
                return pixels;
            }

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    pixels[y * size + x] = albedo.GetPixelBilinear((x + 0.5f) / size, (y + 0.5f) / size);
                }
            }
            return pixels;
        }

        [MenuItem("Clube/Materials/Generate placeholder textures")]
        public static void GeneratePlaceholders()
        {
            Directory.CreateDirectory(PlaceholderFolder);
            int seed = 1;
            foreach (KeyValuePair<string, (Color Base, Color Mix, Color? Fleck, Wear Wear)> entry in Placeholders)
            {
                string path = $"{PlaceholderFolder}/{entry.Key}.png";
                WritePlaceholder(entry.Key, entry.Value, seed++);
            }
            UnityEngine.Debug.Log($"Wrote {Placeholders.Count} placeholder textures to {PlaceholderFolder}.");
        }

        /// <summary>Writes only the gold texture again (GL251), with its glints; rebuild the texture array after.</summary>
        [MenuItem("Clube/Materials/Regenerate gold texture")]
        public static void RegenerateGold()
        {
            Directory.CreateDirectory(PlaceholderFolder);
            int seed = 1;
            foreach (KeyValuePair<string, (Color Base, Color Mix, Color? Fleck, Wear Wear)> entry in Placeholders)
            {
                if (entry.Key == "gold")
                {
                    WritePlaceholder(entry.Key, entry.Value, seed);
                    return;
                }
                seed++;
            }
        }

        /// <summary>
        /// Writes chalcopyrite's three stages and its crushed-ore icon again in its current colour (GL346), and rebuilds the
        /// texture array; nothing else changes.
        /// </summary>
        [MenuItem("Clube/Materials/Regenerate chalcopyrite textures")]
        public static void RegenerateChalcopyrite()
        {
            Regenerate("chalcopyrite");
            Regenerate("cracked chalcopyrite");
            Regenerate("loose chalcopyrite");
            ItemIconTools.WriteCrushedChalcopyrite();
            BuildTextureArrays();
        }

        /// <summary>
        /// Writes the canyon stones' textures again in their current colours (GL755, GL756) and rebuilds the texture array;
        /// nothing else changes. Bake the item icons after, so they show the new look.
        /// </summary>
        [MenuItem("Clube/Materials/Regenerate canyon stone textures")]
        public static void RegenerateCanyonStones()
        {
            Regenerate("limestone");
            Regenerate("sandstone");
            Regenerate("granite");
            BuildTextureArrays();
        }

        /// <summary>Writes one material's placeholder again, with the seed its place in the list gives it; rebuild the texture array after.</summary>
        public static void Regenerate(string key)
        {
            Directory.CreateDirectory(PlaceholderFolder);
            int seed = 1;
            foreach (KeyValuePair<string, (Color Base, Color Mix, Color? Fleck, Wear Wear)> entry in Placeholders)
            {
                if (entry.Key == key)
                {
                    WritePlaceholder(entry.Key, entry.Value, seed);
                    return;
                }
                seed++;
            }
        }

        private static void WritePlaceholder(string key, (Color Base, Color Mix, Color? Fleck, Wear Wear) entry, int seed)
        {
            string path = $"{PlaceholderFolder}/{key}.png";
            // Malachite's specks are bigger (GL354), so its picture reads apart from plain stone.
            float fleckScale = key.EndsWith("malachite") ? MalachiteFleckScale : 1f;
            // Magnetite's ore is crystals, not round specks (GL627).
            bool crystals = key == "magnetite" && entry.Fleck.HasValue;
            Texture2D texture = Paint(entry.Base, entry.Mix, crystals ? null : entry.Fleck, entry.Wear, seed, fleckScale);
            if (crystals)
            {
                AddCrystals(texture, entry.Fleck.Value, MagnetiteFacet, seed * 7919);
            }
            if (key == "gold" && entry.Fleck.HasValue)
            {
                // Gold shines (GL251), so it reads apart from chalcopyrite's duller brass.
                AddShine(texture, entry.Fleck.Value, seed * 7919);
            }
            File.WriteAllBytes(path, texture.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.isReadable = true;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        /// <summary>
        /// Writes magnetite's texture and its crushed-ore icon again in their current look (GL627), and rebuilds the texture
        /// array; nothing else changes.
        /// </summary>
        [MenuItem("Clube/Materials/Regenerate magnetite textures")]
        public static void RegenerateMagnetite()
        {
            Regenerate("magnetite");
            ItemIconTools.WriteCrushedMagnetite();
            BuildTextureArrays();
        }

        // Cubic crystals seen end on (GL678): small black squares with a lit upper left edge, apart from cassiterite's round specks by their shape
        // Wraps so it tiles.
        private static void AddCrystals(Texture2D texture, Color dark, Color facet, int seed)
        {
            var random = new System.Random(seed);
            int size = texture.width;
            Color[] pixels = texture.GetPixels();
            int crystals = size * size / 160;
            for (int i = 0; i < crystals; i++)
            {
                int cx = random.Next(size);
                int cy = random.Next(size);
                int reach = 2 + random.Next(3);
                float shade = 0.85f + 0.3f * (float)random.NextDouble();
                for (int dy = -reach; dy <= reach; dy++)
                {
                    for (int dx = -reach; dx <= reach; dx++)
                    {
                        // Lit from the upper left.
                        bool lit = dy == -reach || dx == -reach; // the upper and left edges catch the light
                        Color colour = lit ? Color.Lerp(dark, facet, 0.9f) : dark;
                        colour *= shade;
                        colour.a = 1f;
                        pixels[((cy + dy + size) % size) * size + (cx + dx + size) % size] = colour;
                    }
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
        }

        // Polished-looking flecks (GL251): each fleck pixel brighter and warmer, lit from the upper left, and on some of
        // them a small four-pointed glint of near-white gold.
        private static void AddShine(Texture2D texture, Color fleck, int seed)
        {
            var random = new System.Random(seed);
            int size = texture.width;
            Color[] pixels = texture.GetPixels();
            var bright = new Color(1f, 0.92f, 0.55f);
            var glint = new Color(1f, 0.98f, 0.85f);
            var flecks = new List<int>();
            for (int i = 0; i < pixels.Length; i++)
            {
                Color p = pixels[i];
                // Fleck pixels are the saturated yellow ones; the stone round them is grey.
                if (p.r - p.b > 0.35f && p.g - p.b > 0.25f)
                {
                    flecks.Add(i);
                    int x = i % size, y = i / size;
                    float light = 0.5f + 0.5f * Mathf.Sin((x - y) * 0.9f);
                    pixels[i] = Color.Lerp(p, bright, 0.35f + 0.35f * light);
                }
            }
            int glints = Mathf.Max(4, flecks.Count / 40);
            for (int g = 0; g < glints && flecks.Count > 0; g++)
            {
                int at = flecks[random.Next(flecks.Count)];
                int cx = at % size, cy = at / size;
                int arm = 1 + random.Next(3);
                for (int d = -arm; d <= arm; d++)
                {
                    float fade = 1f - Mathf.Abs(d) / (arm + 1f);
                    Blend(pixels, size, cx + d, cy, glint, fade);
                    Blend(pixels, size, cx, cy + d, glint, fade);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
        }

        private static void Blend(Color[] pixels, int size, int x, int y, Color colour, float amount)
        {
            int i = ((y + size) % size) * size + (x + size) % size;
            pixels[i] = Color.Lerp(pixels[i], colour, amount);
        }

        private static Texture2D Paint(Color baseColor, Color mix, Color? fleck, Wear wear, int seed, float fleckScale = 1f)
        {
            // Broken stages show per voxel, so they get the finer texture.
            int size = wear == Wear.Whole || wear == Wear.Bark ? PlaceholderSize : DetailSize;
            float scale = size / (float)PlaceholderSize;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var random = new System.Random(seed);
            var noise = new TileableNoise(random, size);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float n = noise.Sample(x, y);
                    Color color = Color.Lerp(baseColor, mix, n);
                    // A little per-pixel grain so it doesn't look airbrushed.
                    color *= 0.92f + 0.16f * (float)random.NextDouble();
                    texture.SetPixel(x, y, color);
                }
            }

            if (fleck.HasValue && wear != Wear.Grains)
            {
                // Small clusters of ore in the stone.
                int clusters = size * size / 300;
                for (int i = 0; i < clusters; i++)
                {
                    int cx = random.Next(size);
                    int cy = random.Next(size);
                    int radius = Mathf.Max(1, Mathf.RoundToInt((1 + random.Next(3)) * Mathf.Sqrt(scale) * fleckScale));
                    for (int dy = -radius; dy <= radius; dy++)
                    {
                        for (int dx = -radius; dx <= radius; dx++)
                        {
                            if (dx * dx + dy * dy <= radius * radius)
                            {
                                int px = (cx + dx + size) % size;
                                int py = (cy + dy + size) % size;
                                texture.SetPixel(px, py, fleck.Value * (0.85f + 0.3f * (float)random.NextDouble()));
                            }
                        }
                    }
                }
            }

            if (wear == Wear.Cracked)
            {
                PaintCracks(texture, random);
            }
            else if (wear == Wear.Loose)
            {
                PaintRubble(texture, random);
            }
            else if (wear == Wear.Bark)
            {
                PaintBark(texture, random);
            }
            else if (wear == Wear.Leaves)
            {
                PaintLeaves(texture, random, mix);
            }
            else if (wear == Wear.Bricks)
            {
                PaintBricks(texture, random);
            }
            else if (wear == Wear.Planks)
            {
                PaintPlanks(texture, random);
            }
            else if (wear == Wear.Cobbles)
            {
                PaintCobbles(texture, random);
            }
            else if (wear == Wear.Grains)
            {
                PaintGrains(texture, random, baseColor, mix, fleck ?? baseColor);
            }
            else if (wear == Wear.Hairline)
            {
                PaintHairlines(texture, random);
            }
            else if (wear == Wear.Rope)
            {
                PaintRope(texture, random);
            }
            texture.Apply();
            return texture;
        }

        // Shares of a coarse-grained rock's grains: the rest are its first mineral.
        private const float SecondMineralShare = 0.3f;
        private const float ThirdMineralShare = 0.11f;

        // Coarse crystalline rock (GL755): wrapped Voronoi cells about 4 cm across, so their straight sides interlock, each one
        // mineral in its own shade, a little darker where grains meet. The dark mineral's grains are smaller. The
        // noise already painted stays as a faint mottling. Wraps so it tiles.
        private static void PaintGrains(Texture2D texture, System.Random random, Color first, Color second, Color third)
        {
            int size = texture.width;
            int across = Mathf.Max(4, size / 11);
            float cell = size / (float)across;
            var centres = new Vector2[across * across];
            var colours = new Color[centres.Length];
            var reach = new float[centres.Length];
            for (int i = 0; i < centres.Length; i++)
            {
                centres[i] = new Vector2(
                    (i % across + 0.1f + 0.8f * (float)random.NextDouble()) * cell,
                    (i / across + 0.1f + 0.8f * (float)random.NextDouble()) * cell);
                double pick = random.NextDouble();
                bool dark = pick < ThirdMineralShare;
                Color mineral = dark ? third : pick < ThirdMineralShare + SecondMineralShare ? second : first;
                colours[i] = mineral * (0.94f + 0.12f * (float)random.NextDouble());
                reach[i] = dark ? 1.4f : 1f;
            }

            float mean = Mathf.Max(0.01f, (first.grayscale + second.grayscale) * 0.5f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    var p = new Vector2(x, y);
                    float nearest = float.MaxValue;
                    float next = float.MaxValue;
                    int grain = 0;
                    int cx = (int)(x / cell);
                    int cy = (int)(y / cell);
                    for (int oy = -2; oy <= 2; oy++)
                    {
                        for (int ox = -2; ox <= 2; ox++)
                        {
                            int i = ((cy + oy + across) % across) * across + (cx + ox + across) % across;
                            float distance = WrappedDistance(p, centres[i], size) * reach[i];
                            if (distance < nearest)
                            {
                                next = nearest;
                                nearest = distance;
                                grain = i;
                            }
                            else if (distance < next)
                            {
                                next = distance;
                            }
                        }
                    }
                    float mottling = Mathf.Clamp(texture.GetPixel(x, y).grayscale / mean, 0.9f, 1.1f);
                    float seam = Mathf.Lerp(0.88f, 1f, Mathf.Clamp01((next - nearest) / 2.5f));
                    Color color = colours[grain] * mottling * seam;
                    color.a = 1f;
                    texture.SetPixel(x, y, color);
                }
            }
        }

        // Angular fractures to suit the low-poly terrain: from impact points about 40 cm
        // apart, rays of straight segments that kink and sometimes fork, each a dark groove
        // with a light bevel along one side. Sized so every 25 cm voxel shows some (a voxel
        // covers 64 pixels of a 512-pixel tile at 4 voxels per metre). Wraps so it tiles.
        private static void PaintCracks(Texture2D texture, System.Random random)
        {
            int size = texture.width;
            float scale = size / (float)PlaceholderSize;
            Color[] original = texture.GetPixels();
            // Impact points on a jittered grid, so cracks cover the tile evenly.
            int across = Mathf.Max(1, Mathf.RoundToInt(1.2f * scale));
            float cell = size / (float)across;
            for (int i = 0; i < across * across; i++)
            {
                var start = new Vector2(
                    (i % across + 0.15f + 0.7f * (float)random.NextDouble()) * cell,
                    (i / across + 0.15f + 0.7f * (float)random.NextDouble()) * cell);
                int rays = 3 + random.Next(2);
                float firstAngle = (float)(random.NextDouble() * Mathf.PI * 2.0);
                for (int ray = 0; ray < rays; ray++)
                {
                    float angle = firstAngle + ray * Mathf.PI * 2f / rays + (float)(random.NextDouble() - 0.5) * 0.6f;
                    PaintFracture(texture, original, random, start, angle, 3 + random.Next(2), 1.4f + scale * 0.5f, scale);
                }
            }
        }

        // A claimed boulder's crack (backlog 2026-11-24b item 6): thin, faint hairline cracks wandering down the tile, like the
        // ink lines on the quest's boulder sketch, some forking. The terrain repeats a texture every 2 m, so a crack sample
        // (0.25 m) shows an eighth of the tile: the cracks are about that far apart, so every crack sample shows one. Only a
        // little darker than the stone round them, with a faint light edge, so they read as slight cracks, not dark bands.
        private static void PaintHairlines(Texture2D texture, System.Random random)
        {
            int size = texture.width;
            float scale = size / (float)PlaceholderSize;
            Color[] original = texture.GetPixels();
            const int cracks = 8;
            for (int crack = 0; crack < cracks; crack++)
            {
                var from = new Vector2((crack + 0.25f + 0.5f * (float)random.NextDouble()) * size / cracks, size * (float)random.NextDouble());
                float angle = -Mathf.PI * 0.5f + ((float)random.NextDouble() - 0.5f) * 0.5f;
                float width = 0.45f * scale;
                const int segments = 10;
                for (int segment = 0; segment < segments; segment++)
                {
                    angle = Mathf.Clamp(angle + ((float)random.NextDouble() - 0.5f) * 0.7f, -Mathf.PI * 0.75f, -Mathf.PI * 0.25f);
                    Vector2 to = from + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * size * 0.1f;
                    PaintGroove(texture, original, from, to, width, 0.5f, 1.12f);
                    if (random.NextDouble() < 0.12)
                    {
                        // A fork: a short branch off to one side.
                        float side = angle + (random.NextDouble() < 0.5 ? -0.7f : 0.7f);
                        Vector2 next = from + new Vector2(Mathf.Cos(side), Mathf.Sin(side)) * size * 0.06f;
                        PaintGroove(texture, original, from, next, width * 0.8f, 0.6f, 1.1f);
                    }
                    from = to;
                }
            }
        }

        // Twine round a stump (backlog 2026-11-24b item 13): bark, with thin loops of twine running round (texture rows are
        // world heights on the terrain's sides), a little apart so a row of twine samples shows a couple of loops on bark.
        private static void PaintRope(Texture2D texture, System.Random random)
        {
            PaintBark(texture, random);
            int size = texture.width;
            Color[] pixels = texture.GetPixels();
            // Loops every 0.19 m of the 2 m tile, each about 7 cm thick, with strands slanting across them.
            int period = size / 10;
            int thick = Mathf.Max(4, size / 28);
            for (int y = 0; y < size; y++)
            {
                int within = y % period;
                if (within >= thick)
                {
                    continue;
                }
                // Round over the loop: shaded at its top and bottom edges.
                float round = Mathf.Sin((within + 0.5f) / thick * Mathf.PI);
                for (int x = 0; x < size; x++)
                {
                    float strand = ((x + within * 2f) / (thick * 1.5f)) % 1f;
                    float shade = (0.6f + 0.4f * round) * (0.82f + 0.18f * Mathf.Sin(strand * Mathf.PI));
                    Color colour = TwineColour * shade;
                    colour.a = 1f;
                    pixels[y * size + x] = colour;
                }
            }
            texture.SetPixels(pixels);
        }

        private static readonly Color TwineColour = new Color(0.9f, 0.82f, 0.6f);

        // One fracture: straight segments, kinking up to ±0.5 rad, thinning as it goes.
        private static void PaintFracture(
            Texture2D texture, Color[] original, System.Random random, Vector2 from, float angle, int segments, float width, float scale)
        {
            for (int segment = 0; segment < segments && width > 0.6f; segment++)
            {
                angle += (float)(random.NextDouble() - 0.5);
                float length = (9f + random.Next(9)) * scale * 0.5f;
                Vector2 to = from + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * length;
                PaintGroove(texture, original, from, to, width);
                if (random.NextDouble() < 0.12)
                {
                    float side = random.NextDouble() < 0.5 ? -1f : 1f;
                    PaintFracture(texture, original, random, to, angle + side * (0.6f + (float)random.NextDouble() * 0.5f), 2, width * 0.6f, scale);
                }
                from = to;
                width *= 0.85f;
            }
        }

        // A light bevel offset by a pixel, then the dark groove over it.
        private static void PaintGroove(Texture2D texture, Color[] original, Vector2 from, Vector2 to, float width, float dark = 0.18f, float light = 1.35f)
        {
            int steps = Mathf.CeilToInt(Vector2.Distance(from, to) * 2f);
            for (int pass = 0; pass < 2; pass++)
            {
                Vector2 offset = pass == 0 ? new Vector2(1f, -1f) : Vector2.zero;
                float factor = pass == 0 ? light : dark;
                float radius = pass == 0 ? width * 0.6f : width * 0.5f;
                for (int step = 0; step <= steps; step++)
                {
                    Vector2 point = Vector2.Lerp(from, to, (float)step / steps) + offset;
                    int r = Mathf.CeilToInt(radius);
                    for (int dy = -r; dy <= r; dy++)
                    {
                        for (int dx = -r; dx <= r; dx++)
                        {
                            if (dx * dx + dy * dy <= radius * radius + 0.25f)
                            {
                                SetShade(texture, original, Mathf.RoundToInt(point.x) + dx, Mathf.RoundToInt(point.y) + dy, factor);
                            }
                        }
                    }
                }
            }
        }

        // Shades from the original pixel, so overlapping stamps don't stack into black or white.
        private static void SetShade(Texture2D texture, Color[] original, int x, int y, float factor)
        {
            int size = texture.width;
            x = ((x % size) + size) % size;
            y = ((y % size) + size) % size;
            Color color = original[y * size + x] * factor;
            color.a = 1f;
            texture.SetPixel(x, y, color);
        }

        // Pebbles about 12 cm across: wrapped Voronoi cells, each its own shade, with dark
        // gaps between them, so a 25 cm voxel shows a few stones.
        private static void PaintRubble(Texture2D texture, System.Random random)
        {
            int size = texture.width;
            float scale = size / (float)PlaceholderSize;
            int pebbles = Mathf.RoundToInt(14f * scale * scale);
            float gap = 1.2f + scale;
            // Centres kept apart: two nearly on top of each other smear a dark band between them.
            float spacing = size / Mathf.Sqrt(pebbles);
            var placed = new List<Vector2>();
            for (int attempt = 0; attempt < pebbles * 30 && placed.Count < pebbles; attempt++)
            {
                var candidate = new Vector2(random.Next(size), random.Next(size));
                bool clear = true;
                foreach (Vector2 other in placed)
                {
                    if (WrappedDistance(candidate, other, size) < spacing * 0.6f)
                    {
                        clear = false;
                        break;
                    }
                }
                if (clear)
                {
                    placed.Add(candidate);
                }
            }
            pebbles = placed.Count;
            Vector2[] centres = placed.ToArray();
            var shades = new float[pebbles];
            for (int i = 0; i < pebbles; i++)
            {
                shades[i] = 0.75f + 0.4f * (float)random.NextDouble();
            }

            // Pebbles by coarse grid cell, so each pixel only checks the ones nearby.
            int cells = Mathf.Max(1, Mathf.RoundToInt(Mathf.Sqrt(pebbles) / 2f));
            float cellSize = size / (float)cells;
            var grid = new List<int>[cells, cells];
            for (int i = 0; i < pebbles; i++)
            {
                int gx = Mathf.Min(cells - 1, (int)(centres[i].x / cellSize));
                int gy = Mathf.Min(cells - 1, (int)(centres[i].y / cellSize));
                (grid[gx, gy] ??= new List<int>()).Add(i);
            }

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nearest = float.MaxValue;
                    float second = float.MaxValue;
                    int cell = 0;
                    int cx = (int)(x / cellSize);
                    int cy = (int)(y / cellSize);
                    for (int oy = -1; oy <= 1; oy++)
                    {
                        for (int ox = -1; ox <= 1; ox++)
                        {
                            List<int> nearby = grid[((cx + ox) % cells + cells) % cells, ((cy + oy) % cells + cells) % cells];
                            if (nearby == null)
                            {
                                continue;
                            }
                            foreach (int i in nearby)
                            {
                                float distance = WrappedDistance(new Vector2(x, y), centres[i], size);
                                if (distance < nearest)
                                {
                                    second = nearest;
                                    nearest = distance;
                                    cell = i;
                                }
                                else if (distance < second)
                                {
                                    second = distance;
                                }
                            }
                        }
                    }
                    float edge = Mathf.Clamp01((second - nearest) / gap);
                    Color color = texture.GetPixel(x, y) * shades[cell] * Mathf.Lerp(0.25f, 1f, edge);
                    color.a = 1f;
                    texture.SetPixel(x, y, color);
                }
            }
        }

        // Loose cobbled stones (GL97): dropped stone and the stone furnace. Rounded stones of a few sizes and
        // tints, each lit from the upper left like a dome and darkening into the soil packed between them.
        // Built on the same spaced centres as the rubble, but fewer and bigger. Wraps so it tiles.
        private static void PaintCobbles(Texture2D texture, System.Random random)
        {
            int size = texture.width;
            float scale = size / (float)PlaceholderSize;
            int wanted = Mathf.RoundToInt(5f * scale * scale);
            float spacing = size / Mathf.Sqrt(wanted);
            var placed = new List<Vector2>();
            for (int attempt = 0; attempt < wanted * 40 && placed.Count < wanted; attempt++)
            {
                var candidate = new Vector2(random.Next(size), random.Next(size));
                bool clear = true;
                foreach (Vector2 other in placed)
                {
                    if (WrappedDistance(candidate, other, size) < spacing * 0.7f)
                    {
                        clear = false;
                        break;
                    }
                }
                if (clear)
                {
                    placed.Add(candidate);
                }
            }
            int stones = placed.Count;
            Vector2[] centres = placed.ToArray();
            var tints = new Color[stones];
            for (int i = 0; i < stones; i++)
            {
                float shade = 0.8f + 0.35f * (float)random.NextDouble();
                float warm = ((float)random.NextDouble() - 0.5f) * 0.12f;
                tints[i] = new Color(shade + warm, shade, shade - warm);
            }

            // Light grout and gently shaded edges (GL410): with near-black joints the cobbles stood out from every other material.
            var soil = new Color(0.47f, 0.44f, 0.39f);
            float gap = 1.1f * scale;
            float bevel = spacing * 0.32f;
            Vector2 light = new Vector2(-0.6f, 0.8f).normalized;
            int cells = Mathf.Max(1, Mathf.RoundToInt(Mathf.Sqrt(stones) / 2f));
            float cellSize = size / (float)cells;
            var grid = new List<int>[cells, cells];
            for (int i = 0; i < stones; i++)
            {
                int gx = Mathf.Min(cells - 1, (int)(centres[i].x / cellSize));
                int gy = Mathf.Min(cells - 1, (int)(centres[i].y / cellSize));
                (grid[gx, gy] ??= new List<int>()).Add(i);
            }

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    var p = new Vector2(x, y);
                    float nearest = float.MaxValue;
                    float second = float.MaxValue;
                    int stone = 0;
                    int cx = (int)(x / cellSize);
                    int cy = (int)(y / cellSize);
                    for (int oy = -1; oy <= 1; oy++)
                    {
                        for (int ox = -1; ox <= 1; ox++)
                        {
                            List<int> nearby = grid[((cx + ox) % cells + cells) % cells, ((cy + oy) % cells + cells) % cells];
                            if (nearby == null)
                            {
                                continue;
                            }
                            foreach (int i in nearby)
                            {
                                float distance = WrappedDistance(p, centres[i], size);
                                if (distance < nearest)
                                {
                                    second = nearest;
                                    nearest = distance;
                                    stone = i;
                                }
                                else if (distance < second)
                                {
                                    second = distance;
                                }
                            }
                        }
                    }

                    // Distance in from the stone's edge (half the gap to the next centre), as a rounded height.
                    float inside = (second - nearest) * 0.5f - gap;
                    Color ground = texture.GetPixel(x, y);
                    Color color;
                    if (inside <= 0f)
                    {
                        color = soil * (0.85f + 0.3f * (float)random.NextDouble());
                    }
                    else
                    {
                        float t = Mathf.Clamp01(inside / bevel);
                        float height = Mathf.Sqrt(1f - (1f - t) * (1f - t));
                        Vector2 away = Wrapped(p - centres[stone], size);
                        float facing = away.sqrMagnitude > 1e-4f ? Vector2.Dot(away.normalized, light) : 0f;
                        float lit = Mathf.Lerp(0.74f, 1.05f, height) + facing * 0.16f * (1f - t);
                        color = ground * tints[stone] * lit;
                    }
                    color.a = 1f;
                    texture.SetPixel(x, y, color);
                }
            }
        }

        // The shortest offset between two points on a tile that wraps.
        private static Vector2 Wrapped(Vector2 offset, int size)
        {
            offset.x -= Mathf.Round(offset.x / size) * size;
            offset.y -= Mathf.Round(offset.y / size) * size;
            return offset;
        }

        // Bark: dark grooves running up the tile, wandering a little side to side and breaking
        // off now and then, between lighter ridges. Wraps so it tiles.
        private static void PaintBark(Texture2D texture, System.Random random)
        {
            int size = texture.width;
            Color[] original = texture.GetPixels();
            int grooves = 9 + random.Next(4);
            for (int g = 0; g < grooves; g++)
            {
                float x = (g + (float)random.NextDouble() * 0.6f) * size / grooves;
                float width = 1f + (float)random.NextDouble() * 1.5f;
                float drift = 0f;
                for (int y = 0; y < size; y++)
                {
                    drift = Mathf.Clamp(drift + ((float)random.NextDouble() - 0.5f) * 0.6f, -1f, 1f);
                    x += drift * 0.35f;
                    if (random.NextDouble() < 0.015)
                    {
                        // A break in the groove: skip a few pixels.
                        y += 2 + random.Next(4);
                        continue;
                    }
                    int r = Mathf.CeilToInt(width);
                    for (int dx = -r - 1; dx <= r + 1; dx++)
                    {
                        float distance = Mathf.Abs(dx);
                        float factor = distance <= width ? 0.45f : distance <= width + 1.2f ? 1.2f : 1f;
                        SetShade(texture, original, Mathf.RoundToInt(x) + dx, y, factor);
                    }
                }
            }
        }

        // Bricks (GL34): four bricks across and eight courses per tile, every other course offset by half a brick,
        // each brick a little lighter or darker, in pale mortar joints. Tiles, like the rest.
        private static void PaintBricks(Texture2D texture, System.Random random)
        {
            int size = texture.width;
            int brickWidth = size / 4;
            int brickHeight = size / 8;
            int joint = Mathf.Max(1, size / 64);
            var mortar = new Color(0.72f, 0.69f, 0.64f);
            var shades = new float[4 * 8];
            for (int i = 0; i < shades.Length; i++)
            {
                shades[i] = 0.85f + 0.3f * (float)random.NextDouble();
            }
            for (int y = 0; y < size; y++)
            {
                int course = y / brickHeight;
                int offset = course % 2 == 0 ? 0 : brickWidth / 2;
                for (int x = 0; x < size; x++)
                {
                    int along = (x + offset) % size;
                    if (y % brickHeight < joint || along % brickWidth < joint)
                    {
                        texture.SetPixel(x, y, mortar * (0.92f + 0.12f * (float)random.NextDouble()));
                        continue;
                    }
                    float shade = shades[(course % 8) * 4 + along / brickWidth];
                    texture.SetPixel(x, y, texture.GetPixel(x, y) * shade);
                }
            }
        }

        // Planks (GL411): boards a voxel wide running along the tile (the detail tile spans 8 voxels), each its own shade,
        // with fine grain lines along it, a thin darker seam between boards (not black: GL410), and butt joints staggered
        // from board to board. Wraps so it tiles.
        private static void PaintPlanks(Texture2D texture, System.Random random)
        {
            int size = texture.width;
            int boards = 8;
            int boardHeight = size / boards;
            int seam = Mathf.Max(1, size / 256);
            var shades = new float[boards];
            var joints = new int[boards];
            var grainPhase = new float[boards];
            for (int i = 0; i < boards; i++)
            {
                shades[i] = 0.88f + 0.22f * (float)random.NextDouble();
                joints[i] = random.Next(size);
                grainPhase[i] = (float)random.NextDouble() * 10f;
            }
            Color[] original = texture.GetPixels();
            for (int y = 0; y < size; y++)
            {
                int board = y / boardHeight;
                int within = y % boardHeight;
                for (int x = 0; x < size; x++)
                {
                    Color ground = original[x + y * size];
                    if (within < seam)
                    {
                        texture.SetPixel(x, y, ground * 0.62f);
                        continue;
                    }
                    // A butt joint across the board, and a second half a tile on.
                    int along = (x - joints[board] + size) % (size / 2);
                    if (along < seam)
                    {
                        texture.SetPixel(x, y, ground * 0.7f);
                        continue;
                    }
                    // Grain: thin lines along the board that wander a little.
                    float v = within / (float)boardHeight;
                    float grain = Mathf.Sin((v * 9f + Mathf.Sin(x * 0.045f + grainPhase[board]) * 0.6f) * Mathf.PI * 2f);
                    float shade = shades[board] * (0.95f + 0.05f * grain);
                    // A soft bevel: the board's edges a touch darker than its middle.
                    float edge = Mathf.Min(within - seam, boardHeight - within) / (float)boardHeight;
                    shade *= Mathf.Lerp(0.9f, 1f, Mathf.Clamp01(edge * 6f));
                    texture.SetPixel(x, y, ground * shade);
                }
            }
        }

        // Leaves: overlapping small leaf ovals at every angle, each its own green, darker where
        // they lie deeper, over a dark green base.
        private static void PaintLeaves(Texture2D texture, System.Random random, Color light)
        {
            int size = texture.width;
            float scale = size / (float)PlaceholderSize;
            int leaves = Mathf.RoundToInt(260f * scale * scale);
            for (int i = 0; i < leaves; i++)
            {
                var centre = new Vector2(random.Next(size), random.Next(size));
                float length = (4f + (float)random.NextDouble() * 3f) * scale;
                float width = length * (0.4f + (float)random.NextDouble() * 0.15f);
                float angle = (float)(random.NextDouble() * Mathf.PI);
                var along = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                var across = new Vector2(-along.y, along.x);
                // Later leaves lie on top, so they're lighter.
                float depth = (float)i / leaves;
                Color colour = Color.Lerp(texture.GetPixel((int)centre.x, (int)centre.y), light, 0.3f + 0.6f * depth)
                               * (0.85f + 0.25f * (float)random.NextDouble());
                colour.a = 1f;
                int r = Mathf.CeilToInt(length);
                for (int dy = -r; dy <= r; dy++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        var offset = new Vector2(dx, dy);
                        float u = Vector2.Dot(offset, along) / length;
                        float v = Vector2.Dot(offset, across) / width;
                        if (u * u + v * v > 1f)
                        {
                            continue;
                        }
                        // A pale midrib down the middle of the leaf.
                        Color pixel = Mathf.Abs(v) < 0.12f ? colour * 1.15f : colour;
                        pixel.a = 1f;
                        texture.SetPixel(((int)centre.x + dx + size) % size, ((int)centre.y + dy + size) % size, pixel);
                    }
                }
            }
        }

        private static float WrappedDistance(Vector2 a, Vector2 b, int size)
        {
            float dx = Mathf.Abs(a.x - b.x);
            float dy = Mathf.Abs(a.y - b.y);
            dx = Mathf.Min(dx, size - dx);
            dy = Mathf.Min(dy, size - dy);
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>Value noise on lattices that divide the texture size, so it wraps without seams.</summary>
        private sealed class TileableNoise
        {
            private readonly float[][] lattices;
            private readonly int[] periods = { 4, 8, 16, 32 };
            private readonly int size;

            public TileableNoise(System.Random random, int size)
            {
                this.size = size;
                lattices = new float[periods.Length][];
                for (int octave = 0; octave < periods.Length; octave++)
                {
                    int period = periods[octave];
                    lattices[octave] = new float[period * period];
                    for (int i = 0; i < lattices[octave].Length; i++)
                    {
                        lattices[octave][i] = (float)random.NextDouble();
                    }
                }
            }

            public float Sample(int x, int y)
            {
                float total = 0f;
                float weight = 1f;
                float weights = 0f;
                for (int octave = 0; octave < periods.Length; octave++)
                {
                    int period = periods[octave];
                    float gx = (float)x / size * period;
                    float gy = (float)y / size * period;
                    total += Lattice(lattices[octave], period, gx, gy) * weight;
                    weights += weight;
                    weight *= 0.5f;
                }
                return total / weights;
            }

            private static float Lattice(float[] values, int period, float gx, float gy)
            {
                int x0 = Mathf.FloorToInt(gx);
                int y0 = Mathf.FloorToInt(gy);
                float tx = Mathf.SmoothStep(0f, 1f, gx - x0);
                float ty = Mathf.SmoothStep(0f, 1f, gy - y0);
                float Value(int lx, int ly) => values[(ly % period) * period + (lx % period)];
                float bottom = Mathf.Lerp(Value(x0, y0), Value(x0 + 1, y0), tx);
                float top = Mathf.Lerp(Value(x0, y0 + 1), Value(x0 + 1, y0 + 1), tx);
                return Mathf.Lerp(bottom, top, ty);
            }
        }
    }
}
