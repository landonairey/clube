using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// A GUILayout area that gets a scroll bar when what's laid out in it is taller than the area (GL949), so a menu that
    /// doesn't fit the window at a large UI scale never cuts off its bottom options. One per menu page, kept between frames
    /// for the scroll position; call <see cref="Begin"/> and <see cref="End"/> round the page's layout, as
    /// <c>GUILayout.BeginArea</c> and <c>EndArea</c>.
    /// </summary>
    public sealed class ScrollingArea
    {
        private Vector2 scroll;
        private bool scrolling;

        /// <summary>Starts the area; <paramref name="contentHeight"/> is the height the page needs, in UI units.</summary>
        public void Begin(Rect area, float contentHeight)
        {
            GUILayout.BeginArea(area);
            scrolling = contentHeight > area.height + 0.5f;
            if (scrolling)
            {
                scroll = GUILayout.BeginScrollView(scroll, false, true);
            }
            else
            {
                scroll = Vector2.zero;
            }
        }

        /// <summary>Ends the area started by <see cref="Begin"/>.</summary>
        public void End()
        {
            if (scrolling)
            {
                GUILayout.EndScrollView();
            }
            GUILayout.EndArea();
        }
    }
}
