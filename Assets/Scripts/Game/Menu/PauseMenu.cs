using System.Collections.Generic;
using Clube.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Clube.Game
{
    /// <summary>
    /// Esc in the game (GL204): a small popup over a stopped game with Back, Settings (GL977: a page of Video, Audio and
    /// Controls, each a popup of its own, <see cref="GraphicsSettingsPage"/> (GL209), <see cref="AudioSettingsPage"/>
    /// (GL276) and <see cref="ControlsSettingsPage"/> (GL978)), Save and Exit, and Exit Without Saving, with Copy Debug
    /// Info under them (GL976, <see cref="DebugInfoReport"/>). Esc first closes whatever player screen is open (inventory, journal, a station, the merchant);
    /// with none open it opens the popup, and Esc again goes back a page. Save and Exit first asks for the save's name
    /// (GL207), filled in with the default (world, mode, time); saving goes through <see cref="GameSessionHost"/>.
    /// Both exits return to the main menu. The window's close button asks here first (GL926, <see cref="QuitGuard"/>):
    /// Yes quits, No goes back to this popup. A scene with no host to save through has no Save and Exit.
    /// </summary>
    public class PauseMenu : MonoBehaviour, IGuiDrawer
    {
        private const float Width = 380f;
        private const float NamingWidth = 520f;
        private const float ButtonHeight = 40f;
        private const string NameField = "SaveName";

        [Tooltip("Saves the game for Save and Exit.")]
        [SerializeField]
        private GameSessionHost host;

        [Tooltip("The player, whose screens Esc closes and whose cursor the popup frees.")]
        [SerializeField]
        private PlayerController player;

        private InventoryScreen inventoryScreen;
        private FieldLogScreen fieldLog;
        private WorldMapScreen worldMap;
        private StationPanel stationPanel;
        private MerchantPanel merchantPanel;
        private ChestPanel chestPanel;
        private RestScreen restScreen;
        private string problem;

        // The save name being typed, while Save and Exit asks for one (GL207); null otherwise.
        private string saveName;
        private bool focusName;

        // The saves already there, listed under the name field so one can be picked to save over (GL839).
        private List<SaveEntry> existingSaves = new List<SaveEntry>();
        private Vector2 savesScroll;

        // The open popup's layout area, scrolling when the window is too short for it (GL949).
        private readonly ScrollingArea popupArea = new ScrollingArea();

        private const int ListedRows = 4;
        private const float ListRowHeight = 30f;

        // The graphics popup while it's open (GL209); null otherwise.
        private GraphicsSettingsPage graphics;
        private AudioSettingsPage audioPage;
        private ControlsSettingsPage controlsPage;

        // The Settings page (GL977) is showing, or one of its popups is open over it.
        private bool settingsOpen;

        // Copy Debug Info's "Copied" note shows until this unscaled time (GL976); the game is stopped under the popup.
        private float copiedUntil;
        private CursorLockMode cursorBefore;
        private bool cursorVisibleBefore;
        private GUIStyle titleStyle;
        private GUIStyle buttonStyle;
        private GUIStyle hintButtonStyle;
        private GUIStyle labelStyle;
        private GUIStyle hintStyle;
        private GUIStyle fieldStyle;
        private GUIStyle problemStyle;
        private GUIStyle versionStyle;

        public bool IsOpen { get; private set; }

        /// <summary>True while the popup asks "Close without saving?" (GL926).</summary>
        public bool IsAskingToClose { get; private set; }

        /// <summary>True while any pause menu is open: hotkeys that read the keyboard directly (the lab's F2 and F3) check it.</summary>
        public static bool IsPaused { get; private set; }

        private readonly PausedInput pausedInput = new PausedInput();

        /// <summary>A pause menu for a scene that has none, with nothing to save through.</summary>
        public static PauseMenu Create(PlayerController player)
        {
            var menu = new GameObject("Pause menu").AddComponent<PauseMenu>();
            menu.player = player;
            menu.FindScreens();
            return menu;
        }

        /// <summary>Closes the player's screens, stops the game and asks "Close without saving?" (GL926).</summary>
        public void AskToClose()
        {
            // Bounded, in case a screen stays open after being told to close.
            for (int i = 0; i < 8 && !IsOpen && CloseOpenScreen(); i++)
            {
            }
            if (!IsOpen)
            {
                SetOpen(true);
            }
            saveName = null;
            problem = null;
            CloseSettings();
            IsAskingToClose = true;
        }

        // No (or Esc) to closing: the game stays paused with this menu open.
        private void StopAsking()
        {
            IsAskingToClose = false;
            QuitGuard.Answered();
        }

        /// <summary>Closes the popup and lets the game run again.</summary>
        public void Close()
        {
            if (IsOpen)
            {
                SetOpen(false);
            }
        }

        private void Awake()
        {
            FindScreens();
        }

        private void FindScreens()
        {
            if (player != null)
            {
                // The Controls page lists the player's keys even while the player is still switched off (WorldLab's fly camera).
                KeyBindings.Use(player.InputAsset);
                inventoryScreen = player.GetComponent<InventoryScreen>();
                fieldLog = player.GetComponent<FieldLogScreen>();
                worldMap = player.GetComponent<WorldMapScreen>();
                stationPanel = player.GetComponent<StationPanel>();
                merchantPanel = player.GetComponent<MerchantPanel>();
                chestPanel = player.GetComponent<ChestPanel>();
                restScreen = player.GetComponent<RestScreen>();
            }
        }

        private void OnDisable()
        {
            GuiHost.Remove(this);
            Close();
        }

        private void Update()
        {
            // A player switched on under the popup (still spawning when it opened) would lock the cursor away from it.
            if (IsOpen && player != null && player.isActiveAndEnabled && !player.IsInMenu)
            {
                player.IsInMenu = true;
            }
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame)
            {
                return;
            }
            if (IsOpen && controlsPage != null && controlsPage.IsListening)
            {
                // Esc only stops the Controls page waiting for a key; the page reads it.
                return;
            }
            if (IsAskingToClose)
            {
                // Esc is No.
                StopAsking();
            }
            else if (IsOpen && saveName != null)
            {
                // Naming the save: back to the popup.
                saveName = null;
                problem = null;
            }
            else if (IsOpen && SettingsPopupOpen)
            {
                // Back to the Settings page.
                graphics = null;
                audioPage = null;
                controlsPage = null;
            }
            else if (IsOpen && settingsOpen)
            {
                settingsOpen = false;
            }
            else if (IsOpen)
            {
                SetOpen(false);
            }
            else if (!CloseOpenScreen())
            {
                SetOpen(true);
            }
        }

        // Closes the player's open screen, if any; true when one was open.
        private bool CloseOpenScreen()
        {
            if (player == null || !player.gameObject.activeInHierarchy)
            {
                return false;
            }
            if (inventoryScreen != null && inventoryScreen.IsOpen)
            {
                inventoryScreen.Close();
                return true;
            }
            if (worldMap != null && worldMap.IsOpen)
            {
                worldMap.Close();
                return true;
            }
            if (fieldLog != null && fieldLog.IsOpen)
            {
                fieldLog.Close();
                return true;
            }
            if (stationPanel != null && stationPanel.IsOpen)
            {
                stationPanel.Close();
                return true;
            }
            if (merchantPanel != null && merchantPanel.IsOpen)
            {
                merchantPanel.Close();
                return true;
            }
            if (restScreen != null && restScreen.IsOpen)
            {
                // Esc wakes the player, or puts the rest dial away (GL290).
                restScreen.Close();
                return true;
            }
            if (chestPanel != null && chestPanel.IsOpen)
            {
                chestPanel.Close();
                return true;
            }
            return false;
        }

        private void SetOpen(bool open)
        {
            IsOpen = open;
            IsAskingToClose = false;
            problem = null;
            saveName = null;
            CloseSettings();
            copiedUntil = 0f;
            // The game stops under the popup: the clock, stations and the player.
            Time.timeScale = open ? 0f : 1f;
            IsPaused = open;
            // GL584: no game hotkey works behind the popup. The input actions go off (and come back); Esc is read from the
            // keyboard here, so it still closes the popup, and CloseOpenScreen runs before it ever opens.
            if (open)
            {
                pausedInput.Suspend(player != null ? player.InputAsset : null);
            }
            else
            {
                pausedInput.Resume();
            }
            if (open)
            {
                cursorBefore = Cursor.lockState;
                cursorVisibleBefore = Cursor.visible;
            }
            if (player != null && player.isActiveAndEnabled)
            {
                player.IsInMenu = open;
            }
            else if (open)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                Cursor.lockState = cursorBefore;
                Cursor.visible = cursorVisibleBefore;
            }
        }

        private void OnEnable()
        {
            GuiHost.Add(this);
        }

        // In front of everything, the map screen and the arrival cutscene too: the close question must show (GL951).
        int IGuiDrawer.GuiDepth => -250;

        void IGuiDrawer.DrawGui()
        {
            GameUi.Apply();
            if (!IsOpen)
            {
                return;
            }
            CreateStyles();
            // Over the lab panel and the HUDs.

            // Lighter under the graphics popup, so a change to the field of view shows behind it.
            Color previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, SettingsPopupOpen ? 0.15f : 0.45f);
            GUI.DrawTexture(new Rect(0f, 0f, UiScale.Width, UiScale.Height), Texture2D.whiteTexture);
            GUI.color = previous;

            if (IsAskingToClose)
            {
                DrawConfirmClose();
            }
            else if (saveName != null)
            {
                DrawNaming();
            }
            else if (graphics != null)
            {
                BeginPopup(GraphicsSettingsPage.Width, GraphicsSettingsPage.Height);
                if (graphics.Draw(titleStyle, labelStyle, hintStyle, buttonStyle))
                {
                    graphics = null;
                }
                EndPopup();
            }
            else if (audioPage != null)
            {
                BeginPopup(AudioSettingsPage.Width, AudioSettingsPage.Height);
                if (audioPage.Draw(titleStyle, labelStyle, hintStyle, buttonStyle))
                {
                    audioPage = null;
                }
                EndPopup();
            }
            else if (controlsPage != null)
            {
                BeginPopup(ControlsSettingsPage.Width, ControlsSettingsPage.Height);
                if (controlsPage.Draw(titleStyle, labelStyle, hintStyle, buttonStyle))
                {
                    controlsPage = null;
                }
                EndPopup();
            }
            else if (settingsOpen)
            {
                DrawSettings();
            }
            else
            {
                DrawPaused();
            }
        }

        private bool SettingsPopupOpen => graphics != null || audioPage != null || controlsPage != null;

        private void CloseSettings()
        {
            settingsOpen = false;
            graphics = null;
            audioPage = null;
            controlsPage = null;
        }

        // Settings (GL977): Video, Audio and Controls, each opening its own popup, and Back to the pause popup.
        private void DrawSettings()
        {
            float height = 96f + 4 * (ButtonHeight + 10f) + 16f;
            BeginPopup(Width, height);
            GUILayout.Label("Settings", titleStyle);
            GUILayout.Space(8f);
            if (GameUi.LayoutButton("Video", buttonStyle, GUILayout.MinHeight(ButtonHeight)))
            {
                OpenGraphics();
            }
            GUILayout.Space(10f);
            if (GameUi.LayoutButton("Audio", buttonStyle, GUILayout.MinHeight(ButtonHeight)))
            {
                audioPage = new AudioSettingsPage();
            }
            GUILayout.Space(10f);
            if (GameUi.LayoutButton("Controls", buttonStyle, GUILayout.MinHeight(ButtonHeight)))
            {
                controlsPage = new ControlsSettingsPage();
            }
            GUILayout.Space(10f);
            if (GameUi.LayoutButton("Back", buttonStyle, GUILayout.MinHeight(ButtonHeight)))
            {
                settingsOpen = false;
            }
            EndPopup();
        }

        private void DrawPaused()
        {
            int buttonRows = host != null ? 4 : 3;
            // Copy Debug Info and its note under the menu buttons (GL976).
            const float CopyHeight = 30f;
            float height = 96f + buttonRows * (ButtonHeight + 10f) + 16f + CopyHeight + 34f;
            BeginPopup(Width, height);
            GUILayout.Label("Paused", titleStyle);
            GUILayout.Space(8f);
            if (GameUi.LayoutButton("Back", buttonStyle, GUILayout.MinHeight(ButtonHeight)))
            {
                SetOpen(false);
            }
            GUILayout.Space(10f);
            // Video, Audio and Controls behind one button (GL977).
            if (GameUi.LayoutButton("Settings", buttonStyle, GUILayout.MinHeight(ButtonHeight)))
            {
                settingsOpen = true;
            }
            GUILayout.Space(10f);
            if (host != null)
            {
                if (GameUi.LayoutButton("Save and Exit", buttonStyle, GUILayout.MinHeight(ButtonHeight)))
                {
                    StartNaming();
                }
                GUILayout.Space(10f);
            }
            if (GameUi.LayoutButton("Exit Without Saving", buttonStyle, GUILayout.MinHeight(ButtonHeight)))
            {
                Exit();
            }
            GUILayout.Space(16f);
            if (GameUi.LayoutButton("Copy Debug Info", hintButtonStyle, GUILayout.MinHeight(CopyHeight)))
            {
                GUIUtility.systemCopyBuffer = DebugInfoReport.Build(player != null ? player.transform : null);
                copiedUntil = Time.unscaledTime + 2.5f;
            }
            GUILayout.Label(Time.unscaledTime < copiedUntil ? "Copied to the clipboard" : " ", versionStyle);
            EndPopup();
            // The game's version just under the box (GL429), for playtest reports.
            float boxBottom = (UiScale.Height + height) * 0.5f;
            GUI.Label(new Rect(0f, boxBottom + 6f, UiScale.Width, 30f), BuildInfo.Version, versionStyle);
        }

        // The window's close button was pressed (GL926).
        private void DrawConfirmClose()
        {
            const string Question = "Close without saving?";
            // Sized to the question in the typeface (GL747: Uncial Antiqua is wide), so it never pushes the buttons out.
            var question = new GUIContent(Question);
            float width = Mathf.Max(Width, titleStyle.CalcSize(question).x + 64f);
            float titleHeight = titleStyle.CalcHeight(question, Mathf.Min(width, UiScale.Width - 32f) - 40f);
            float height = titleHeight + ButtonHeight + 64f;
            BeginPopup(width, height);
            GUILayout.Label(question, titleStyle);
            GUILayout.Space(16f);
            GUILayout.BeginHorizontal();
            if (GameUi.LayoutButton("Yes", buttonStyle, GUILayout.MinHeight(ButtonHeight)))
            {
                QuitGuard.Quit();
            }
            GUILayout.Space(10f);
            if (GameUi.LayoutButton("No", buttonStyle, GUILayout.MinHeight(ButtonHeight)))
            {
                StopAsking();
            }
            GUILayout.EndHorizontal();
            EndPopup();
        }

        // The save's name (GL207), filled in with the default: world, mode and the time.
        private void DrawNaming()
        {
            // Enter saves; read before the text field takes the key.
            Event current = Event.current;
            bool enter = current.type == EventType.KeyDown && (current.keyCode == KeyCode.Return || current.keyCode == KeyCode.KeypadEnter);

            int rows = Mathf.Min(existingSaves.Count, ListedRows);
            float listHeight = rows > 0 ? 26f + rows * ListRowHeight + 8f : 0f;
            float height = 96f + 22f + 50f + 40f + ButtonHeight + 28f + listHeight + (problem != null ? 60f : 0f);
            BeginPopup(NamingWidth, height);
            GUILayout.Label("Save game", titleStyle);
            GUILayout.Space(6f);
            GUILayout.Label("Save name", labelStyle);
            GUI.SetNextControlName(NameField);
            saveName = GUILayout.TextField(saveName, SaveNames.MaxLength, fieldStyle, GUILayout.Height(34f));
            if (focusName)
            {
                GUI.FocusControl(NameField);
                focusName = false;
            }
            string name = SaveNames.Clean(saveName);
            GUILayout.Label(name.Length == 0 ? "Empty: saved as " + host.DefaultSaveName
                : SaveSlots.Exists(name) ? "Replaces the save with this name." : " ", hintStyle);
            if (rows > 0)
            {
                GUILayout.Label("Or save over an existing save:", labelStyle);
                savesScroll = GUILayout.BeginScrollView(savesScroll, GUILayout.Height(rows * ListRowHeight + 4f));
                foreach (SaveEntry entry in existingSaves)
                {
                    if (GameUi.LayoutButton(entry.Name, buttonStyle, GUILayout.Height(ListRowHeight - 2f)))
                    {
                        saveName = entry.Name;
                    }
                }
                GUILayout.EndScrollView();
            }
            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            if (GameUi.LayoutButton("Cancel", buttonStyle, GUILayout.MinHeight(ButtonHeight)))
            {
                saveName = null;
                problem = null;
            }
            GUILayout.Space(10f);
            if (GameUi.LayoutButton("Save", buttonStyle, GUILayout.MinHeight(ButtonHeight)) || enter)
            {
                SaveAndExit();
            }
            GUILayout.EndHorizontal();
            if (problem != null)
            {
                GUILayout.Space(6f);
                GUILayout.Label("Couldn't save: " + problem, problemStyle);
            }
            EndPopup();
        }

        // A dark panel in the middle of the screen, with a layout area inside it (end it with EndPopup); it scrolls when the
        // window is too short for it (GL949).
        private void BeginPopup(float width, float height)
        {
            width = Mathf.Min(width, UiScale.Width - 32f);
            float needed = height - 24f;
            height = Mathf.Min(height, UiScale.Height - 16f);
            var area = new Rect((UiScale.Width - width) * 0.5f, (UiScale.Height - height) * 0.5f, width, height);
            InventoryGridGui.Panel(area);
            popupArea.Begin(new Rect(area.x + 20f, area.y + 12f, area.width - 40f, area.height - 24f), needed);
        }

        private void EndPopup()
        {
            popupArea.End();
        }

        private void OpenGraphics()
        {
            graphics = new GraphicsSettingsPage();
        }

        private void StartNaming()
        {
            if (host == null)
            {
                return;
            }
            saveName = host.DefaultSaveName;
            existingSaves = SaveSlots.List();
            savesScroll = Vector2.zero;
            focusName = true;
            problem = null;
        }

        private void SaveAndExit()
        {
            if (!host.Save(saveName, out string why))
            {
                problem = why;
                return;
            }
            Exit();
        }

        private void Exit()
        {
            // GL850: closed the whole way, not only IsOpen: IsPaused is static and outlives the scene, so it was still true in
            // the next game, where M (WorldMapScreen) did nothing until Esc opened and closed this popup once. This also turns the
            // input actions back on and restarts time.
            SetOpen(false);
            GameScenes.LoadMainMenu();
        }

        private void CreateStyles()
        {
            if (titleStyle != null)
            {
                return;
            }
            titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = GameUi.Font(22),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white },
            };
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = GameUi.Font(16) };
            hintButtonStyle = new GUIStyle(GUI.skin.button) { fontSize = GameUi.Font(13) };
            labelStyle = new GUIStyle(GUI.skin.label) { fontSize = GameUi.Font(14), normal = { textColor = Color.white } };
            hintStyle = new GUIStyle(GUI.skin.label) { fontSize = GameUi.Font(12), wordWrap = true, normal = { textColor = new Color(0.72f, 0.72f, 0.7f) } };
            fieldStyle = new GUIStyle(GUI.skin.textField) { fontSize = GameUi.Font(16), alignment = TextAnchor.MiddleLeft, padding = new RectOffset(8, 8, 4, 4) };
            problemStyle = new GUIStyle(GUI.skin.label) { wordWrap = true, normal = { textColor = new Color(1f, 0.6f, 0.5f) } };
            versionStyle = new GUIStyle(GUI.skin.label) { fontSize = GameUi.Font(12), alignment = TextAnchor.UpperCenter, normal = { textColor = new Color(0.85f, 0.85f, 0.82f) } };
        }
    }
}
