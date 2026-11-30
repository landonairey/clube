namespace Clube.Core
{
    /// <summary>One tree species as bow and arrow wood (GL904): the stick it's made of and what it gives.</summary>
    public readonly struct ArcheryWood
    {
        public ArcheryWood(string name, string stickAsset, float shaftBonus, float range, float arrowSpeed, int shots)
        {
            Name = name;
            StickAsset = stickAsset;
            ShaftBonus = shaftBonus;
            Range = range;
            ArrowSpeed = arrowSpeed;
            Shots = shots;
        }

        /// <summary>The species as items name it: "Birch".</summary>
        public string Name { get; }

        /// <summary>The asset name of its stick ("Stick" for birch, the old asset).</summary>
        public string StickAsset { get; }

        /// <summary>Damage an arrow with a shaft of it adds to its tip's.</summary>
        public float ShaftBonus { get; }

        /// <summary>Metres a bow of it shoots.</summary>
        public float Range { get; }

        /// <summary>Metres per second a bow of it sends an arrow off at.</summary>
        public float ArrowSpeed { get; }

        /// <summary>Shots a bow of it lasts before it breaks (GL916).</summary>
        public int Shots { get; }
    }

    /// <summary>One kind of arrow tip (GL904): plain wood, or an arrowhead.</summary>
    public readonly struct ArcheryTip
    {
        public ArcheryTip(string name, float damage)
        {
            Name = name;
            Damage = damage;
        }

        /// <summary>The tip's material as items name it ("Stone"); empty for a plain wooden arrow.</summary>
        public string Name { get; }

        /// <summary>True for the plain wooden arrow, which has no arrowhead.</summary>
        public bool IsPlain => string.IsNullOrEmpty(Name);

        /// <summary>The arrowhead's display and asset name ("Stone arrowhead"), or empty for plain wood.</summary>
        public string ArrowheadName => IsPlain ? "" : $"{Name} arrowhead";

        /// <summary>Health a hit with it takes, before the shaft's bonus.</summary>
        public float Damage { get; }
    }

    /// <summary>
    /// How bows and arrows compare (GL904), as rows: the four bow and shaft woods, birch &lt; pine &lt; maple &lt; yew, and
    /// the eight tips, plain wood &lt; stone &lt; bone &lt; flint &lt; copper &lt; bronze &lt; iron &lt; steel. An arrow's damage is mostly its
    /// tip's, with a small bonus for its shaft (yew and steel the best); a bow's range, arrow speed and the shots it lasts (GL916) are its wood's.
    /// The editor's generator writes these into the bow and arrow assets, which the game reads.
    /// </summary>
    /// <remarks>Animals have 8 (a rabbit) to 80 health (GL607): a yew steel arrow (30) kills a deer (30) in one hit, a plain birch arrow (4) takes eight.</remarks>
    public static class ArcheryTuning
    {
        public static readonly ArcheryWood[] Woods =
        {
            new ArcheryWood("Birch", "Stick", 0f, 30f, 30f, 60),
            new ArcheryWood("Pine", "Pine stick", 0.5f, 40f, 35f, 80),
            new ArcheryWood("Maple", "Maple stick", 1f, 50f, 40f, 100),
            new ArcheryWood("Yew", "Yew stick", 2f, 65f, 48f, 150),
        };

        public static readonly ArcheryTip[] Tips =
        {
            new ArcheryTip("", 4f),
            new ArcheryTip("Stone", 7f),
            new ArcheryTip("Bone", 10f),
            new ArcheryTip("Flint", 12f), // GL906: between bone and copper
            new ArcheryTip("Copper", 13f),
            new ArcheryTip("Bronze", 17f),
            new ArcheryTip("Iron", 22f),
            new ArcheryTip("Steel", 28f),
        };

        /// <summary>Arrows one stick and four arrowheads make, or one stick alone for plain wooden ones.</summary>
        public const int ArrowsPerCraft = 4;

        /// <summary>Arrowheads one arrow craft takes.</summary>
        public const int ArrowheadsPerCraft = 4;

        /// <summary>The damage of an arrow of this shaft and tip.</summary>
        public static float ArrowDamage(ArcheryWood shaft, ArcheryTip tip)
        {
            return tip.Damage + shaft.ShaftBonus;
        }

        /// <summary>An arrow's display name, point first (GL915): "Steel Yew Arrow", or "Birch Arrow" for plain wood.</summary>
        public static string ArrowName(ArcheryWood shaft, ArcheryTip tip)
        {
            return tip.IsPlain ? $"{shaft.Name} Arrow" : $"{tip.Name} {shaft.Name} Arrow";
        }

        /// <summary>An arrow's asset name, shaft first: "Birch arrow", "Yew steel arrow". Ids and recipes are named from it.</summary>
        public static string ArrowAssetName(ArcheryWood shaft, ArcheryTip tip)
        {
            return tip.IsPlain ? $"{shaft.Name} arrow" : $"{shaft.Name} {tip.Name.ToLowerInvariant()} arrow";
        }

        /// <summary>An arrow's stable id: "birch-arrow", "yew-steel-arrow".</summary>
        public static string ArrowId(ArcheryWood shaft, ArcheryTip tip)
        {
            return ArrowAssetName(shaft, tip).ToLowerInvariant().Replace(' ', '-');
        }

        /// <summary>A bow's display and asset name: "Birch bow".</summary>
        public static string BowName(ArcheryWood wood)
        {
            return $"{wood.Name} bow";
        }
    }
}
