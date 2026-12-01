using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// Where the top-left corner of the screen is taken (GL216): a box drawn there (the lab HUD) reports its bottom
    /// each frame, and what goes under it (<see cref="QuestHud"/>) starts below. Without a report in the last frame,
    /// the corner is free.
    /// </summary>
    public static class HudLayout
    {
        private const float Margin = 10f;

        private static float reportedBottom;
        private static int reportedFrame = -10;
        private static float previousBottom;

        /// <summary>Reports a box drawn in the top-left corner, down to <paramref name="bottom"/> in GUI pixels.</summary>
        public static void ReportTopLeft(float bottom)
        {
            if (reportedFrame != Time.frameCount)
            {
                // Keep last frame's whole stack: boxes report in any order, and one read mid-frame sees only some (GL461).
                previousBottom = reportedFrame == Time.frameCount - 1 ? reportedBottom : 0f;
                reportedBottom = 0f;
                reportedFrame = Time.frameCount;
            }
            reportedBottom = Mathf.Max(reportedBottom, bottom);
        }

        private static float minimapBottom;
        private static int minimapFrame = -10;

        /// <summary>The minimap, first in the corner (GL461), reports its bottom; the lab HUD box starts under it.</summary>
        public static void ReportMinimap(float bottom)
        {
            minimapBottom = bottom;
            minimapFrame = Time.frameCount;
            ReportTopLeft(bottom);
        }

        /// <summary>Where the lab HUD box starts: under the minimap when it showed this frame or the last.</summary>
        public static float BelowMinimap => Time.frameCount - minimapFrame <= 1 ? minimapBottom + 6f : Margin;

        private static float topRightBottom;
        private static int topRightFrame = -10;
        private static Vector2 bottomRightCorner;
        private static int bottomRightFrame = -10;
        private static float bottomBandTop;
        private static int bottomBandFrame = -10;

        /// <summary>The box in the top-right corner (the skills) reports its bottom each frame it shows (GL937).</summary>
        public static void ReportTopRight(float bottom)
        {
            topRightBottom = bottom;
            topRightFrame = Time.frameCount;
        }

        /// <summary>
        /// The block in the bottom-right corner (the hands and coins) reports its top-left corner each frame it shows (GL937).
        /// </summary>
        public static void ReportBottomRight(float left, float top)
        {
            bottomRightCorner = new Vector2(left, top);
            bottomRightFrame = Time.frameCount;
        }

        /// <summary>
        /// The band along the bottom (the grid inventory's hotbar, its item name and the coins over it) reports its top each
        /// frame it shows (GL937), so the right side's free space stops above it.
        /// </summary>
        public static void ReportBottomBand(float top)
        {
            bottomBandTop = top;
            bottomBandFrame = Time.frameCount;
        }

        /// <summary>Where the right side's free space starts: under the top-right box, when it showed this frame or the last.</summary>
        public static float TopRightFree => Time.frameCount - topRightFrame <= 1 ? topRightBottom + 6f : Margin;

        /// <summary>
        /// The free space on the right, between the top-right box and the bottom of the window, left of the bottom-right
        /// block (GL937): the key list goes here, clear of the skills, hands and coins.
        /// </summary>
        public static Rect RightFree
        {
            get
            {
                float right = Time.frameCount - bottomRightFrame <= 1 ? bottomRightCorner.x - 6f : UiScale.Width - Margin;
                float top = TopRightFree;
                float bottom = Time.frameCount - bottomBandFrame <= 1 ? bottomBandTop - 6f : UiScale.Height - Margin;
                return new Rect(0f, top, right, Mathf.Max(0f, bottom - top));
            }
        }

        /// <summary>Where the next thing in the top-left corner starts: under what was reported this frame or the last.</summary>
        public static float TopLeftFree
        {
            get
            {
                float bottom = Time.frameCount - reportedFrame <= 1 ? reportedBottom : 0f;
                if (reportedFrame == Time.frameCount)
                {
                    bottom = Mathf.Max(bottom, previousBottom);
                }
                return bottom > 0f ? bottom + 6f : Margin;
            }
        }
    }
}
