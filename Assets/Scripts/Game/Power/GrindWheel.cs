using Clube.Core;
using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// The grind wheel (GL983, GL984), the first machine on a power network: a large horizontal millstone filling one build
    /// square. While its <see cref="PowerPart"/> has power, E opens it (<see cref="GrindWheelPanel"/>) and it grinds what's
    /// in its 4 input slots, an item every <see cref="SecondsPerItem"/>, into its 4 output slots by its
    /// <see cref="GrindingTable"/> (<see cref="Grinding"/>): raw ore into crushed ore, crushed ore into pulverized ore,
    /// stone into crushed stone. Unpowered it stops where it was. Its slots are saved (<see cref="PlacedObjectSaving"/>);
    /// the turn under way starts over.
    /// </summary>
    /// <remarks>Needs a collider on it so <see cref="PlayerInteractor"/> can target it.</remarks>
    public class GrindWheel : MonoBehaviour, IPoweredMachine, IInteractable
    {
        public const int SlotCount = 4;

        [SerializeField]
        private string displayName = "Grind wheel";

        [SerializeField]
        private GrindingTable table;

        [Tooltip("Seconds of power to grind one item.")]
        [SerializeField, Min(0.1f)]
        private float secondsPerItem = 6f;

        private MaterialRegistry materials;

        public string DisplayName => displayName;

        private Inventory input;
        private Inventory output;

        /// <summary>The 4 input slots; made on first use, so a wheel that has not woken yet (saved or picked up) still has them.</summary>
        public Inventory Input => input ??= new Inventory(SlotCount);

        public Inventory Output => output ??= new Inventory(SlotCount);

        public GrindingTable Table => table;

        public float SecondsPerItem => secondsPerItem;

        /// <summary>True while power reaches it.</summary>
        public bool IsPowered { get; private set; }

        /// <summary>How far the item under the stone is ground, 0-1.</summary>
        public float Progress { get; private set; }

        /// <summary>True while it has power, something to grind and room for what it makes.</summary>
        public bool IsGrinding { get; private set; }

        public string Prompt => IsPowered ? $"Open {displayName.ToLowerInvariant()}" : $"{displayName} (needs power)";

        public void SetPowered(bool powered)
        {
            IsPowered = powered;
        }

        public void Interact(PlayerInteractor by)
        {
            if (!IsPowered)
            {
                return;
            }
            GrindWheelPanel panel = by.GetComponent<GrindWheelPanel>();
            if (panel == null)
            {
                panel = by.gameObject.AddComponent<GrindWheelPanel>();
            }
            panel.Open(this);
        }

        private void Update()
        {
            IsGrinding = IsPowered && table != null && Grinding.NextSlot(Input, table) >= 0;
            if (!IsGrinding)
            {
                if (table == null || Grinding.NextSlot(Input, table) < 0)
                {
                    Progress = 0f;
                }
                return;
            }
            Progress += Time.deltaTime / secondsPerItem;
            if (Progress < 1f)
            {
                return;
            }
            if (Grinding.GrindOne(Input, Output, table, Materials()))
            {
                Progress = 0f;
            }
            else
            {
                // The outputs are full: it waits, ready, until there's room.
                Progress = 1f;
                IsGrinding = false;
            }
        }

        private MaterialRegistry Materials()
        {
            if (materials == null)
            {
                WorldView view = FindAnyObjectByType<WorldView>();
                materials = view != null && view.Config != null ? view.Config.Materials : null;
            }
            return materials;
        }
    }
}
