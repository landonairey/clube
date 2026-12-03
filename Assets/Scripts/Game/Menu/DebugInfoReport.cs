using System.Globalization;
using System.Text;
using Clube.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Clube.Game
{
    /// <summary>
    /// The pause menu's Copy Debug Info text (GL976): the build version, the world seed, the player's position and the
    /// game clock, plain text, one per line, for pasting into a bug report.
    /// </summary>
    public static class DebugInfoReport
    {
        /// <summary>The report for the running game; the player may be null (a scene without one).</summary>
        public static string Build(Transform player)
        {
            CultureInfo culture = CultureInfo.InvariantCulture;
            var text = new StringBuilder();
            text.Append("Build: ").Append(BuildInfo.Version).Append('\n');
            text.Append("Seed: ").Append(Seed()).Append('\n');
            if (player != null)
            {
                Vector3 p = player.position;
                text.Append("Position: ").Append(string.Format(culture, "{0:0.0}, {1:0.0}, {2:0.0}", p.x, p.y, p.z)).Append('\n');
            }
            else
            {
                text.Append("Position: no player\n");
            }
            DayNightCycle sky = Object.FindAnyObjectByType<DayNightCycle>();
            text.Append("Game clock: ")
                .Append(sky != null ? $"Day {sky.Day}, {GraphicsSettings.ClockTime(sky.ClockHour)}" : "no clock")
                .Append('\n');
            text.Append("Scene: ").Append(SceneManager.GetActiveScene().name);
            return text.ToString();
        }

        private static string Seed()
        {
            if (GameSession.IsActive)
            {
                return GameSession.Seed.ToString(CultureInfo.InvariantCulture);
            }
            // Played straight from the Editor: the scene's world config has the seed.
            WorldView world = Object.FindAnyObjectByType<WorldView>();
            return world != null && world.Config != null ? world.Config.Terrain.Seed.ToString(CultureInfo.InvariantCulture) : "unknown";
        }
    }
}
