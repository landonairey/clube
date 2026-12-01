using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// The main menu's Labs page (GL938): one button per lab (<see cref="LabList"/>), the keys that work in them, and
    /// Back (also Esc). A lab opens through <see cref="GameScenes.LoadLab"/>, outside any game.
    /// </summary>
    public static class LabsPage
    {
        public enum Choice
        {
            None,
            Open,
            Back,
        }

        /// <summary>The height the page wants.</summary>
        public const float Height = 520f;

        private const string Keys =
            "F2 shows or hides the lab panel. Voxel and Chunk: Esc returns to this menu. " +
            "World and Infinite: P switches between flying and walking; Esc, then Exit Without Saving, returns.";

        /// <summary>Draws the page in an area; <paramref name="lab"/> is the lab chosen when it returns Open.</summary>
        public static Choice Draw(Rect area, MenuStyles styles, out GameMode lab)
        {
            Choice choice = Choice.None;
            lab = default;
            GUILayout.BeginArea(area);
            GUILayout.Label("Labs", styles.Heading);
            GUILayout.Space(14f);
            foreach (LabList.Entry entry in LabList.All)
            {
                if (GameUi.LayoutButton($"<b>{entry.Name}</b>\n<size=13>{entry.About}</size>", styles.ModeButton, GUILayout.MinHeight(52f)))
                {
                    lab = entry.Mode;
                    choice = Choice.Open;
                }
                GUILayout.Space(6f);
            }
            GUILayout.Label(Keys, styles.Caption);
            GUILayout.Space(14f);
            if (GameUi.LayoutButton("Back", styles.Button, GUILayout.MinHeight(46f)))
            {
                choice = Choice.Back;
            }
            GUILayout.EndArea();

            Event current = Event.current;
            if (current.type == EventType.KeyDown && current.keyCode == KeyCode.Escape)
            {
                choice = Choice.Back;
                current.Use();
            }
            return choice;
        }
    }
}
