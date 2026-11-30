using System.Collections.Generic;

namespace Clube.Core
{
    /// <summary>
    /// What the item details list about a weapon (GL916): the damage an arrow or a melee weapon (the spear) does to an
    /// animal, a bow's range and arrow speed, and the uses a weapon has left.
    /// </summary>
    public static class WeaponFacts
    {
        /// <summary>True for a tool that is a weapon: the spear, a bow.</summary>
        public static bool IsWeapon(ToolDefinition tool)
        {
            return tool != null && tool.Type == ItemType.Weapon;
        }

        /// <summary>The health one blow of a tool takes from an animal (GL607).</summary>
        public static float MeleeDamage(ToolDefinition tool)
        {
            return tool.Power * AnimalSpeciesTable.DamagePerPower;
        }

        /// <summary>A line per fact about a weapon; none for anything else (an arrowhead, a pickaxe).</summary>
        public static IEnumerable<string> Lines(ItemDefinition item)
        {
            switch (item)
            {
                case ArrowDefinition arrow:
                    yield return $"Damage dealt {arrow.Damage:0.#}";
                    break;
                case BowDefinition bow:
                    yield return $"Range {bow.Range:0} m";
                    yield return $"Arrow speed {bow.ArrowSpeed:0} m/s";
                    break;
                case ToolDefinition tool when IsWeapon(tool):
                    yield return $"Damage dealt {MeleeDamage(tool):0.#}";
                    break;
            }
        }

        /// <summary>The uses a weapon's stack has left, of those it can hold: shots for a bow, hits otherwise.</summary>
        public static string UsesLine(ItemStack stack)
        {
            int left = System.Math.Max(0, stack.MaxHits - stack.Wear);
            return $"Uses left {left} / {stack.MaxHits} {(stack.Item is BowDefinition ? "shots" : "hits")}";
        }
    }
}
