using UnityEngine;
using UnityEngine.SceneManagement;

namespace Clube.Game
{
    /// <summary>
    /// The demo's scenes by name (GL200): the main menu, and the scene each game mode plays in. All of them must
    /// be in the build's scene list.
    /// </summary>
    public static class GameScenes
    {
        public const string MainMenu = "MainMenu";

        /// <summary>
        /// The opening tutorial's own map (GL514), played before a lab game's world when chosen. The demo plays the tutorial on
        /// its own bounded map instead, in the quarry settlement's pit (GL734, <see cref="MapTutorialStarter"/>).
        /// </summary>
        public const string Tutorial = "Tutorial";

        /// <summary>True when the main menu can be loaded (it's in the build's scene list).</summary>
        public static bool HasMainMenu => Application.CanStreamedLevelBeLoaded(MainMenu);

        /// <summary>
        /// True in a lab opened from the menu's Labs page (GL938): no game session, so the scene plays as it does from
        /// the Editor (the world labs fly, P walks), with its lab panel already open.
        /// </summary>
        public static bool InLab { get; private set; }

        /// <summary>The scene a mode plays in.</summary>
        public static string For(GameMode mode)
        {
            switch (mode)
            {
                case GameMode.Voxel:
                    return "VoxelLab";
                case GameMode.Chunk:
                    return "ChunkLab";
                case GameMode.Procedural:
                    return "ProceduralWorldLab";
                case GameMode.Demo:
                    return "MapGen";
                default:
                    return "WorldLab";
            }
        }

        /// <summary>Starts the session's game in its mode's scene.</summary>
        public static void LoadGame()
        {
            InLab = false;
            bool tutorial = GameSession.Tutorial && GameSession.Mode != GameMode.Demo && Application.CanStreamedLevelBeLoaded(Tutorial);
            // GL742, GL743: loaded behind a screen that says so, not frozen on the last frame.
            GameLoadScreen.Load(tutorial ? Tutorial : For(GameSession.Mode));
        }

        /// <summary>Opens a lab mode's scene as a lab, outside any game session (GL938).</summary>
        public static void LoadLab(GameMode mode)
        {
            GameSession.End();
            InLab = true;
            GameLoadScreen.Load(For(mode));
        }

        /// <summary>Back to the main menu, ending the session; quits when the menu isn't in the build.</summary>
        public static void LoadMainMenu()
        {
            GameSession.End();
            InLab = false;
            if (HasMainMenu)
            {
                SceneManager.LoadScene(MainMenu);
            }
            else
            {
                Quit();
            }
        }

        /// <summary>Closes the exe, or stops Play mode in the Editor, where Application.Quit does nothing.</summary>
        public static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            QuitGuard.Quit();
#endif
        }
    }
}
