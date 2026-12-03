using Clube.Core;
using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// Makes a placed object part of a power network (GL982, DV2): a source (the water wheel, with an
    /// <see cref="IPowerSource"/> beside it), a drive shaft section, or a machine (with <see cref="IPoweredMachine"/>
    /// components beside it, told when power reaches it). <see cref="PowerGrid"/> works out which parts get power from
    /// where they stand; nothing about the network is saved, since placed objects are (<see cref="PlacedObjectSaving"/>).
    /// </summary>
    /// <remarks>The axle of a source or shaft runs along the object's forward (local z).</remarks>
    public class PowerPart : MonoBehaviour
    {
        [SerializeField]
        private PowerRole role = PowerRole.Shaft;

        private IPowerSource source;
        private IPoweredMachine[] machines;
        private bool told;

        public PowerRole Role => role;

        /// <summary>True while power reaches it (a running source has its own).</summary>
        public bool IsPowered { get; private set; }

        /// <summary>The part as the network sees it, now.</summary>
        public PowerNode Node
        {
            get
            {
                Vector3 axle = transform.forward;
                return new PowerNode(role, transform.position, new Vector2(axle.x, axle.z), source != null && source.IsTurning);
            }
        }

        /// <summary>Sets what the part does, for parts made in code; prefabs set it in the Inspector.</summary>
        public void SetRole(PowerRole value)
        {
            role = value;
            PowerGrid.MarkChanged();
        }

        /// <summary>Called by <see cref="PowerGrid"/> after each solve; tells the machines when it changes.</summary>
        internal void SetPowered(bool powered)
        {
            if (told && powered == IsPowered)
            {
                return;
            }
            told = true;
            IsPowered = powered;
            foreach (IPoweredMachine machine in machines)
            {
                machine.SetPowered(powered);
            }
        }

        private void Awake()
        {
            source = GetComponent<IPowerSource>();
            machines = GetComponents<IPoweredMachine>();
        }

        private void OnEnable()
        {
            PowerGrid.Add(this);
        }

        private void OnDisable()
        {
            PowerGrid.Remove(this);
            SetPowered(false);
        }

        private void LateUpdate()
        {
            PowerGrid.Tick(Time.time);
        }
    }
}
