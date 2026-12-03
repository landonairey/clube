using Clube.Core;
using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// A rule a placeable's prefab sets on where it may go (GL982: a water wheel only in running river water). Components
    /// with it on the prefab are asked by <see cref="PlayerBuilder"/> on the prefab asset itself, so a rule reads only its
    /// own settings and the world, and changes nothing.
    /// </summary>
    public interface IPlacementRule
    {
        /// <summary>Why the object can't stand at that place and turn, shown as the build hint; null when it can.</summary>
        string Refusal(WorldView world, Vector3 position, Quaternion rotation);
    }
}
