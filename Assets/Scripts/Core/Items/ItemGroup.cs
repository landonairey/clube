using System.Collections.Generic;
using UnityEngine;

namespace Clube.Core
{
    /// <summary>
    /// A set of items one recipe input takes any of (GL903): "Stick" for the birch, pine, maple and yew sticks, so a torch or
    /// a pick handle takes whichever species the player has, mixed or not. An asset, so a new group is data, not code.
    /// </summary>
    [CreateAssetMenu(fileName = "ItemGroup", menuName = "Clube/Item Group")]
    public class ItemGroup : ScriptableObject
    {
        [Tooltip("What a recipe calls the group (\"Stick\").")]
        [SerializeField]
        private string displayName = "";

        [Tooltip("The items that count as the group. The first one stands for the group where one item is needed (an icon).")]
        [SerializeField]
        private List<ItemDefinition> members = new List<ItemDefinition>();

        /// <summary>Makes a group in code (tests); the game's are assets.</summary>
        public static ItemGroup Create(string displayName, params ItemDefinition[] members)
        {
            var group = CreateInstance<ItemGroup>();
            group.displayName = displayName;
            group.members.AddRange(members);
            return group;
        }

        public string DisplayName => displayName.Length > 0 ? displayName : name;

        public IReadOnlyList<ItemDefinition> Members => members;

        /// <summary>The member that stands for the group (its icon), or null for an empty group.</summary>
        public ItemDefinition First => members.Count > 0 ? members[0] : null;

        /// <summary>True when the item is one of the group's members.</summary>
        public bool Contains(ItemDefinition item)
        {
            return item != null && members.Contains(item);
        }
    }
}
