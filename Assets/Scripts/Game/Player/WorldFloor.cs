using Clube.Core;
using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// The invisible floor at the bottom of the world (GL887): the player can't fall below Y 0. A thin box collider with
    /// its top at the world's Y 0 follows the player across the map, so they stand, walk and jump on it like any ground.
    /// Anything that still puts them under it (a position set from outside) lifts them back onto it.
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public class WorldFloor : MonoBehaviour
    {
        // The slab is wide and only moved once the player nears its edge.
        private const float Width = 32f;
        private const float Thickness = 1f;
        private const float Recentre = 8f;
        private const float Slack = 0.5f;

        private PlayerController player;
        private WorldView worldView;
        private Transform slab;

        /// <summary>Puts the floor under this world.</summary>
        public void Setup(WorldView view)
        {
            worldView = view;
        }

        private void Awake()
        {
            player = GetComponent<PlayerController>();
        }

        private void LateUpdate()
        {
            if (worldView == null)
            {
                return;
            }
            Transform world = worldView.transform;
            Vector3 local = world.InverseTransformPoint(transform.position);
            if (slab == null)
            {
                var host = new GameObject("World floor");
                host.AddComponent<BoxCollider>().size = new Vector3(Width, Thickness, Width);
                slab = host.transform;
                Place(local);
            }
            Vector3 centre = world.InverseTransformPoint(slab.position);
            if (Mathf.Abs(local.x - centre.x) > Recentre || Mathf.Abs(local.z - centre.z) > Recentre)
            {
                Place(local);
            }
            if (local.y < -Slack)
            {
                player.Teleport(world.TransformPoint(new Vector3(local.x, 0f, local.z)));
            }
        }

        private void OnDestroy()
        {
            if (slab != null)
            {
                Destroy(slab.gameObject);
            }
        }

        private void Place(Vector3 local)
        {
            Transform world = worldView.transform;
            slab.SetPositionAndRotation(world.TransformPoint(new Vector3(local.x, -Thickness * 0.5f, local.z)), world.rotation);
            Physics.SyncTransforms();
        }
    }
}
