using UnityEngine;

namespace Clube.Core
{
    /// <summary>
    /// Ground taken by something placed in generation that trees must keep off (GL974): large boulders
    /// (<see cref="BoulderField"/>). <see cref="TreeField"/> skips a tree whose trunk would stand on it. Main thread only.
    /// </summary>
    public interface IGroundFootprints
    {
        /// <summary>True when the point (x, z) lies on a footprint or within <paramref name="margin"/> metres of one.</summary>
        bool Covers(Vector2 point, float margin);
    }
}
