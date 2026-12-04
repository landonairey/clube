using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Clube.Game
{
    /// <summary>One thing to draw on the minimap this frame (GL980, for GL981's moving sprites).</summary>
    public struct MinimapMarker
    {
        /// <summary>Where it is, in world space.</summary>
        public Vector3 Position;

        /// <summary>Its picture; null draws a plain square of <see cref="Colour"/>.</summary>
        public Texture Icon;

        /// <summary>The picture's tint (or the square's colour).</summary>
        public Color Colour;

        /// <summary>Its size on the map in UI units.</summary>
        public float Size;

        /// <summary>
        /// True to turn the picture with the way it faces (<see cref="Yaw"/>, world degrees about y), as a boat or a
        /// wagon would; false keeps it upright on screen.
        /// </summary>
        public bool Turns;

        /// <summary>Its heading about y in world degrees, when <see cref="Turns"/>.</summary>
        public float Yaw;
    }

    /// <summary>Something that has markers to show on the minimap (people, wagons, boats, animals: GL981).</summary>
    public interface IMinimapMarkerSource
    {
        /// <summary>Adds its markers within <paramref name="radius"/> metres of <paramref name="centre"/> (world space).</summary>
        void CollectMarkers(Vector3 centre, float radius, List<MinimapMarker> into);
    }

    /// <summary>
    /// The minimap's marker layer (GL980): over the sketched base map and under the player's arrow, it draws each frame
    /// what its <see cref="IMinimapMarkerSource"/>s report, placed where they are as the map turns, from a pool of
    /// pictures. Markers past the map's edge are not drawn (the quest marker and waypoint keep their own rim rules).
    /// </summary>
    public sealed class MinimapMarkerLayer
    {
        private readonly RectTransform root;
        private readonly List<IMinimapMarkerSource> sources = new List<IMinimapMarkerSource>();
        private readonly List<MinimapMarker> markers = new List<MinimapMarker>();
        private readonly List<RawImage> pool = new List<RawImage>();
        private int shown;

        public MinimapMarkerLayer(RectTransform root)
        {
            this.root = root;
        }

        /// <summary>How many markers were drawn last frame.</summary>
        public int Count => shown;

        /// <summary>Starts drawing a source's markers; adding one twice does nothing.</summary>
        public void Add(IMinimapMarkerSource source)
        {
            if (source != null && !sources.Contains(source))
            {
                sources.Add(source);
            }
        }

        /// <summary>Stops drawing a source's markers.</summary>
        public void Remove(IMinimapMarkerSource source)
        {
            sources.Remove(source);
        }

        /// <param name="toMap">A world position to the map's pixels from its middle (x right, y up), turned as the map is.</param>
        /// <param name="mapYaw">The map's turn: the player's heading in world degrees.</param>
        internal void Draw(Vector3 centre, float radius, float halfSize, float mapYaw, Func<Vector3, Vector2> toMap)
        {
            markers.Clear();
            for (int i = sources.Count - 1; i >= 0; i--)
            {
                // A source destroyed without removing itself.
                if (sources[i] == null || (sources[i] is UnityEngine.Object unityObject && unityObject == null))
                {
                    sources.RemoveAt(i);
                    continue;
                }
                sources[i].CollectMarkers(centre, radius, markers);
            }
            int used = 0;
            foreach (MinimapMarker marker in markers)
            {
                Vector2 at = toMap(marker.Position);
                float edge = halfSize - marker.Size * 0.5f;
                if (Mathf.Abs(at.x) > edge || Mathf.Abs(at.y) > edge)
                {
                    continue;
                }
                RawImage image = Take(used++);
                image.texture = marker.Icon != null ? marker.Icon : Texture2D.whiteTexture;
                image.color = marker.Colour.a > 0f ? marker.Colour : Color.white;
                RectTransform rect = image.rectTransform;
                rect.anchoredPosition = new Vector2(halfSize + at.x, -(halfSize - at.y));
                rect.sizeDelta = Vector2.one * Mathf.Max(2f, marker.Size);
                // The map turns by the player's heading; a heading of the same turns the picture up.
                rect.localRotation = marker.Turns ? Quaternion.Euler(0f, 0f, mapYaw - marker.Yaw) : Quaternion.identity;
            }
            for (int i = used; i < shown; i++)
            {
                HudCanvas.SetShown(pool[i].gameObject, false);
            }
            shown = used;
        }

        private RawImage Take(int index)
        {
            if (index >= pool.Count)
            {
                RawImage image = HudCanvas.Picture(root, "Marker");
                image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(0f, 1f);
                image.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                image.raycastTarget = false;
                pool.Add(image);
            }
            HudCanvas.SetShown(pool[index].gameObject, true);
            return pool[index];
        }
    }
}
