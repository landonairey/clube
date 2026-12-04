using System.Collections.Generic;
using Clube.Core;
using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// The fog of war on the world map (GL994): keeps the scene's map session's <see cref="ExploredLand"/>, exploring
    /// the land within <see cref="ExploredLand.DefaultReach"/> of the player as they go, and saves it with the game
    /// (<see cref="ISavedValues"/>). A save from before the fog starts explored round Home and the player. The minimap
    /// is never fogged. <see cref="FogOn"/> is the cheat panel's toggle.
    /// </summary>
    public class MapExploration : MonoBehaviour, ISavedValues
    {
        private const string SaveKey = "mapExploration.cells";
        // Seconds an older save waits for its Home to be restored before the player alone is explored round.
        private const float HomeWait = 20f;

        /// <summary>False shows the whole map (the lab panel's cheat toggle); explored land is still kept meanwhile.</summary>
        public static bool FogOn = true;

        [Tooltip("Metres round the player that are explored.")]
        [SerializeField, Min(10f)]
        private float reach = ExploredLand.DefaultReach;

        [Tooltip("Metres a cell of the explored grid spans.")]
        [SerializeField, Min(5f)]
        private float cellSize = ExploredLand.DefaultCellSize;

        [Tooltip("Seconds between looks at where the player is.")]
        [SerializeField, Min(0.05f)]
        private float interval = 0.5f;

        private PlayerParcels parcels;
        private GameSessionHost host;
        private int sessionVersion = -1;
        private string restored;
        private bool olderSave;
        private float olderSaveAt;
        private float nextLook;

        /// <summary>The map session's explored land; null before the map is ready.</summary>
        public ExploredLand Land { get; private set; }

        /// <summary>True when the map should be drawn fogged now.</summary>
        public bool Fogged => FogOn && Land != null;

        /// <summary>True when <paramref name="at"/> (the world view's x, z) shows on the map: explored, or the fog is off.</summary>
        public bool Shows(Vector2 at)
        {
            return !Fogged || Land.IsExplored(at);
        }

        private void Awake()
        {
            parcels = GetComponent<PlayerParcels>();
        }

        private void Start()
        {
            host = FindFirstObjectByType<GameSessionHost>();
        }

        private void Update()
        {
            MapSession session = MapSession.Current;
            if (session == null || !session.IsReady || session.Map == null)
            {
                return;
            }
            if (Land == null || sessionVersion != session.Version)
            {
                sessionVersion = session.Version;
                Land = new ExploredLand(session.Layout.Bounds, cellSize);
                if (restored != null)
                {
                    Land.Restore(restored);
                    restored = null;
                }
            }
            // A save being restored moves the player: wait, so where they stood before isn't explored.
            if ((host != null && host.IsRestoring) || Time.time < nextLook)
            {
                return;
            }
            nextLook = Time.time + interval;
            Transform view = session.WorldView.transform;
            Vector3 local = view.InverseTransformPoint(transform.position);
            Land.Explore(new Vector2(local.x, local.z), reach);
            if (olderSave)
            {
                if (TryGetHome(out Vector2 home))
                {
                    Land.Explore(home, reach);
                    olderSave = false;
                }
                else if (Time.time - olderSaveAt > HomeWait)
                {
                    olderSave = false;
                }
            }
        }

        private bool TryGetHome(out Vector2 position)
        {
            position = default;
            LandParcels land = parcels != null && parcels.enabled ? parcels.Parcels : null;
            if (land == null || !land.Home.HasValue)
            {
                return false;
            }
            position = land.CentreOf(land.Home.Value);
            return true;
        }

        public void SaveValues(IDictionary<string, string> values)
        {
            string saved = Land != null ? Land.Save() : restored;
            if (saved != null)
            {
                values[SaveKey] = saved;
            }
        }

        public void RestoreValues(IReadOnlyDictionary<string, string> values)
        {
            if (values.TryGetValue(SaveKey, out string saved))
            {
                if (Land == null)
                {
                    restored = saved;
                }
                else
                {
                    Land.Restore(saved);
                }
                return;
            }
            // A save from before the fog (GL994): explored round Home and the player.
            olderSave = true;
            olderSaveAt = Time.time;
        }
    }
}
