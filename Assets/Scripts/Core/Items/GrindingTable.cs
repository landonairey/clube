using System;
using System.Collections.Generic;
using UnityEngine;

namespace Clube.Core
{
    /// <summary>
    /// What a grind wheel turns each input into (GL983, GL984): raw ore into its crushed ore, crushed ore into its
    /// pulverized ore, stone into crushed stone. An item with no row (crushed stone, pulverized ore) is not ground.
    /// Plain data; <see cref="Grinding"/> does the work.
    /// </summary>
    [CreateAssetMenu(menuName = "Clube/Grinding Table", fileName = "Grinding table")]
    public class GrindingTable : ScriptableObject
    {
        /// <summary>One input and what grinding it makes.</summary>
        [Serializable]
        public struct Row
        {
            public ItemDefinition Input;
            public ItemDefinition Output;

            [Tooltip("Ground as the boulder crushes ore (GL148): its ore minerals stay and half of its rock comes off as crushed stone. Off: the whole item becomes the output, pure (stone into crushed stone).")]
            public bool Crushes;

            public Row(ItemDefinition input, ItemDefinition output, bool crushes)
            {
                Input = input;
                Output = output;
                Crushes = crushes;
            }
        }

        [SerializeField]
        private List<Row> rows = new List<Row>();

        [Tooltip("What the rock knocked off ore comes out as.")]
        [SerializeField]
        private ItemDefinition crushedStone;

        public IReadOnlyList<Row> Rows => rows;

        public ItemDefinition CrushedStone => crushedStone;

        /// <summary>Makes a table in code (tests); the game's table is an asset.</summary>
        public static GrindingTable Create(ItemDefinition crushedStone, params Row[] rows)
        {
            var table = CreateInstance<GrindingTable>();
            table.crushedStone = crushedStone;
            table.rows = new List<Row>(rows);
            return table;
        }

        /// <summary>The row for an input item; false when it isn't ground.</summary>
        public bool TryFind(ItemDefinition input, out Row row)
        {
            foreach (Row candidate in rows)
            {
                if (input != null && candidate.Input == input && candidate.Output != null)
                {
                    row = candidate;
                    return true;
                }
            }
            row = default;
            return false;
        }
    }
}
