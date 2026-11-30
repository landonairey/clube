using UnityEngine;

namespace Clube.Core
{
    /// <summary>
    /// An arrow (GL904): a stick shaft of one tree species with a tip (none for a plain sharpened wooden one, else an
    /// arrowhead of stone, bone, copper, bronze, iron or steel). Arrows stack by kind; the damage one does is mostly its
    /// tip's, with a small bonus for the shaft's wood (<see cref="ArcheryTuning"/>). A bow shoots them (GL905).
    /// </summary>
    [CreateAssetMenu(fileName = "Arrow", menuName = "Clube/Arrow")]
    public class ArrowDefinition : ItemDefinition
    {
        [Tooltip("The stick its shaft is made of: its tint colours the shaft.")]
        [SerializeField]
        private ItemDefinition shaft;

        [Tooltip("The arrowhead on it; none for a plain wooden arrow, its own sharpened end.")]
        [SerializeField]
        private ItemDefinition tip;

        [Tooltip("Health a hit takes from an animal (GL607): mostly the tip's, plus a little for the shaft's wood.")]
        [SerializeField, Min(0f)]
        private float damage = 4f;

        // Too small to find again on the ground.
        protected override DropForm KindDropForm => DropForm.Bag;

        /// <summary>Makes an arrow in code (tests); the game's arrows are assets.</summary>
        public static ArrowDefinition Create(string id, string displayName, ItemDefinition shaft, ItemDefinition tip, float damage, int maxStack = 64)
        {
            ArrowDefinition arrow = Create<ArrowDefinition>(id, displayName, maxStack);
            arrow.shaft = shaft;
            arrow.tip = tip;
            arrow.damage = Mathf.Max(0f, damage);
            return arrow;
        }

        /// <summary>The stick its shaft is made of, or null.</summary>
        public ItemDefinition Shaft => shaft;

        /// <summary>Its arrowhead, or null for a plain wooden arrow.</summary>
        public ItemDefinition Tip => tip;

        /// <summary>True for a plain wooden arrow, sharpened with no arrowhead.</summary>
        public bool IsPlain => tip == null;

        /// <summary>Health a hit takes from an animal.</summary>
        public float Damage => damage;

        /// <summary>The shaft's colour: its stick's tint, or a plain light wood.</summary>
        public Color ShaftTint => shaft != null ? shaft.IconTint : new Color(0.75f, 0.62f, 0.42f);

        /// <summary>The tip's colour: its arrowhead's tint, or the shaft's, darkened as by fire-hardening, when plain.</summary>
        public Color TipTint => tip != null ? tip.IconTint : ShaftTint * 0.6f;
    }
}
