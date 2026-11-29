namespace Clube.Core
{
    /// <summary>The wrong-tool tips (GL895), one per kind of material.</summary>
    public enum ToolTip
    {
        None,

        /// <summary>Soft ground worked with something other than a shovel.</summary>
        Shovel,

        /// <summary>A tree (wood, leaves) worked with something other than an axe.</summary>
        Axe,

        /// <summary>Hard material worked with something other than a pick.</summary>
        Pick,
    }

    /// <summary>
    /// Which tip a use of a tool on a material calls for (GL895), from what the tool is made for
    /// (<see cref="ToolDefinition.WideOn"/>): shovels soft, picks (and the hammer) hard, hatchets wood. Hand axes count
    /// as axes too. A chisel never calls for one: carving is its own job.
    /// </summary>
    public static class ToolAdvice
    {
        /// <summary>The tip for this tool on this material, or <see cref="ToolTip.None"/> when it's the right kind.</summary>
        public static ToolTip For(ToolDefinition tool, VoxelMaterial material, bool bareHand)
        {
            if (tool == null || material == null || tool.Chisels)
            {
                return ToolTip.None;
            }
            // Wood first: leaves are soft, but belong to the tree. Boards are wood too.
            if (material.WorksAsWood)
            {
                bool axe = tool.WideOn == ReachOn.Wood || (!bareHand && tool.AimedOnly);
                return axe ? ToolTip.None : ToolTip.Axe;
            }
            if (material.IsSoft)
            {
                return tool.WideOn == ReachOn.Soft ? ToolTip.None : ToolTip.Shovel;
            }
            // Loose stones and the like are meant to be picked up by hand.
            if (bareHand && material.PickedFromPiles)
            {
                return ToolTip.None;
            }
            return tool.WideOn == ReachOn.Hard ? ToolTip.None : ToolTip.Pick;
        }

        /// <summary>The words of a tip (GL895).</summary>
        public static string Text(ToolTip tip)
        {
            switch (tip)
            {
                case ToolTip.Shovel: return "For Softer Materials use a Shovel";
                case ToolTip.Axe: return "For Wood Materials use an Axe";
                case ToolTip.Pick: return "For Hard Materials use a Pick";
                default: return "";
            }
        }
    }
}
