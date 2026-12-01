using System.Collections.Generic;
using Clube.Core;
using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// The demo's main menu (GL201, GL202), the first scene of the exe: a splash of the world with the title,
    /// New, Load, Labs, Settings and Exit, and the build's version in the corner (<see cref="BuildInfo"/>). New opens
    /// the new-game page (<see cref="NewGamePage"/>); Load opens the list of saved games (<see cref="LoadGamePage"/>,
    /// GL208), and is greyed out without any; Labs opens the lab scenes (<see cref="LabsPage"/>, GL938). Drawn with IMGUI like the rest of the game's screens, and sized
    /// to fit small windows.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        private const float ColumnWidth = 300f;

        // GL788: the save list is 2.5 times the other pages, so a long save name reads in full.
        private const float LoadPageWidth = 1150f;

        [Tooltip("The World mode's config: its seed is the new-game page's starting seed.")]
        [SerializeField]
        private WorldConfig worldConfig;

        [Tooltip("The picture behind the menu; a plain colour without one.")]
        [SerializeField]
        private Texture2D splash;

        [Tooltip("The bounded map's world config: the new-game page previews its map for the seed typed (GL636). None: no preview.")]
        [SerializeField]
        private WorldConfig mapConfig;

        [Tooltip("The cut-open parcel behind the menu (GL480); the splash shows without one.")]
        [SerializeField]
        private MenuDiorama diorama;

        [SerializeField]
        private string title = "Fossa Terra";

        [SerializeField]
        private string subtitle = "Extract, Refine, Craft, Build your World";

        private MenuStyles styles;

        // The settings pages' layout area, scrolling when the window is too short for a page (GL949).
        private readonly ScrollingArea settingsArea = new ScrollingArea();
        private readonly SideShade shade = new SideShade(new Color(0.04f, 0.05f, 0.06f, 0.78f));
        private NewGamePage newGame;
        private MapPreview mapPreview;
        private LoadGamePage loadGame;
        private bool labsOpen;
        private bool settingsOpen;
        private GraphicsSettingsPage graphics;
        private AudioSettingsPage audioPage;
        private List<SaveEntry> saves;
        private string problem;
        private int vSyncBefore;
        private int targetFrameRateBefore;

        private void Awake()
        {
            // Back from a game: nothing stopped, the cursor free.
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            GameSession.End();
            saves = SaveSlots.List();
            // Never unlimited here: an idle menu drawn as fast as it can kept a quarter of the CPU busy (GL209).
            vSyncBefore = QualitySettings.vSyncCount;
            targetFrameRateBefore = Application.targetFrameRate;
            GraphicsSettings.ApplyFrameRate(inMenu: true);
        }

        private void OnDestroy()
        {
            mapPreview?.Dispose();
            shade.Dispose();
            if (Application.isEditor)
            {
                // Runtime changes to the quality settings can stick in the Editor: put them back.
                QualitySettings.vSyncCount = vSyncBefore;
                Application.targetFrameRate = targetFrameRateBefore;
            }
        }

        private void OnGUI()
        {
            GameUi.Apply();
            styles ??= new MenuStyles();
            DrawBackground();

            float width = Mathf.Min(UiScale.Width - 32f, settingsOpen ? 640f : labsOpen ? 520f : newGame != null ? 460f : loadGame != null ? LoadPageWidth : 520f);
            // Beside the diorama (GL480): the column on the left, the cut-open parcel on the right.
            float left = HasDiorama ? Mathf.Max(28f, UiScale.Width * 0.07f) : (UiScale.Width - width) * 0.5f;
            var column = new Rect(left, 16f, width, UiScale.Height - 48f);
            if (newGame != null)
            {
                DrawNewGame(column);
            }
            else if (settingsOpen)
            {
                DrawSettings(column);
            }
            else if (loadGame != null)
            {
                DrawLoadGame(column);
            }
            else if (labsOpen)
            {
                DrawLabs(column);
            }
            else
            {
                DrawTitle(column);
            }
            GUI.Label(new Rect(16f, UiScale.Height - 30f, UiScale.Width - 32f, 28f), BuildInfo.Version, styles.Corner);
        }

        private void DrawTitle(Rect column)
        {
            if (!HasDiorama)
            {
                Shade(new Rect(column.x - 12f, column.y + column.height * 0.5f - 255f, column.width + 24f, 510f));
            }
            GUILayout.BeginArea(column);
            GUILayout.FlexibleSpace();
            GUILayout.Label(title, styles.Title);
            GUILayout.Label(subtitle, styles.Subtitle);
            GUILayout.Space(36f);

            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            GUILayout.BeginVertical(GUILayout.Width(Mathf.Min(ColumnWidth, column.width)));
            if (GameUi.LayoutButton("New", styles.Button, GUILayout.MinHeight(48f)))
            {
                OpenNewGame();
            }
            GUILayout.Space(10f);
            bool wasEnabled = GUI.enabled;
            GUI.enabled = saves.Count > 0;
            if (GameUi.LayoutButton("Load", styles.Button, GUILayout.MinHeight(48f)))
            {
                OpenLoadGame();
            }
            GUI.enabled = wasEnabled;
            GUILayout.Label(SavesCaption(), styles.Caption);
            GUILayout.Space(10f);
            if (GameUi.LayoutButton("Labs", styles.Button, GUILayout.MinHeight(48f)))
            {
                labsOpen = true;
            }
            GUILayout.Space(10f);
            if (GameUi.LayoutButton("Settings", styles.Button, GUILayout.MinHeight(48f)))
            {
                settingsOpen = true;
            }
            GUILayout.Space(10f);
            if (GameUi.LayoutButton("Exit", styles.Button, GUILayout.MinHeight(48f)))
            {
                GameScenes.Quit();
            }
            GUILayout.EndVertical();
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.FlexibleSpace();
            GUILayout.EndArea();
        }

        // GL746: Settings off the title: Video and Audio, the same pages the pause popup opens.
        private void DrawSettings(Rect column)
        {
            if (graphics != null)
            {
                Rect page = Page(column, GraphicsSettingsPage.Height);
                settingsArea.Begin(Inside(page), GraphicsSettingsPage.Height - 32f);
                if (graphics.Draw(styles.Heading, styles.Label, styles.Caption, styles.Button))
                {
                    graphics = null;
                }
                settingsArea.End();
                return;
            }
            if (audioPage != null)
            {
                Rect page = Page(column, AudioSettingsPage.Height + 40f);
                settingsArea.Begin(Inside(page), AudioSettingsPage.Height + 40f - 32f);
                if (audioPage.Draw(styles.Heading, styles.Label, styles.Caption, styles.Button))
                {
                    audioPage = null;
                }
                settingsArea.End();
                return;
            }
            Rect panel = Page(column, 330f);
            settingsArea.Begin(Inside(panel), 330f - 32f);
            GUILayout.Label("Settings", styles.Heading);
            GUILayout.Space(14f);
            if (GameUi.LayoutButton("Video", styles.Button, GUILayout.MinHeight(48f)))
            {
                graphics = new GraphicsSettingsPage();
            }
            GUILayout.Space(10f);
            if (GameUi.LayoutButton("Audio", styles.Button, GUILayout.MinHeight(48f)))
            {
                audioPage = new AudioSettingsPage();
            }
            GUILayout.Space(10f);
            if (GameUi.LayoutButton("Back", styles.Button, GUILayout.MinHeight(48f)))
            {
                settingsOpen = false;
            }
            settingsArea.End();
        }

        private void DrawNewGame(Rect column)
        {
            Rect panel = Page(column, NewGamePage.Height);
            switch (newGame.Draw(Inside(panel), styles))
            {
                case NewGamePage.Choice.Back:
                    newGame = null;
                    break;
                case NewGamePage.Choice.Start:
                    GameSession.StartNew(newGame.Mode, newGame.Seed, newGame.WorldName, newGame.WithTutorial);
                    GameScenes.LoadGame();
                    break;
            }
            DrawMapPreview(panel);
        }

        // The seed's map as contour lines (GL636), beside the page.
        private void DrawMapPreview(Rect panel)
        {
            if (newGame == null || !newGame.IsDemo || mapConfig == null)
            {
                return;
            }
            float side = Mathf.Min(520f, UiScale.Width - panel.xMax - 40f, UiScale.Height - 120f);
            if (side < 160f)
            {
                return;
            }
            mapPreview ??= new MapPreview(mapConfig);
            Texture2D picture = mapPreview.For(newGame.Seed);
            var frame = new Rect(panel.xMax + 20f, panel.center.y - (side + 44f) * 0.5f, side + 24f, side + 56f);
            Shade(frame);
            GUI.Label(new Rect(frame.x, frame.y + 6f, frame.width, 22f), "The map this seed makes", styles.Caption);
            if (picture != null)
            {
                GUI.DrawTexture(new Rect(frame.x + 12f, frame.y + 32f, side, side), picture);
            }
        }

        private void DrawLoadGame(Rect column)
        {
            Rect panel = Page(column, 620f);
            LoadGamePage.Choice choice = loadGame.Draw(Inside(panel), styles);
            if (problem != null)
            {
                GUI.Label(new Rect(panel.x, panel.yMax + 4f, panel.width, 40f), problem, styles.Caption);
            }
            switch (choice)
            {
                case LoadGamePage.Choice.Back:
                    loadGame = null;
                    problem = null;
                    break;
                case LoadGamePage.Choice.Load:
                    Load(loadGame.Selected);
                    break;
            }
        }

        private void DrawLabs(Rect column)
        {
            Rect panel = Page(column, LabsPage.Height);
            switch (LabsPage.Draw(Inside(panel), styles, out GameMode lab))
            {
                case LabsPage.Choice.Back:
                    labsOpen = false;
                    break;
                case LabsPage.Choice.Open:
                    labsOpen = false;
                    GameScenes.LoadLab(lab);
                    break;
            }
        }

        private void OpenNewGame()
        {
            newGame = new NewGamePage(worldConfig != null ? worldConfig.Terrain.Seed : 1);
        }

        private void OpenLoadGame()
        {
            saves = SaveSlots.List();
            loadGame = new LoadGamePage(saves);
            problem = null;
        }

        private void Load(SaveEntry entry)
        {
            if (entry == null)
            {
                return;
            }
            GameSave loaded = SaveSlots.Read(entry.Path, out string why);
            if (loaded == null)
            {
                problem = "Couldn't load the save: " + why;
                return;
            }
            GameSession.StartLoaded(loaded);
            GameScenes.LoadGame();
        }

        private string SavesCaption()
        {
            if (saves.Count == 0)
            {
                return "No saved game yet";
            }
            return saves.Count == 1 ? "1 saved game" : $"{saves.Count} saved games";
        }

        // A shaded page in the middle of the column, as tall as it wants or as the window allows.
        private Rect Page(Rect column, float height)
        {
            height = Mathf.Min(height, column.height);
            var panel = new Rect(column.x - 12f, column.y + (column.height - height) * 0.5f, column.width + 24f, height);
            Shade(panel);
            return panel;
        }

        private static Rect Inside(Rect panel)
        {
            return new Rect(panel.x + 24f, panel.y + 16f, panel.width - 48f, panel.height - 32f);
        }

        private bool HasDiorama => diorama != null && diorama.isActiveAndEnabled;

        private void DrawBackground()
        {
            var screen = new Rect(0f, 0f, UiScale.Width, UiScale.Height);
            if (HasDiorama)
            {
                // The diorama is the picture: only a shade fading in from the left, under the column.
                float reach = Mathf.Min(UiScale.Width, Mathf.Max(620f, UiScale.Width * 0.48f));
                shade.Draw(new Rect(0f, 0f, reach, UiScale.Height));
                return;
            }
            if (splash != null)
            {
                GUI.DrawTexture(screen, splash, ScaleMode.ScaleAndCrop);
            }
            else
            {
                Color previous = GUI.color;
                GUI.color = new Color(0.1f, 0.12f, 0.14f);
                GUI.DrawTexture(screen, Texture2D.whiteTexture);
                GUI.color = previous;
            }
            // A little darker all over, so the text reads.
            Color before = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.35f);
            GUI.DrawTexture(screen, Texture2D.whiteTexture);
            GUI.color = before;
        }

        // A darker panel behind text, so it reads over the picture.
        private static void Shade(Rect panel)
        {
            Color previous = GUI.color;
            GUI.color = new Color(0.05f, 0.06f, 0.07f, 0.72f);
            GUI.DrawTexture(panel, Texture2D.whiteTexture);
            GUI.color = previous;
        }
    }
}
