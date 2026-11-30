using System.Collections.Generic;

namespace Clube.Core
{
    /// <summary>
    /// The arrows stuck in one animal (GL909): every arrow that hit it is counted, by kind, and when it dies each one
    /// rolls <see cref="ArcheryShot.Returns"/> on its own to come back in the carcass. (X65 rolled only the killing arrow,
    /// so an animal that took four arrows had one 50% chance, not four.)
    /// </summary>
    public sealed class ArrowHits
    {
        private readonly List<ArrowDefinition> kinds = new List<ArrowDefinition>();
        private readonly List<int> counts = new List<int>();

        /// <summary>How many arrows have hit, of every kind.</summary>
        public int Total { get; private set; }

        /// <summary>One more arrow of this kind hit.</summary>
        public void Add(ArrowDefinition arrow)
        {
            if (arrow == null)
            {
                return;
            }
            Total++;
            int at = kinds.IndexOf(arrow);
            if (at < 0)
            {
                kinds.Add(arrow);
                counts.Add(1);
            }
            else
            {
                counts[at]++;
            }
        }

        /// <summary>
        /// Rolls every arrow that hit and adds the ones that come back to <paramref name="into"/>, one entry per kind with
        /// at least one back (in the order the kinds first hit). Returns how many came back in all.
        /// </summary>
        public int RollReturns(System.Random random, List<ItemStack> into)
        {
            int back = 0;
            for (int i = 0; i < kinds.Count; i++)
            {
                int kept = 0;
                for (int n = 0; n < counts[i]; n++)
                {
                    kept += ArcheryShot.Returns(random.NextDouble()) ? 1 : 0;
                }
                if (kept > 0)
                {
                    into.Add(new ItemStack(kinds[i], kept));
                    back += kept;
                }
            }
            return back;
        }
    }
}
