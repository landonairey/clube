using Clube.Core;

namespace Clube.Game
{
    /// <summary>The ways to play (GL203, GL655): the Demo game on the bounded map, and the four labs of the menu's Debug side.</summary>
    public enum GameMode
    {
        Voxel,
        Chunk,
        World,
        Procedural,

        /// <summary>The game demo on the bounded 5 km map (GL655, scene MapGen).</summary>
        Demo,
    }

    /// <summary>
    /// The game being played, carried from the main menu into the game scene (GL202, GL203): its mode, its
    /// world seed, and the save it was loaded from, if any. Static, because it outlives the menu scene. Inactive
    /// when a scene is played straight from the Editor, which then plays as it always has.
    /// </summary>
    public static class GameSession
    {
        /// <summary>True between the menu starting a game and the game returning to the menu.</summary>
        public static bool IsActive { get; private set; }

        public static GameMode Mode { get; private set; }

        public static int Seed { get; private set; }

        /// <summary>The world's name from the new-game page (GL206), "Hello World" by default.</summary>
        public static string WorldName { get; private set; } = SaveNames.DefaultWorldName;

        /// <summary>True for a new game that opens with the Mining Corp tutorial (GL479), until the tutorial ends.</summary>
        public static bool Tutorial { get; private set; }

        /// <summary>True for a new game reaching the family parcel (after the tutorial, or with it skipped) until the game scene has played the cart arrival (GL583, GL619); never for a loaded game.</summary>
        public static bool ArrivesByCart { get; set; }

        /// <summary>The character's name, typed for the crew lead in the tutorial (GL514); empty until then.</summary>
        public static string CharacterName { get; set; } = "";

        /// <summary>Coins earned in the tutorial, waiting for the player's wallet in the game scene.</summary>
        public static float CarriedCoins { get; set; }

        /// <summary>The save this game was loaded from, until the game scene has put it back; null for a new game.</summary>
        public static GameSave Loaded { get; private set; }

        /// <summary>The wrong-tool tips shown this game (GL895); kept through the tutorial's end, fresh for a new or loaded game.</summary>
        public static ToolTipsSeen ToolTips { get; private set; } = new ToolTipsSeen();

        /// <summary>A new game in a mode, on a seed, with a world name (the default when empty), with or without the tutorial.</summary>
        public static void StartNew(GameMode mode, int seed, string worldName = null, bool tutorial = false)
        {
            IsActive = true;
            Mode = mode;
            Seed = seed;
            WorldName = NameOrDefault(worldName);
            Tutorial = tutorial;
            // A new game skipping the tutorial also arrives at the family parcel by cart (GL619).
            ArrivesByCart = !tutorial;
            CharacterName = "";
            CarriedCoins = 0f;
            Loaded = null;
            ToolTips = new ToolTipsSeen();
        }

        /// <summary>The tutorial is over: the game carries on as a normal new game.</summary>
        public static void FinishTutorial()
        {
            Tutorial = false;
            ArrivesByCart = true;
        }

        /// <summary>Carries on a saved game: its mode, seed and world name, and everything else once the scene starts.</summary>
        public static void StartLoaded(GameSave save)
        {
            IsActive = true;
            Mode = System.Enum.TryParse(save.Header.Mode, out GameMode mode) ? mode : GameMode.World;
            Seed = save.Header.Seed;
            WorldName = NameOrDefault(save.Header.WorldName);
            Tutorial = false;
            ArrivesByCart = false;
            Loaded = save;
            ToolTips = new ToolTipsSeen();
        }

        private static string NameOrDefault(string worldName)
        {
            string name = SaveNames.Clean(worldName);
            return name.Length > 0 ? name : SaveNames.DefaultWorldName;
        }

        /// <summary>The scene has put the save back: drop it, so it isn't held in memory for the whole game.</summary>
        public static void ForgetLoaded()
        {
            Loaded = null;
        }

        /// <summary>Back at the main menu.</summary>
        public static void End()
        {
            IsActive = false;
            Tutorial = false;
            ArrivesByCart = false;
            CarriedCoins = 0f;
            Loaded = null;
            ToolTips = new ToolTipsSeen();
        }

        /// <summary>The coins carried out of the tutorial, now cleared.</summary>
        public static float TakeCarriedCoins()
        {
            float coins = CarriedCoins;
            CarriedCoins = 0f;
            return coins;
        }
    }
}
