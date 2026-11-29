namespace Clube.Core
{
    /// <summary>
    /// GL901: the ground an animal may be put down on: grass or dirt ("spawning fauna spawn only on grass/dirt"), never rock,
    /// sand, clay, boards or a dug pit's floor. Where it walks after is <see cref="AnimalFooting"/>'s business, so one that
    /// wanders to the tutorial's open pit can still walk down its terraces.
    /// </summary>
    public static class SpawnGround
    {
        /// <summary>True for grass (any kind) and dirt; false for anything else, or for ground of no known material.</summary>
        public static bool Allows(VoxelMaterial ground)
        {
            if (ground == null || ground.Kind == MaterialKind.Plant)
            {
                return false;
            }
            string name = ground.DisplayName != null ? ground.DisplayName.ToLowerInvariant() : string.Empty;
            return name.Contains("grass") || name.Contains("dirt");
        }
    }
}
