using System.Globalization;
using Clube.Core;
using Clube.Game;

namespace Clube.Debug
{
    /// <summary>
    /// Typed cheat commands for testing (GL43), run from the lab panel's Cheats section:
    /// <c>coins 500</c> adds coins, <c>give chalcopyrite 300</c> adds items (any id or name
    /// from the <see cref="ItemCatalog"/>, one if no count), <c>help</c> lists them. Lab-only
    /// (<c>Clube.Debug</c>), so the Game scene never has them (A10).
    /// </summary>
    public static class CheatCommands
    {
        public const string Help = "coins <amount> · give <item> [count] · level <skill|all> <n> · xp <skill> <amount> · time <hour> [day] · meteor · help";

        /// <summary>Runs one command line; returns what happened, for the panel to show.</summary>
        public static string Run(string line, PlayerInventory inventory, PlayerWallet wallet, ItemCatalog catalog, PlayerSkills skills = null)
        {
            string[] words = (line ?? "").Trim().Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0 || words[0].ToLowerInvariant() == "help")
            {
                return Help;
            }

            switch (words[0].ToLowerInvariant())
            {
                case "coins":
                case "money":
                    if (words.Length < 2 || !int.TryParse(words[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int coins) || coins <= 0)
                    {
                        return "Usage: coins <amount>";
                    }
                    return GiveCoins(wallet, coins);

                case "give":
                    if (words.Length < 2)
                    {
                        return "Usage: give <item> [count]";
                    }
                    // A trailing number is the count; everything between is the item's name.
                    int count = 1;
                    int nameEnd = words.Length;
                    if (words.Length > 2 && int.TryParse(words[words.Length - 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
                    {
                        count = parsed;
                        nameEnd--;
                    }
                    string name = string.Join(" ", words, 1, nameEnd - 1);
                    ItemDefinition item = catalog != null ? catalog.Find(name) : null;
                    if (item == null)
                    {
                        return $"No item called \"{name}\"";
                    }
                    return GiveItems(inventory, item, count);

                case "level":
                case "xp":
                    return Skills(words, skills);

                case "time":
                    return SetClock(words);

                case "meteor":
                    var who = UnityEngine.Object.FindFirstObjectByType<PlayerController>();
                    return who != null ? CallMeteor(who.transform.position) : "No player here (Play mode only)";

                default:
                    return $"Unknown command \"{words[0]}\". {Help}";
            }
        }

        // "time 21", "time 21 5" (GL248, GL836): the hour of the day, and the day number (earlier days too), for the sun and the moon's phases.
        private static string SetClock(string[] words)
        {
            var cycle = UnityEngine.Object.FindFirstObjectByType<DayNightCycle>();
            if (cycle == null)
            {
                return "No day and night here (Play mode in a world lab only)";
            }
            if (words.Length < 2 || !float.TryParse(words[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float hour) || hour < 0f || hour >= 24f)
            {
                return "Usage: time <hour 0-24> [day]";
            }
            int dayNumber = 0;
            if (words.Length > 2 && (!int.TryParse(words[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out dayNumber) || dayNumber < 1))
            {
                return "Usage: time <hour 0-24> [day]";
            }
            cycle.SetTime(hour, dayNumber);
            return $"{hour:0.#}:00, moon {cycle.MoonPhase * 100f:0}% through its month";
        }

        // "level mining 3", "level all 5", "xp smelting 40" (GL47); every skill there is, from SkillSet.Types.
        private static string Skills(string[] words, PlayerSkills skills)
        {
            if (skills == null)
            {
                return "The player has no skills (Play mode only)";
            }
            if (words.Length < 3 || !float.TryParse(words[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float amount) || amount < 0f)
            {
                return $"Usage: {words[0]} <skill|all> <amount>";
            }
            bool all = words[1].ToLowerInvariant() == "all";
            SkillType one = SkillType.None;
            if (!all && (!System.Enum.TryParse(words[1], true, out one) || one == SkillType.None))
            {
                return $"No skill called \"{words[1]}\" ({string.Join(", ", SkillSet.Types).ToLowerInvariant()})";
            }
            foreach (SkillType skill in SkillSet.Types)
            {
                if (!all && skill != one)
                {
                    continue;
                }
                if (words[0].ToLowerInvariant() == "level")
                {
                    // Exactly that level, down as well as up (GL630).
                    skills.Skills.SetLevel(skill, (int)amount);
                }
                else
                {
                    skills.Skills.Award(skill, amount);
                }
            }
            return all ? $"All skills: {words[0]} {amount}" : $"{words[1]}: level {skills.Skills.Level(one)} ({skills.Skills.Experience(one):0} xp)";
        }

        /// <summary>Puts one skill at exactly a level, up or down (GL630).</summary>
        public static string SetSkill(PlayerSkills skills, SkillType skill, int level)
        {
            if (skills == null)
            {
                return "The player has no skills (Play mode only)";
            }
            skills.Skills.SetLevel(skill, level);
            return $"{skill}: level {skills.Skills.Level(skill)}";
        }

        /// <summary>Puts every skill there is (<see cref="SkillSet.Types"/>) at a level (GL630): the top one maxes them all.</summary>
        public static string SetAllSkills(PlayerSkills skills, int level)
        {
            if (skills == null)
            {
                return "The player has no skills (Play mode only)";
            }
            foreach (SkillType skill in SkillSet.Types)
            {
                skills.Skills.SetLevel(skill, level);
            }
            return $"All {SkillSet.Types.Count} skills: level {UnityEngine.Mathf.Clamp(level, 0, SkillSet.MaxLevel)}";
        }

        /// <summary>Brings a meteor down on a place (GL736); says what happened.</summary>
        public static string CallMeteor(UnityEngine.Vector3 target)
        {
            MeteorEvent meteor = MeteorEvent.Find();
            if (meteor == null)
            {
                return "No world here for a meteor (Play mode in a world scene only)";
            }
            return meteor.Call(target) ? "A meteor is falling on you" : "No meteor: one is already falling, or no terrain is loaded there";
        }

        public static string GiveCoins(PlayerWallet wallet, int coins)
        {
            if (wallet == null || wallet.Wallet == null)
            {
                return "The player has no wallet (Play mode only)";
            }
            wallet.Wallet.Earn(coins);
            return $"+{coins} coins ({wallet.Wallet.Coins})";
        }

        public static string GiveItems(PlayerInventory inventory, ItemDefinition item, int count)
        {
            if (inventory == null || inventory.Inventory == null)
            {
                return "The player has no inventory (Play mode only)";
            }
            if (item == null || count <= 0)
            {
                return "Nothing to give";
            }
            // At the quality it is gathered at (GL914: a Common stick is a poor one), as if found.
            int left = inventory.Inventory.Add(item, count, quality: item.GatheredQuality);
            int given = count - left;
            return left == 0 ? $"+{given} {item.DisplayName}" : $"+{given} {item.DisplayName}; {left} didn't fit";
        }
    }
}
