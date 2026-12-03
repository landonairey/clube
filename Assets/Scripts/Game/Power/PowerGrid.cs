using System.Collections.Generic;
using Clube.Core;
using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// Every <see cref="PowerPart"/> in the scene, and which of them get power (GL982): the parts' nodes go through
    /// <see cref="PowerNetwork.Solve"/> a few times a second, and at once when a part is placed or picked up. Parts call
    /// <see cref="Tick"/> each frame; the first call in a frame that is due solves for all.
    /// </summary>
    public static class PowerGrid
    {
        /// <summary>Seconds between solves while nothing is placed or picked up: a wheel stopping is noticed this late.</summary>
        public const float Interval = 0.25f;

        private static readonly List<PowerPart> parts = new List<PowerPart>();
        private static readonly List<PowerNode> nodes = new List<PowerNode>();
        private static readonly List<bool> powered = new List<bool>();
        private static float nextSolve;
        private static bool changed;

        /// <summary>The parts in the scene.</summary>
        public static IReadOnlyList<PowerPart> Parts => parts;

        internal static void Add(PowerPart part)
        {
            if (!parts.Contains(part))
            {
                parts.Add(part);
            }
            changed = true;
        }

        internal static void Remove(PowerPart part)
        {
            parts.Remove(part);
            changed = true;
        }

        /// <summary>Solves again on the next tick, not waiting for the interval.</summary>
        public static void MarkChanged()
        {
            changed = true;
        }

        /// <summary>Solves when a part came or went, or <see cref="Interval"/> has passed since the last solve.</summary>
        public static void Tick(float now)
        {
            if (!changed && now < nextSolve)
            {
                return;
            }
            changed = false;
            nextSolve = now + Interval;
            nodes.Clear();
            foreach (PowerPart part in parts)
            {
                nodes.Add(part.Node);
            }
            PowerNetwork.Solve(nodes, powered);
            for (int i = 0; i < parts.Count; i++)
            {
                parts[i].SetPowered(powered[i]);
            }
        }

        // Entering Play mode without a domain reload keeps statics: start empty.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            parts.Clear();
            nextSolve = 0f;
            changed = false;
        }
    }
}
