using System.Collections.Generic;
using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// GL981: the minimap's moving sprites: every enabled <see cref="MinimapBlip"/> within the map's reach, as a marker of
    /// its kind turned the way it faces. Only blips near the player are turned into markers, and at most
    /// <see cref="MostShown"/> a frame.
    /// </summary>
    public sealed class MinimapBlips : IMinimapMarkerSource
    {
        /// <summary>The most sprites drawn at once.</summary>
        public const int MostShown = 160;

        public void CollectMarkers(Vector3 centre, float radius, List<MinimapMarker> into)
        {
            float reach = radius * radius;
            IReadOnlyList<MinimapBlip> blips = MinimapBlip.Active;
            int added = 0;
            for (int i = 0; i < blips.Count && added < MostShown; i++)
            {
                MinimapBlip blip = blips[i];
                MinimapSpriteKind kind = blip.Kind;
                if (kind == null)
                {
                    continue;
                }
                Transform body = blip.transform;
                Vector3 at = body.position;
                float dx = at.x - centre.x, dz = at.z - centre.z;
                if (dx * dx + dz * dz > reach)
                {
                    continue;
                }
                into.Add(new MinimapMarker
                {
                    Position = at,
                    Icon = kind.Icon,
                    Colour = kind.Colour,
                    Size = blip.Size > 0f ? blip.Size : kind.Size,
                    Turns = kind.Turns,
                    Yaw = body.eulerAngles.y,
                });
                added++;
            }
        }
    }
}
