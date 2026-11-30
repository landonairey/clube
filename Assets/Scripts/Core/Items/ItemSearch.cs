using System;
using System.Collections.Generic;

namespace Clube.Core
{
    /// <summary>Finds items by part of their name, for the cheat menu's item lookup (GL919).</summary>
    public static class ItemSearch
    {
        /// <summary>
        /// The items matching <paramref name="text"/>, sorted by display name; every item when it is blank. An item matches
        /// when each word typed is part of its name or id, ignoring case, in any order: "arrow bone" finds "Bone Birch Arrow".
        /// </summary>
        public static List<ItemDefinition> Matching(IReadOnlyList<ItemDefinition> items, string text)
        {
            var found = new List<ItemDefinition>();
            string[] words = (text ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (ItemDefinition item in items)
            {
                if (item != null && Matches(item, words))
                {
                    found.Add(item);
                }
            }
            found.Sort((a, b) => string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase));
            return found;
        }

        private static bool Matches(ItemDefinition item, string[] words)
        {
            foreach (string word in words)
            {
                if (!Contains(item.DisplayName, word) && !Contains(item.Id, word))
                {
                    return false;
                }
            }
            return true;
        }

        private static bool Contains(string text, string part)
        {
            return text != null && text.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
