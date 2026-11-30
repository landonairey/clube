using System.Collections.Generic;
using UnityEngine;

namespace Clube.Core
{
    /// <summary>
    /// Recipes a station lists as one entry with a dropdown for each choice (GL920): "Arrowheads" with a Material
    /// dropdown, "Arrows" with Arrowhead and Stick dropdowns. Each member <see cref="Recipe"/> stays its own asset, with its
    /// own inputs, output and count, and names its option on every axis (<see cref="Recipe.FamilyChoice"/>). An asset, so a
    /// new family is data, not code.
    /// </summary>
    [CreateAssetMenu(fileName = "RecipeFamily", menuName = "Clube/Recipe Family")]
    public class RecipeFamily : ScriptableObject
    {
        [Tooltip("What a station's list calls the entry (\"Arrows\").")]
        [SerializeField]
        private string displayName = "";

        [Tooltip("The choices, one dropdown each, in order (\"Arrowhead\", \"Stick\"). Each member names its option on every one.")]
        [SerializeField]
        private List<string> axes = new List<string>();

        /// <summary>Makes a family in code (tests); the game's are assets.</summary>
        public static RecipeFamily Create(string displayName, params string[] axes)
        {
            var family = CreateInstance<RecipeFamily>();
            family.displayName = displayName;
            family.axes.AddRange(axes);
            family.name = displayName;
            return family;
        }

        public string DisplayName => displayName.Length > 0 ? displayName : name;

        /// <summary>The dropdowns' names, in order.</summary>
        public IReadOnlyList<string> Axes => axes;

        /// <summary>Every option the members name on one axis, each once, in the members' order ("None", "Stone", "Bone" ...).</summary>
        public static List<string> Options(IEnumerable<Recipe> members, int axis)
        {
            var options = new List<string>();
            foreach (Recipe member in members)
            {
                string option = member != null ? member.FamilyChoice(axis) : "";
                if (option.Length > 0 && !options.Contains(option))
                {
                    options.Add(option);
                }
            }
            return options;
        }

        /// <summary>
        /// The member that takes <paramref name="option"/> on <paramref name="axis"/> and keeps <paramref name="current"/>'s
        /// options on the other axes (yew arrows stay yew when the arrowhead changes to steel); else the first member with
        /// that option. Null when no member names it.
        /// </summary>
        public static Recipe Pick(IEnumerable<Recipe> members, Recipe current, int axis, string option)
        {
            Recipe first = null;
            foreach (Recipe member in members)
            {
                if (member == null || member.FamilyChoice(axis) != option)
                {
                    continue;
                }
                first ??= member;
                if (current == null || SameElsewhere(member, current, axis))
                {
                    return member;
                }
            }
            return first;
        }

        // True when the two recipes name the same option on every axis but the one given.
        private static bool SameElsewhere(Recipe one, Recipe two, int skip)
        {
            int count = Mathf.Max(one.FamilyChoiceCount, two.FamilyChoiceCount);
            for (int axis = 0; axis < count; axis++)
            {
                if (axis != skip && one.FamilyChoice(axis) != two.FamilyChoice(axis))
                {
                    return false;
                }
            }
            return true;
        }
    }
}
