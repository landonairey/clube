using System.Collections;
using UnityEngine;

namespace Clube.Game
{
    /// <summary>How the game's window is shown (GL462).</summary>
    public enum DisplayMode
    {
        /// <summary>A window with a border and title bar; dragging its edge changes the resolution.</summary>
        Window,

        /// <summary>A window of the picked size with no border or title bar (Windows builds; a plain window elsewhere).</summary>
        BorderlessWindow,

        /// <summary>The whole screen.</summary>
        FullScreen,
    }

    /// <summary>
    /// Resolution presets and the window mode (GL462): 16:9 (1080p, 1440p, 2160p), 21:9 (2560x1080, 3440x1440, 5120x2160) and
    /// 32:9 (3840x1080, 5120x1440, 7680x2160), shown as a window (bordered or borderless) or full screen. Unity keeps the
    /// size and mode between runs itself; the borderless flag is kept in <see cref="PlayerPrefs"/>.
    /// </summary>
    public static class DisplaySettings
    {
        /// <summary>One resolution preset.</summary>
        public readonly struct Preset
        {
            public readonly int Width;
            public readonly int Height;
            public readonly string Label;

            public Preset(int width, int height, string label)
            {
                Width = width;
                Height = height;
                Label = label;
            }
        }

        /// <summary>The aspect groups, in order, with their presets.</summary>
        public static readonly string[] Aspects = { "16:9", "21:9", "32:9" };

        public static readonly Preset[][] Presets =
        {
            new[] { new Preset(1920, 1080, "1080p"), new Preset(2560, 1440, "1440p"), new Preset(3840, 2160, "2160p") },
            new[] { new Preset(2560, 1080, "2560×1080"), new Preset(3440, 1440, "3440×1440"), new Preset(5120, 2160, "5120×2160") },
            new[] { new Preset(3840, 1080, "3840×1080"), new Preset(5120, 1440, "5120×1440"), new Preset(7680, 2160, "7680×2160") },
        };

        private const string BorderlessKey = "display.borderless";
        // Set once the game has started at least once: from then on Unity's own saved size and mode are the player's choice.
        private const string StartedKey = "display.started";
        // Unity's own key for the saved window width (Screenmanager); present once any earlier run has saved a size.
        private const string UnityWidthKey = "Screenmanager Resolution Width";

        /// <summary>The window the very first start opens (GL986), fitted to the monitor when that is smaller.</summary>
        public const int FirstWidth = 1920;

        public const int FirstHeight = 1080;

        // No start has saved display settings: neither this class nor Unity has written its keys.
        private static bool IsFirstStart => !PlayerPrefs.HasKey(StartedKey) && !PlayerPrefs.HasKey(UnityWidthKey) && !PlayerPrefs.HasKey(BorderlessKey);

        /// <summary>The mode the window is in now.</summary>
        public static DisplayMode Mode
        {
            get
            {
                if (Screen.fullScreenMode != FullScreenMode.Windowed)
                {
                    return DisplayMode.FullScreen;
                }
                return PlayerPrefs.GetInt(BorderlessKey, 0) != 0 ? DisplayMode.BorderlessWindow : DisplayMode.Window;
            }
        }

        /// <summary>The aspect group a size belongs to, by its width over height; -1 for none of them.</summary>
        public static int AspectOf(int width, int height)
        {
            float ratio = height > 0 ? (float)width / height : 0f;
            for (int i = 0; i < Aspects.Length; i++)
            {
                Preset first = Presets[i][0];
                if (Mathf.Abs(ratio - (float)first.Width / first.Height) < 0.06f)
                {
                    return i;
                }
            }
            return -1;
        }

        /// <summary>
        /// Shows the game at a size and in a mode. A window gets exactly the asked drawing size (GL972), fitted to its monitor;
        /// switching between bordered and borderless puts its top at the top of the monitor (GL973); any change keeps the
        /// window's horizontal centre where it was (GL992).
        /// </summary>
        public static void Apply(int width, int height, DisplayMode mode)
        {
            WindowPlacement placement = mode != Mode ? WindowPlacement.SnapToTop : WindowPlacement.KeepPosition;
            PlayerPrefs.SetInt(BorderlessKey, mode == DisplayMode.BorderlessWindow ? 1 : 0);
            PlayerPrefs.Save();
            if (mode == DisplayMode.FullScreen)
            {
                Screen.SetResolution(width, height, FullScreenMode.FullScreenWindow);
                return;
            }
            bool wasWindowed = Screen.fullScreenMode == FullScreenMode.Windowed;
            if (!WindowFrame.IsAvailable || !wasWindowed)
            {
                // Unity sizes the window counting its own frame, which is wrong once the border is off; the frame pass below
                // sets the real size once the window is back.
                Screen.SetResolution(width, height, FullScreenMode.Windowed);
            }
            if (WindowFrame.IsAvailable)
            {
                Runner.Instance.Restart(SettleWindow(mode == DisplayMode.BorderlessWindow, width, height, placement, wasWindowed ? 0 : 2));
            }
        }

        /// <summary>
        /// At startup: the very first start (no display settings saved yet) opens a <see cref="FirstWidth"/> x
        /// <see cref="FirstHeight"/> window, fitted to the monitor (GL986); later starts get what Unity saved, and a borderless
        /// window comes back without its border.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void RestoreWindow()
        {
            if (Application.isEditor)
            {
                return;
            }
            if (IsFirstStart)
            {
                PlayerPrefs.SetInt(StartedKey, 1);
                Apply(FirstWidth, FirstHeight, DisplayMode.Window);
                return;
            }
            PlayerPrefs.SetInt(StartedKey, 1);
            if (Mode == DisplayMode.BorderlessWindow && WindowFrame.IsAvailable)
            {
                Runner.Instance.Restart(SettleWindow(true, Screen.width, Screen.height, WindowPlacement.SnapToTop, 2));
            }
        }

        // Sets the window's frame and size, then watches it for a moment: if Unity (still finishing a mode change) resizes the
        // window by its own frame sums, the size is set again.
        private static IEnumerator SettleWindow(bool borderless, int width, int height, WindowPlacement placement, int waitFrames)
        {
            for (int i = 0; i < waitFrames || (Screen.fullScreenMode != FullScreenMode.Windowed && i < 60); i++)
            {
                yield return null;
            }
            if (Screen.fullScreenMode != FullScreenMode.Windowed)
            {
                yield break;
            }
            Vector2Int wanted = WindowFrame.Apply(borderless, width, height, placement);
            int retries = 0;
            for (int frame = 0; frame < 30; frame++)
            {
                yield return null;
                if (WindowFrame.ClientSize != wanted && retries < 4)
                {
                    retries++;
                    wanted = WindowFrame.Apply(borderless, wanted.x, wanted.y, placement);
                }
            }
        }

        // Runs the window pass over a few frames; lives for the whole run.
        private sealed class Runner : MonoBehaviour
        {
            private static Runner instance;

            public static Runner Instance
            {
                get
                {
                    if (instance == null)
                    {
                        var host = new GameObject("Display settings") { hideFlags = HideFlags.HideAndDontSave };
                        DontDestroyOnLoad(host);
                        instance = host.AddComponent<Runner>();
                    }
                    return instance;
                }
            }

            private Coroutine running;

            /// <summary>Starts a window pass, stopping the one before so two never fight over the window.</summary>
            public void Restart(IEnumerator pass)
            {
                if (running != null)
                {
                    StopCoroutine(running);
                }
                running = StartCoroutine(pass);
            }
        }
    }
}
