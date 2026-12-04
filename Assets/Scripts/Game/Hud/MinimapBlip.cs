using System.Collections.Generic;
using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// GL981: marks a moving thing (a villager, a cart, a boat, an animal) to be drawn on the minimap as a sprite of its
    /// <see cref="Kind"/>, where its transform is and turned the way it faces. Enabled blips are listed in
    /// <see cref="Active"/>, which <see cref="MinimapBlips"/> reads each frame.
    /// </summary>
    public sealed class MinimapBlip : MonoBehaviour
    {
        private static readonly List<MinimapBlip> active = new List<MinimapBlip>();

        /// <summary>The blips enabled now.</summary>
        public static IReadOnlyList<MinimapBlip> Active => active;

        /// <summary>What it is drawn as.</summary>
        public MinimapSpriteKind Kind { get; set; }

        /// <summary>Its size on the map in UI units; 0 uses the kind's.</summary>
        public float Size { get; set; }

        /// <summary>Marks <paramref name="body"/> to be drawn as <paramref name="kind"/>.</summary>
        public static MinimapBlip Mark(GameObject body, MinimapSpriteKind kind, float size = 0f)
        {
            MinimapBlip blip = body.GetComponent<MinimapBlip>();
            if (blip == null)
            {
                blip = body.AddComponent<MinimapBlip>();
            }
            blip.Kind = kind;
            blip.Size = size;
            return blip;
        }

        // Play mode entered without a domain reload keeps statics.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ClearOnLoad()
        {
            active.Clear();
        }

        private void OnEnable()
        {
            active.Add(this);
        }

        private void OnDisable()
        {
            active.Remove(this);
        }
    }
}
