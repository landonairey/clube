using System.Collections.Generic;
using Clube.Core;
using UnityEngine;

namespace Clube.Game
{
    /// <summary>The bushes and reed clumps drawn round the player (<see cref="BushScatter"/>), as small rings (GL980).</summary>
    public sealed class BushMapFeatures : IMinimapFeatureSource
    {
        private readonly List<Bush> found = new List<Bush>();

        public void Stamp(MinimapFeatureCanvas canvas, WorldView view)
        {
            BushScatter bushes = view.GetComponent<BushScatter>();
            if (bushes == null)
            {
                return;
            }
            // Bushes are kept in world space; the canvas is in the view's frame.
            Rect area = canvas.Area;
            Vector3 low = view.transform.TransformPoint(new Vector3(area.xMin, 0f, area.yMin));
            Vector3 high = view.transform.TransformPoint(new Vector3(area.xMax, 0f, area.yMax));
            found.Clear();
            bushes.CollectBushes(Rect.MinMaxRect(Mathf.Min(low.x, high.x), Mathf.Min(low.z, high.z), Mathf.Max(low.x, high.x), Mathf.Max(low.z, high.z)), found);
            foreach (Bush bush in found)
            {
                Vector3 local = view.transform.InverseTransformPoint(bush.Position);
                canvas.StampDisc(new Vector2(local.x, local.z), Mathf.Max(0.5f, bush.Radius), MapFeature.Bush);
            }
        }
    }
}
