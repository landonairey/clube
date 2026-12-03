using System.Collections.Generic;
using UnityEngine;

namespace Clube.Core
{
    /// <summary>
    /// Which parts of a power network get power (GL982, DV2): power starts at every running source and passes from part to
    /// part where two meet. Two parts meet when they stand on neighbouring build cells (one cell apart along x or z, not
    /// diagonally, within <see cref="MaxStep"/> in height) and each reaches the other: a shaft or source reaches the cells at
    /// both ends of its axle, a machine every side. Machines take power but don't pass it on, so a grind wheel beside a
    /// second one doesn't drive it; a source passes power through its axle like a shaft.
    /// </summary>
    /// <remarks>
    /// Compares every pair of parts, fine for the tens a player lays; a cell lookup would take over if networks grow to
    /// hundreds of parts.
    /// </remarks>
    public static class PowerNetwork
    {
        /// <summary>Build cells are 1 m (GW1); parts stand on their centres.</summary>
        public const float CellSize = 1f;

        /// <summary>The most two meeting parts may differ in height, in metres: a wheel on a river bed meets a shaft on the bank.</summary>
        public const float MaxStep = 1.5f;

        // How far off a cell's centre a part may stand and still count as on it, in metres.
        private const float Slack = 0.3f;

        /// <summary>
        /// Fills <paramref name="powered"/> (one entry per node, resized as needed) with whether each part gets power.
        /// A running source is powered itself; a stopped one only when power reaches it from another source.
        /// </summary>
        public static void Solve(IReadOnlyList<PowerNode> nodes, List<bool> powered)
        {
            powered.Clear();
            var open = new Queue<int>();
            for (int i = 0; i < nodes.Count; i++)
            {
                bool start = nodes[i].Role == PowerRole.Source && nodes[i].Running;
                powered.Add(start);
                if (start)
                {
                    open.Enqueue(i);
                }
            }
            while (open.Count > 0)
            {
                int from = open.Dequeue();
                if (nodes[from].Role == PowerRole.Machine)
                {
                    continue;
                }
                for (int to = 0; to < nodes.Count; to++)
                {
                    if (!powered[to] && Meet(nodes[from], nodes[to]))
                    {
                        powered[to] = true;
                        open.Enqueue(to);
                    }
                }
            }
        }

        /// <summary>True when the two parts stand on neighbouring cells and each reaches the other.</summary>
        public static bool Meet(in PowerNode a, in PowerNode b)
        {
            Vector3 offset = b.Position - a.Position;
            if (Mathf.Abs(offset.y) > MaxStep)
            {
                return false;
            }
            var along = new Vector2(offset.x, offset.z);
            bool neighbours = (Mathf.Abs(Mathf.Abs(along.x) - CellSize) < Slack && Mathf.Abs(along.y) < Slack)
                || (Mathf.Abs(Mathf.Abs(along.y) - CellSize) < Slack && Mathf.Abs(along.x) < Slack);
            if (!neighbours)
            {
                return false;
            }
            Vector2 direction = along.normalized;
            return Reaches(a, direction) && Reaches(b, -direction);
        }

        // A machine takes power from any side; a shaft or source only along its axle, either end.
        private static bool Reaches(in PowerNode node, Vector2 direction)
        {
            return node.Role == PowerRole.Machine
                || Mathf.Abs(Vector2.Dot(node.Axis.normalized, direction)) > 0.9f;
        }
    }
}
