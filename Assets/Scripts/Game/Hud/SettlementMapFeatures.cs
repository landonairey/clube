using Clube.Core;
using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// The bounded map's settlements near the player (GL980): each laid-out settlement's buildings as footprints, and
    /// its town ground (inside its wall, or its terraces when it has none) for the town outline. Settlements not laid
    /// out yet are skipped, not laid out for the map.
    /// </summary>
    public sealed class SettlementMapFeatures : IMinimapFeatureSource
    {
        public void Stamp(MinimapFeatureCanvas canvas, WorldView view)
        {
            MapSession session = MapSession.Current;
            if (session == null || !session.IsReady || session.Plan == null || session.WorldView != view)
            {
                return;
            }
            MapSettlements settlements = session.GetComponent<MapSettlements>();
            if (settlements == null)
            {
                return;
            }
            Rect area = canvas.Area;
            for (int i = 0; i < session.Plan.Settlements.Count; i++)
            {
                SettlementSite site = settlements.LaidSiteIfAny(i);
                if (site == null || !site.Bounds.Overlaps(area))
                {
                    continue;
                }
                if (site.Wall.Count >= 3)
                {
                    canvas.StampTown(site.Wall);
                }
                else
                {
                    foreach (SettlementTerrace terrace in site.Terraces)
                    {
                        canvas.StampTown(terrace.Area);
                    }
                }
                foreach (SettlementBuilding building in site.Buildings)
                {
                    canvas.StampBox(building.Centre, new Vector2(building.Width, building.Depth), building.Yaw, MapFeature.Building);
                }
            }
        }
    }
}
