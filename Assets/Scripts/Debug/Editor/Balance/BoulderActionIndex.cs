using System.Collections.Generic;
using System.Linq;
using Clube.Core;
using Clube.Game;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Clube.Debug.Editor
{
    /// <summary>
    /// What is made on a boulder (GL939): the knapped hand axes and the crushed ores and stone, read from the
    /// <see cref="BoulderBashing"/> of the game's map scene, so the item table follows its serialized values. The scene is
    /// loaded as a preview scene, which leaves the scenes the user has open alone.
    /// </summary>
    public static class BoulderActionIndex
    {
        /// <summary>The scene whose player the values are read from: the game's map.</summary>
        public const string ScenePath = "Assets/Scenes/MapGen.unity";

        private const string Station = "Boulder";

        /// <summary>Every way a boulder makes an item, by the item made.</summary>
        public static List<(ItemDefinition Item, ItemWay Way)> Build(ItemTableSources sources)
        {
            Scene scene = EditorSceneManager.OpenPreviewScene(ScenePath);
            try
            {
                BoulderBashing bashing = scene.GetRootGameObjects()
                    .Select(root => root.GetComponentInChildren<BoulderBashing>(true))
                    .FirstOrDefault(found => found != null);
                if (bashing == null)
                {
                    throw new System.InvalidOperationException($"No {nameof(BoulderBashing)} in {ScenePath}.");
                }
                return Read(bashing, sources).ToList();
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static IEnumerable<(ItemDefinition, ItemWay)> Read(BoulderBashing bashing, ItemTableSources sources)
        {
            string knapped = $"{SkillType.Crafting} {CsvText.Number(bashing.HandAxeExperience)}";
            foreach (BoulderBashing.KnappedHandAxe axe in bashing.HandAxes)
            {
                // A stone's row has no durability of its own: its grade gives it (GL794).
                string durability = axe.Durability > 0f
                    ? CsvText.Number(axe.Durability)
                    : "by stone grade: " + string.Join(", ", bashing.HandAxeDurabilityByGrade
                        .Select((share, grade) => $"{ProspectReading.Name((Grade)grade)} {CsvText.Number(share)}"));
                yield return (axe.HandAxe, new ItemWay
                {
                    Inputs = $"1 {axe.Raw.DisplayName}",
                    InputsValue = Value(sources, axe.Raw),
                    OutputCount = "1",
                    Station = Station,
                    Work = "1 click",
                    Unlock = "none",
                    Experience = knapped,
                    StartingDurability = durability,
                });
            }

            (SkillType skill, int level) = bashing.CrushRequirement;
            // Experience is per item of ore crushed; the crushed stone comes with it and gives no more.
            var crush = new ItemWay
            {
                Station = Station,
                Work = $"{CsvText.Number(bashing.CrushSeconds)} s",
                Unlock = $"{skill} {level}",
                Experience = $"{SkillType.Prospecting} {CsvText.Number(bashing.CrushExperience)}",
            };
            List<BoulderBashing.Crush> rows = bashing.Crushes.Where(row => row.Raw != null && row.Crushed != null).ToList();
            string removed = CsvText.Number(Crushing.RockRemoved * 100f, "0");
            foreach (BoulderBashing.Crush row in rows)
            {
                ItemWay way = crush;
                way.Inputs = $"1 {row.Raw.DisplayName}";
                way.InputsValue = Value(sources, row.Raw);
                way.OutputCount = $"1 less {removed}% of its stone and soil";
                yield return (row.Crushed, way);
            }
            if (bashing.CrushedStone != null && rows.Count > 0)
            {
                ItemWay way = crush;
                way.Inputs = "1 of " + string.Join(" / ", rows.Select(row => row.Raw.DisplayName));
                way.OutputCount = $"{removed}% of the ore's stone and soil (by-product)";
                way.Experience += " (per ore crushed, shared with the crushed ore)";
                yield return (bashing.CrushedStone, way);
            }
        }

        private static string Value(ItemTableSources sources, ItemDefinition item)
        {
            return sources.TryGetValue(item, out float each) ? CsvText.Number(each, "0.###") : "?";
        }
    }
}
