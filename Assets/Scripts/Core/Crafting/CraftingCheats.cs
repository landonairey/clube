using UnityEngine;

namespace Clube.Core
{
    /// <summary>
    /// Testing switches for crafting, set from the lab panel's Cheats section. Off in a normal game.
    /// </summary>
    public static class CraftingCheats
    {
        /// <summary>
        /// Free crafting (GL918): every recipe at every <see cref="CraftingStation"/> shows unlocked, and one strike
        /// makes the picked recipe's batch at top quality, using nothing up.
        /// </summary>
        public static bool Free { get; set; }

        // Entering Play mode without a domain reload keeps statics.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Free = false;
        }
    }
}
