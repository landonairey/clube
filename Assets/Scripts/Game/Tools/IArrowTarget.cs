using Clube.Core;
using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// Something a flying arrow hurts (GL905): an animal. An <see cref="ArrowFlight"/> that hits a collider with one of
    /// these above it hands it the arrow; anything else (ground, a villager, a wall) just stops the arrow, unhurt.
    /// </summary>
    public interface IArrowTarget
    {
        /// <summary>False once an arrow would do nothing to it (it is dead).</summary>
        bool CanBeShot { get; }

        /// <summary>An arrow's hit, flying from a place in the scene; true when it killed.</summary>
        bool TakeArrow(ArrowDefinition arrow, Vector3 from);
    }
}
