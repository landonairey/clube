using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Clube.Core;
using Clube.Game;
using UnityEditor;
using UnityEngine;

namespace Clube.Debug.Editor
{
    /// <summary>
    /// Which named stations offer each recipe (GL922), for the item table: the station prefabs
    /// (<see cref="StationObject"/>: Workbench, Anvil, furnaces...) and the worktops a scene's
    /// <see cref="StumpWorktops"/> lists (the Stump, the Flat Rock). The worktop lists live in scenes, which are read
    /// as text so exporting never opens or changes the scene the user has open.
    /// </summary>
    public sealed class StationRecipeIndex
    {
        private const string StumpName = "Stump";

        private static readonly Regex GuidPattern = new Regex(@"guid: ([0-9a-f]{32})");

        private readonly Dictionary<Recipe, SortedSet<string>> stations = new Dictionary<Recipe, SortedSet<string>>();

        // While reading a scene: the worktop kind whose "Recipes" list comes next.
        private string pendingKind;

        /// <summary>Indexes every station prefab under Assets and every scene with stump worktops.</summary>
        public static StationRecipeIndex Build()
        {
            var index = new StationRecipeIndex();
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                StationObject station = prefab != null ? prefab.GetComponentInChildren<StationObject>(true) : null;
                if (station == null)
                {
                    continue;
                }
                foreach (Recipe recipe in station.Recipes)
                {
                    // StationObject ignores recipes for another kind of station; so does the table.
                    if (recipe != null && recipe.Station == KindOf(station))
                    {
                        index.Add(recipe, station.DisplayName);
                    }
                }
            }
            string worktopsGuid = ScriptGuid(typeof(StumpWorktops));
            foreach (string guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Scenes" }))
            {
                index.AddWorktops(AssetDatabase.GUIDToAssetPath(guid), worktopsGuid);
            }
            return index;
        }

        /// <summary>The station names that offer <paramref name="recipe"/>, sorted; empty when none does.</summary>
        public IEnumerable<string> StationsFor(Recipe recipe)
        {
            return recipe != null && stations.TryGetValue(recipe, out SortedSet<string> names) ? names : Enumerable.Empty<string>();
        }

        private void Add(Recipe recipe, string station)
        {
            if (!stations.TryGetValue(recipe, out SortedSet<string> names))
            {
                names = new SortedSet<string>();
                stations[recipe] = names;
            }
            names.Add(station);
        }

        // Reads a scene's StumpWorktops blocks: its "recipes" list is the Stump's, and each entry of "kinds" names a worktop
        // ("Name: Flat Rock") followed by that worktop's "Recipes" list.
        private void AddWorktops(string scenePath, string worktopsGuid)
        {
            if (string.IsNullOrEmpty(worktopsGuid) || !File.Exists(scenePath))
            {
                return;
            }
            bool inBlock = false;
            string listOwner = null;
            foreach (string line in File.ReadLines(scenePath))
            {
                if (line.StartsWith("--- "))
                {
                    inBlock = false;
                    listOwner = null;
                    continue;
                }
                if (line.StartsWith("  m_Script:"))
                {
                    inBlock = line.Contains(worktopsGuid);
                    continue;
                }
                if (!inBlock)
                {
                    continue;
                }
                string trimmed = line.TrimStart();
                if (line.StartsWith("  recipes:"))
                {
                    listOwner = StumpName;
                }
                else if (trimmed.StartsWith("Name: ") || trimmed.StartsWith("- Name: "))
                {
                    listOwner = null;
                    pendingKind = trimmed.Substring(trimmed.IndexOf(':') + 1).Trim();
                }
                else if (trimmed.StartsWith("Recipes:"))
                {
                    listOwner = pendingKind;
                }
                else if (trimmed.StartsWith("- {") && listOwner != null)
                {
                    Match match = GuidPattern.Match(trimmed);
                    var recipe = match.Success
                        ? AssetDatabase.LoadAssetAtPath<Recipe>(AssetDatabase.GUIDToAssetPath(match.Groups[1].Value))
                        : null;
                    if (recipe != null)
                    {
                        Add(recipe, listOwner);
                    }
                }
                else if (!trimmed.StartsWith("- "))
                {
                    // Any other field ends the list being read.
                    listOwner = null;
                }
            }
        }

        private static StationKind KindOf(StationObject station)
        {
            var serialized = new SerializedObject(station);
            return (StationKind)serialized.FindProperty("kind").enumValueIndex;
        }

        // The GUID scene files use to name a component's script.
        private static string ScriptGuid(System.Type type)
        {
            foreach (string guid in AssetDatabase.FindAssets(type.Name + " t:MonoScript"))
            {
                var script = AssetDatabase.LoadAssetAtPath<MonoScript>(AssetDatabase.GUIDToAssetPath(guid));
                if (script != null && script.GetClass() == type)
                {
                    return guid;
                }
            }
            return null;
        }
    }
}
