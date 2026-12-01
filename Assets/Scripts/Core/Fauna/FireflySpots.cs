using System.Collections.Generic;
using UnityEngine;

namespace Clube.Core
{
    /// <summary>
    /// Where fireflies gather (GL934): over the X,Z of the silver ore deposits below a piece of land. A deposit is an ore node
    /// (<see cref="OreField"/>) of the silver material whose centre lies inside the area; the fireflies hover over its centre's
    /// X,Z, at any depth. Read from the ore field's nodes (seeded, cached per cell), never by scanning voxels.
    /// </summary>
    public static class FireflySpots
    {
        /// <summary>
        /// Adds the X,Z of each node of <paramref name="silver"/> centred in <paramref name="area"/> (x, z) to
        /// <paramref name="spots"/>.
        /// </summary>
        public static void Collect(IReadOnlyList<OreNode> nodes, byte silver, Rect area, List<Vector2> spots)
        {
            for (int i = 0; i < nodes.Count; i++)
            {
                OreNode node = nodes[i];
                var at = new Vector2(node.Centre.x, node.Centre.z);
                if (node.Material == silver && area.Contains(at))
                {
                    spots.Add(at);
                }
            }
        }

        /// <summary>
        /// The silver deposits under a parcel's area, from the ore field; the area's whole height is searched (from
        /// <paramref name="bottom"/> to <paramref name="top"/>, world metres). <paramref name="scratch"/> is reused.
        /// </summary>
        public static void Collect(OreField ores, byte silver, Rect area, float bottom, float top, List<OreNode> scratch, List<Vector2> spots)
        {
            var box = new Bounds(
                new Vector3(area.center.x, (bottom + top) * 0.5f, area.center.y),
                new Vector3(area.width, Mathf.Max(0.01f, top - bottom), area.height));
            ores.CollectNodes(box, scratch);
            Collect(scratch, silver, area, spots);
        }
    }
}
