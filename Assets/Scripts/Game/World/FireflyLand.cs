using System.Collections.Generic;
using Clube.Core;
using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// The parcels fireflies come to (GL934): a flute played for a few seconds (<see cref="PlayerFlute"/>) marks the parcel
    /// the player stands on, and from then on <see cref="Fireflies"/> gather there every night, over its silver ore. Saved in
    /// the save's named values (<see cref="ISavedValues"/>). Parcels are the player's land grid (<see cref="PlayerParcels"/>),
    /// or the same 8-chunk grid where a scene has none. Added to the player by <see cref="PlayerController"/>.
    /// </summary>
    public class FireflyLand : MonoBehaviour, ISavedValues
    {
        private const string Key = "fireflies.parcels";

        // A parcel's width where the scene has no land grid: PlayerParcels' default 8 chunks of 4 m.
        private const float FallbackSize = 32f;

        private PlayerParcels parcels;

        /// <summary>The marked parcels.</summary>
        public FireflyParcels Marked { get; } = new FireflyParcels();

        /// <summary>Width of a parcel in metres.</summary>
        public float ParcelSize => parcels != null && parcels.Parcels != null ? parcels.Parcels.Size : FallbackSize;

        private void Awake()
        {
            parcels = GetComponent<PlayerParcels>();
        }

        /// <summary>The parcel holding a point relative to the world's origin.</summary>
        public Vector2Int ParcelAt(Vector3 local)
        {
            float size = ParcelSize;
            return new Vector2Int(Mathf.FloorToInt(local.x / size), Mathf.FloorToInt(local.z / size));
        }

        /// <summary>A parcel's area (x, z) relative to the world's origin.</summary>
        public Rect AreaOf(Vector2Int parcel)
        {
            float size = ParcelSize;
            return new Rect(parcel.x * size, parcel.y * size, size, size);
        }

        /// <summary>Marks the parcel holding a point relative to the world's origin; false when it already was.</summary>
        public bool MarkAt(Vector3 local)
        {
            return Marked.Mark(ParcelAt(local));
        }

        public void SaveValues(IDictionary<string, string> values)
        {
            values[Key] = Marked.ToText();
        }

        public void RestoreValues(IReadOnlyDictionary<string, string> values)
        {
            if (values.TryGetValue(Key, out string saved))
            {
                Marked.Restore(saved);
            }
        }
    }
}
