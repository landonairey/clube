namespace Clube.Game
{
    /// <summary>
    /// The four labs the menu offers (GL655, GL938), shared by the Labs page (<see cref="LabsPage"/>) and the new-game
    /// page's Debug side (<see cref="NewGamePage"/>). <see cref="GameScenes.For"/> says which scene each plays in.
    /// </summary>
    public static class LabList
    {
        public readonly struct Entry
        {
            public readonly GameMode Mode;
            public readonly string Name;
            public readonly string About;

            public Entry(GameMode mode, string name, string about)
            {
                Mode = mode;
                Name = name;
                About = about;
            }
        }

        public static readonly Entry[] All =
        {
            new Entry(GameMode.Voxel, "Voxel", "One voxel and its 256 cases."),
            new Entry(GameMode.Chunk, "Chunk", "A single chunk to dig and build."),
            new Entry(GameMode.World, "World", "The finite 300 m valley lab."),
            new Entry(GameMode.Procedural, "Infinite", "An endless streamed world."),
        };
    }
}
