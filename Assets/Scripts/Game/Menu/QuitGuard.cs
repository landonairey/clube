using UnityEngine;
using UnityEngine.SceneManagement;

namespace Clube.Game
{
    /// <summary>
    /// Asks before the application window's close button (or Alt+F4) throws away a game in progress (GL926). It answers
    /// <see cref="Application.wantsToQuit"/>: in a play scene (one with a <see cref="PauseMenu"/> or a player) it keeps the
    /// game open and has the pause menu ask; anywhere else (the main menu) the window closes straight away. The game's own
    /// exits quit through <see cref="Quit"/> and are never asked about. The question outlives a scene load (GL951): asked
    /// under the loading curtain, it is asked again by the new scene's pause menu until it is answered.
    /// </summary>
    public static class QuitGuard
    {
        private static bool isQuitting;

        /// <summary>True from a close request until Yes or No (GL951), across a scene load.</summary>
        public static bool IsAsking { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Hook()
        {
            isQuitting = false;
            IsAsking = false;
            Application.wantsToQuit -= AllowsClose;
            SceneManager.sceneLoaded -= AskAgain;
            // The Editor's own close isn't the game's, and a batch run has nobody to answer.
            if (!Application.isEditor && !Application.isBatchMode)
            {
                Application.wantsToQuit += AllowsClose;
                SceneManager.sceneLoaded += AskAgain;
            }
        }

        /// <summary>Quits without asking: the game's own Quit, a confirmed close, a benchmark that is done.</summary>
        public static void Quit()
        {
            isQuitting = true;
            Application.Quit();
        }

        /// <summary>The question was answered No (or Esc): the game goes on.</summary>
        public static void Answered()
        {
            IsAsking = false;
        }

        /// <summary>True when a request to close may go ahead; otherwise the pause menu has been told to ask first.</summary>
        public static bool AllowsClose()
        {
            if (isQuitting)
            {
                return true;
            }
            if (!Ask())
            {
                return true;
            }
            IsAsking = true;
            return false;
        }

        // Has the scene's pause menu (made if the scene has none) ask; false when this isn't a play scene.
        private static bool Ask()
        {
            PauseMenu menu = Object.FindAnyObjectByType<PauseMenu>();
            if (menu == null)
            {
                // A play scene without a pause menu gets one to ask with.
                PlayerController player = Object.FindAnyObjectByType<PlayerController>(FindObjectsInactive.Include);
                if (player == null)
                {
                    return false;
                }
                menu = PauseMenu.Create(player);
            }
            menu.AskToClose();
            return true;
        }

        /// <summary>
        /// After a scene load (GL951): the old scene's pause menu went with it, so the new one asks on; a scene with nobody to ask
        /// drops the question.
        /// </summary>
        public static void AskAgainIfAsked()
        {
            if (IsAsking && !Ask())
            {
                IsAsking = false;
            }
        }

        private static void AskAgain(Scene scene, LoadSceneMode mode)
        {
            AskAgainIfAsked();
        }
    }
}
