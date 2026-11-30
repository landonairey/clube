using System;
using Clube.Core;
using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// One arrow in the air (GL905): it flies from the bow under its own pull (<see cref="ArcheryShot.Step"/>), turned along
    /// its path, and stops at the first collider it meets between frames. An <see cref="IArrowTarget"/> (an animal) takes
    /// the arrow's damage; anything else (ground, a villager, a wall) just stops it, unhurt. Either way it stays stuck where
    /// it hit for a while, then goes; the arrow is spent (one in an animal may come back when it dies, <see cref="Animal.TakeArrow"/>).
    /// </summary>
    public class ArrowFlight : MonoBehaviour
    {
        // Seconds in the air before an arrow that met nothing (past the loaded ground) is gone, and stuck before it goes.
        private const float MaxFlightSeconds = 8f;
        private const float StuckSeconds = 20f;

        private static readonly RaycastHit[] Hits = new RaycastHit[8];

        private ArrowDefinition arrow;
        private Transform shooter;
        private Vector3 velocity;
        private float gravity;
        private float age;
        private bool stuck;
        private Action<bool> hitAnimal;

        /// <summary>
        /// Looses an arrow from a point (its tip) at a velocity, under a pull. <paramref name="shooter"/>'s colliders are
        /// flown through; <paramref name="hitAnimal"/> hears of a hit on an animal (true when it killed).
        /// </summary>
        public static ArrowFlight Launch(ArrowDefinition arrow, Mesh mesh, Material material, Vector3 from, Vector3 velocity,
            float gravity, Transform shooter, Action<bool> hitAnimal)
        {
            var go = new GameObject(arrow.DisplayName + " (flying)");
            go.transform.SetPositionAndRotation(from, Quaternion.FromToRotation(Vector3.up, velocity));
            if (mesh != null && material != null)
            {
                // The model runs from its nock at the origin up +Y to its point: set back so the point is the transform.
                var model = new GameObject("Model");
                model.transform.SetParent(go.transform, false);
                model.transform.localPosition = new Vector3(0f, -ArcheryMeshes.ArrowLength, 0f);
                model.AddComponent<MeshFilter>().sharedMesh = mesh;
                model.AddComponent<MeshRenderer>().sharedMaterial = material;
            }
            ArrowFlight flight = go.AddComponent<ArrowFlight>();
            flight.arrow = arrow;
            flight.shooter = shooter;
            flight.velocity = velocity;
            flight.gravity = gravity;
            flight.hitAnimal = hitAnimal;
            return flight;
        }

        /// <summary>True once it has hit something and stopped.</summary>
        public bool IsStuck => stuck;

        /// <summary>The collider it stopped in, or null while flying.</summary>
        public Collider StuckIn { get; private set; }

        /// <summary>A 3D source on the arrow, for its sound in flight.</summary>
        public AudioSource AddSource()
        {
            AudioSource source = gameObject.AddComponent<AudioSource>();
            source.spatialBlend = 1f;
            source.minDistance = 2f;
            source.maxDistance = 40f;
            source.playOnAwake = false;
            return source;
        }

        private void Update()
        {
            age += Time.deltaTime;
            if (stuck)
            {
                if (age > StuckSeconds)
                {
                    Destroy(gameObject);
                }
                return;
            }
            if (age > MaxFlightSeconds)
            {
                Destroy(gameObject);
                return;
            }
            Vector3 position = transform.position;
            Vector3 before = ArcheryShot.Step(ref position, ref velocity, gravity, Time.deltaTime);
            if (FirstHit(before, position, out RaycastHit hit))
            {
                Land(hit, before);
                return;
            }
            transform.SetPositionAndRotation(position, Quaternion.FromToRotation(Vector3.up, velocity));
        }

        // The nearest collider between two points that isn't the shooter's, or a trigger.
        private bool FirstHit(Vector3 from, Vector3 to, out RaycastHit nearest)
        {
            nearest = default;
            Vector3 path = to - from;
            float length = path.magnitude;
            if (length <= 0f)
            {
                return false;
            }
            int count = Physics.RaycastNonAlloc(from, path / length, Hits, length, ~0, QueryTriggerInteraction.Ignore);
            float best = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                if (Hits[i].distance < best && (shooter == null || !Hits[i].collider.transform.IsChildOf(shooter)))
                {
                    best = Hits[i].distance;
                    nearest = Hits[i];
                }
            }
            return best < float.PositiveInfinity;
        }

        private void Land(RaycastHit hit, Vector3 from)
        {
            stuck = true;
            StuckIn = hit.collider;
            age = 0f;
            // A little way in, along its flight. In an animal it is carried along (the ground's chunk objects are pooled, so
            // an arrow in the ground stays put rather than ride one off to elsewhere).
            transform.SetPositionAndRotation(hit.point + velocity.normalized * 0.08f, Quaternion.FromToRotation(Vector3.up, velocity));
            IArrowTarget target = hit.collider.GetComponentInParent<IArrowTarget>();
            if (target != null && target.CanBeShot)
            {
                transform.SetParent(hit.collider.transform, true);
                bool killed = target.TakeArrow(arrow, from);
                hitAnimal?.Invoke(killed);
            }
        }
    }
}
