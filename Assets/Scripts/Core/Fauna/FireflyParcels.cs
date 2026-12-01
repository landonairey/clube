using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace Clube.Core
{
    /// <summary>
    /// The parcels a flute has been played on (GL934): fireflies come to these at night, and only these, every night after.
    /// Parcels are numbered as <see cref="LandParcels"/> numbers them (x, z), whether owned or not. Plain data, saved as text
    /// ("x,z;x,z").
    /// </summary>
    public sealed class FireflyParcels
    {
        private readonly HashSet<Vector2Int> marked = new HashSet<Vector2Int>();

        /// <summary>Raised when a parcel is newly marked.</summary>
        public event Action<Vector2Int> Marked;

        public IReadOnlyCollection<Vector2Int> All => marked;

        public bool IsMarked(Vector2Int parcel)
        {
            return marked.Contains(parcel);
        }

        /// <summary>Marks a parcel; false when it already was.</summary>
        public bool Mark(Vector2Int parcel)
        {
            if (!marked.Add(parcel))
            {
                return false;
            }
            Marked?.Invoke(parcel);
            return true;
        }

        /// <summary>The marked parcels as text, in a fixed order.</summary>
        public string ToText()
        {
            var list = new List<Vector2Int>(marked);
            list.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            var text = new StringBuilder();
            foreach (Vector2Int parcel in list)
            {
                if (text.Length > 0)
                {
                    text.Append(';');
                }
                text.Append(parcel.x.ToString(CultureInfo.InvariantCulture)).Append(',').Append(parcel.y.ToString(CultureInfo.InvariantCulture));
            }
            return text.ToString();
        }

        /// <summary>Replaces the marked parcels with those in <paramref name="text"/>; pieces that don't read are skipped.</summary>
        public void Restore(string text)
        {
            marked.Clear();
            if (string.IsNullOrEmpty(text))
            {
                return;
            }
            foreach (string piece in text.Split(';'))
            {
                string[] parts = piece.Split(',');
                if (parts.Length == 2
                    && int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int x)
                    && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int z))
                {
                    marked.Add(new Vector2Int(x, z));
                }
            }
        }
    }
}
