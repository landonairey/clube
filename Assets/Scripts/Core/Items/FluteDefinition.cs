using UnityEngine;

namespace Clube.Core
{
    /// <summary>
    /// A wooden flute (GL932): carved from one stick of a tree species with a carving knife, both used up. Held like a tool
    /// (in the hand, on the hotbar, on the ground); its own hits on the ground are a bare hand's. Holding Attack plays it
    /// (GL933): the tune is the biome's (<see cref="FluteTunes"/>), its key this flute's <see cref="Pitch"/>.
    /// </summary>
    [CreateAssetMenu(fileName = "Flute", menuName = "Clube/Flute")]
    public class FluteDefinition : ToolDefinition
    {
        [Tooltip("The stick it's carved from (birch, pine, maple or yew): its tint colours the flute.")]
        [SerializeField]
        private ItemDefinition wood;

        [Tooltip("What the tune's notes are multiplied by: a longer, darker wood plays a little lower.")]
        [SerializeField, Range(0.5f, 2f)]
        private float pitch = 1f;

        /// <summary>Makes a flute in code (tests); the game's flutes are assets.</summary>
        public static FluteDefinition Create(string id, string displayName, ItemDefinition wood, float pitch)
        {
            FluteDefinition flute = Create<FluteDefinition>(id, displayName, 1);
            flute.wood = wood;
            flute.pitch = Mathf.Clamp(pitch, 0.5f, 2f);
            return flute;
        }

        /// <summary>The stick it's carved from, or null.</summary>
        public ItemDefinition Wood => wood;

        /// <summary>The colour of its body: its wood's tint, or a plain light brown.</summary>
        public Color WoodTint => wood != null ? wood.IconTint : new Color(0.7f, 0.55f, 0.35f);

        /// <summary>What the tune's notes are multiplied by.</summary>
        public float Pitch => pitch;
    }
}
