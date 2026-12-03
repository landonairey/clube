using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// Turns a part's rotor about its axle (local z) while the <see cref="PowerPart"/> on it has power (GL982): a drive
    /// shaft's log, a water wheel's wheel. Looks only; the network doesn't read it.
    /// </summary>
    [RequireComponent(typeof(PowerPart))]
    public class PowerSpinner : MonoBehaviour
    {
        [Tooltip("The child that turns; its local z is the axle.")]
        [SerializeField]
        private Transform rotor;

        [Tooltip("Degrees a second at full speed.")]
        [SerializeField]
        private float degreesPerSecond = 60f;

        [Tooltip("Seconds to come up to speed or run down.")]
        [SerializeField, Min(0.01f)]
        private float spinUpSeconds = 1.5f;

        private PowerPart part;
        private float speed;

        /// <summary>How fast and which way it turns while powered, from -1 to 1 (a water wheel sets it from the current).</summary>
        public float Drive { get; set; } = 1f;

        private void Awake()
        {
            part = GetComponent<PowerPart>();
        }

        private void Update()
        {
            if (rotor == null)
            {
                return;
            }
            float target = part.IsPowered ? Drive * degreesPerSecond : 0f;
            speed = Mathf.MoveTowards(speed, target, degreesPerSecond / spinUpSeconds * Time.deltaTime);
            if (speed != 0f)
            {
                rotor.Rotate(0f, 0f, speed * Time.deltaTime, Space.Self);
            }
        }
    }
}
