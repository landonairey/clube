using Clube.Core;
using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// Something the minimap's base layer stamps onto its outline canvas when it redraws (GL980): bushes, building
    /// footprints, town ground. The base map asks each source in turn; a new kind of thing on the map is a new source.
    /// </summary>
    public interface IMinimapFeatureSource
    {
        /// <summary>Stamps what lies in <see cref="MinimapFeatureCanvas.Area"/> (the world view's frame) onto the canvas.</summary>
        void Stamp(MinimapFeatureCanvas canvas, WorldView view);
    }
}
