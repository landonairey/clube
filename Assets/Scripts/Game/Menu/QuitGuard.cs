using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// Asks before the application window's close button (or Alt+F4) throws away a game in progress (GL926). It answers
    /// <see cref="Application.wantsToQuit"/>: in a play scene (one with a <see cref="PauseMenu"/> or a player) it keeps the
    /// game open and has the pause menu ask; anywhere else (the main menu) the window closes straight away. The game's own
    /// exits quit through <see cref="Quit"/> and are never asked about.
    /// </summary>
    public static class QuitGuard
    {
        private static bool isQuitting;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Hook()
        {
            isQuitting = false;
            Application.wantsToQuit -= AllowsClose;
            // The Editor's own close isn't the game's, and a batch run has nobody to answer.
            if (!Application.isEditor && !Application.isBatchMode)
            {
                Application.wantsToQuit += AllowsClose;
            }
        }

        /// <summary>Quits without asking: the game's own Quit, a confirmed close, a benchmark that is done.</summary>
        public static void Quit()
        {
            isQuitting = true;
            Application.Quit();
        }

        /// <summary>True when a request to close may go ahead; otherwise the pause menu has been told to ask first.</summary>
        public static bool AllowsClose()
        {
            if (isQuitting)
            {
                return true;
            }
            PauseMenu menu = Object.FindAnyObjectByType<PauseMenu>();
            if (menu == null)
            {
                // A play scene without a pause menu (the streamed world lab) gets one to ask with.
                PlayerController player = Object.FindAnyObjectByType<PlayerController>(FindObjectsInactive.Include);
                if (player == null)
                {
                    return true;
                }
                menu = PauseMenu.Create(player);
            }
            menu.AskToClose();
            return false;
        }
    }
}
