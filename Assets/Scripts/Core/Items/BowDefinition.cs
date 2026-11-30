using UnityEngine;

namespace Clube.Core
{
    /// <summary>
    /// A bow (GL904): held like a tool, made of three sticks of one tree species and a string. Its wood sets how far it
    /// shoots and how fast its arrows leave it (birch shortest, yew longest, <see cref="ArcheryTuning"/>); shooting it is
    /// GL905. A tool so it goes in the hand, on the hotbar and on the ground like one; its own hits on the ground are a
    /// bare hand's. Each shot wears it by one (GL916); it breaks after its wood's shots
    /// (<see cref="ArcheryWood.Shots"/>, its <see cref="ToolDefinition.MaxHits"/>).
    /// </summary>
    [CreateAssetMenu(fileName = "Bow", menuName = "Clube/Bow")]
    public class BowDefinition : ToolDefinition
    {
        [Tooltip("The stick it's made of (birch, pine, maple or yew): its tint colours the bow's limbs.")]
        [SerializeField]
        private ItemDefinition wood;

        [Tooltip("Metres a well-drawn shot carries before it drops away (GL904: birch shortest, yew longest).")]
        [SerializeField, Min(1f)]
        private float range = 30f;

        [Tooltip("Metres per second a fully drawn arrow leaves the bow at.")]
        [SerializeField, Min(1f)]
        private float arrowSpeed = 30f;

        /// <summary>Makes a bow in code (tests); the game's bows are assets.</summary>
        public static BowDefinition Create(string id, string displayName, ItemDefinition wood, float range, float arrowSpeed)
        {
            BowDefinition bow = Create<BowDefinition>(id, displayName, 1);
            bow.wood = wood;
            bow.range = Mathf.Max(1f, range);
            bow.arrowSpeed = Mathf.Max(1f, arrowSpeed);
            return bow;
        }

        /// <summary>
        /// A bow made poorly lasts its quality's share of its wood's shots, like any tool; one of finer sticks lasts no
        /// longer than its wood's shots, which already rank the woods (GL916).
        /// </summary>
        public override int HitsAtQuality(float quality)
        {
            return base.HitsAtQuality(Mathf.Min(1f, quality));
        }

        /// <summary>The stick it's made of, or null.</summary>
        public ItemDefinition Wood => wood;

        /// <summary>The colour of its limbs: its wood's tint, or a plain brown.</summary>
        public Color WoodTint => wood != null ? wood.IconTint : new Color(0.55f, 0.38f, 0.2f);

        /// <summary>Metres a well-drawn shot carries.</summary>
        public float Range => range;

        /// <summary>Metres per second a fully drawn arrow leaves at.</summary>
        public float ArrowSpeed => arrowSpeed;
    }
}
