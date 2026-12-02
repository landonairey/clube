using System.Collections.Generic;
using Clube.Core;
using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// Fireflies over silver (GL934, in place of GL465's dusk crowd round the camera). None come until a flute has been
    /// played on a parcel (<see cref="FireflyLand"/>); that parcel then has them every night, and only over the X,Z of the
    /// silver ore deposits below it (<see cref="FireflySpots"/>, from the ore field's nodes), so a parcel with no silver has
    /// none. Each deposit gets a little swarm drifting and blinking a metre or two over the ground above it, fading in as the
    /// sun sets and out before dawn (<see cref="DuskLight.Night"/>). Only marked parcels near the camera are looked at, and
    /// their deposits are found once and kept. Drawn instanced as camera-facing quads, never under a pixel or two wide, so
    /// swarms show out to <see cref="viewRange"/> (GL957: 250 m). A swarm seated while a flute is played at night flies in
    /// slowly from a way off, fly by fly, instead of being there at once (GL958).
    /// </summary>
    public class Fireflies : MonoBehaviour
    {
        // Seconds between looks at which marked parcels are near and where their deposits are.
        private const float RefreshSeconds = 1f;

        // GL958: a swarm called by the flute at night comes in over this long: each fly sets off within the first
        // ArriveSpread seconds and takes ArriveTravel (min, max) to fly in from a way off.
        private const float ArriveSpread = 14f;
        private static readonly Vector2 ArriveTravel = new Vector2(5f, 9f);
        private static readonly Vector2 ArriveFrom = new Vector2(15f, 30f);

        // GL957: far off a firefly is drawn at least this wide per metre away, so it stays a dot of a pixel or two.
        private const float MinWidthPerMetre = 0.0015f;

        [Tooltip("An unlit, bright yellow-green material with GPU instancing on.")]
        [SerializeField]
        private Material material;

        [SerializeField]
        private WorldView worldView;

        [SerializeField]
        private DayNightCycle dayNight;

        [Tooltip("The ore they gather over. Found in the world's registry as 'Silver' when empty.")]
        [SerializeField]
        private VoxelMaterial silver;

        [Tooltip("How many fireflies there can be in all.")]
        [SerializeField, Range(0, 400)]
        private int count = 300;

        [Tooltip("How many gather over one deposit.")]
        [SerializeField, Range(1, 40)]
        private int perDeposit = 10;

        [Tooltip("How far from a deposit's X,Z one drifts, in metres.")]
        [SerializeField, Min(0f)]
        private float spread = 2.5f;

        [Tooltip("Marked parcels whose middle is further than this from the camera are left dark, in metres.")]
        [SerializeField, Min(1f)]
        private float viewRange = 250f;

        [Tooltip("How high over the ground they drift, in metres.")]
        [SerializeField]
        private Vector2 height = new Vector2(0.5f, 2.2f);

        [Tooltip("Width of a firefly's glow, in metres.")]
        [SerializeField, Min(0.005f)]
        private float size = 0.12f;

        private struct Firefly
        {
            public Vector3 Home;
            public Vector3 Phase;
            public Vector3 Rate;
            public float Blink;
            public float BlinkRate;
            public Vector3 Start;
            public float ArriveAt;
            public float ArriveTime;
        }

        private static readonly Vector3[] QuadCorners =
        {
            new Vector3(-0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
        };

        // Each marked parcel's deposits (local X,Z), found once: the ore field is seeded, so they never change.
        private readonly Dictionary<Vector2Int, List<Vector2>> deposits = new Dictionary<Vector2Int, List<Vector2>>();
        private readonly List<OreNode> scratch = new List<OreNode>();
        private readonly List<Vector2> nearSpots = new List<Vector2>();
        private readonly List<Firefly> flies = new List<Firefly>();

        // The swarm over each seated deposit (local X,Z), kept while the deposit stays among the nearest (GL945).
        private readonly Dictionary<Vector2, List<Firefly>> swarms = new Dictionary<Vector2, List<Firefly>>();
        private readonly HashSet<Vector2> seatedNow = new HashSet<Vector2>();
        private readonly InstanceBatches batch = new InstanceBatches();
        private Mesh quad;
        private System.Random random;
        private FireflyLand land;
        private int drawnFrame = -1;
        private float nextRefresh;
        private PlayerFlute flute;
        private int silverId = -1;

        /// <summary>How much of night it is now, 0 by day to 1 (how bright the fireflies are).</summary>
        public float Glow { get; private set; }

        /// <summary>Fireflies showing now.</summary>
        public int ShownCount { get; private set; }

        /// <summary>Silver deposits under the marked parcels near the camera, as last looked at.</summary>
        public int DepositCount => nearSpots.Count;

        /// <summary>Where the fireflies are seated (world space), as last looked at.</summary>
        public IEnumerable<Vector3> Homes
        {
            get
            {
                foreach (Firefly fly in flies)
                {
                    yield return fly.Home;
                }
            }
        }

        /// <summary>Looks again at once (after a parcel is marked or a save restored), instead of within a second.</summary>
        public void Refresh()
        {
            nextRefresh = 0f;
        }

        private void Awake()
        {
            random = new System.Random(System.Environment.TickCount);
            quad = new Mesh { name = "Firefly" };
            quad.vertices = QuadCorners;
            quad.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            quad.RecalculateBounds();
        }

        private void OnDestroy()
        {
            if (quad != null)
            {
                Destroy(quad);
            }
            batch.Dispose();
        }

        private void Update()
        {
            float sunHeight = dayNight != null ? dayNight.SunDirection.y : 1f;
            Glow = dayNight != null ? DuskLight.Night(sunHeight) : 0f;
            if (Glow <= 0.01f || worldView == null || !worldView.IsReady || Camera.main == null)
            {
                return;
            }
            if (Time.time >= nextRefresh)
            {
                nextRefresh = Time.time + RefreshSeconds;
                Reseat(Camera.main.transform.position);
            }
        }

        private void LateUpdate()
        {
            // Once a frame: instanced draws' buffers are only freed when a real frame ends.
            if (material == null || drawnFrame == Time.frameCount)
            {
                return;
            }
            drawnFrame = Time.frameCount;
            batch.Clear();
            ShownCount = 0;
            Camera view = Camera.main;
            if (Glow > 0.01f && view != null)
            {
                Quaternion facing = view.transform.rotation;
                float time = Time.time;
                for (int i = 0; i < flies.Count; i++)
                {
                    Firefly fly = flies[i];
                    // Blinks: on for about a third of each cycle, easing in and out, and the night's fade scales all.
                    float cycle = Mathf.Repeat(time * fly.BlinkRate + fly.Blink, 1f);
                    float on = Mathf.Sin(Mathf.Clamp01(cycle * 3f) * Mathf.PI);
                    // GL958: one still flying in (called by the flute) comes from its start and brightens as it nears.
                    float arrived = fly.ArriveTime > 0f ? Mathf.Clamp01((time - fly.ArriveAt) / fly.ArriveTime) : 1f;
                    if (arrived <= 0f)
                    {
                        continue;
                    }
                    Vector3 home = arrived < 1f ? Vector3.Lerp(fly.Start, fly.Home, Mathf.SmoothStep(0f, 1f, arrived)) : fly.Home;
                    // GL957: never smaller than a pixel or two, so far swarms still show.
                    float width = Mathf.Max(size, Vector3.Distance(view.transform.position, home) * MinWidthPerMetre);
                    float scale = width * on * Glow * Mathf.Min(1f, arrived * 2f);
                    if (scale < 0.004f)
                    {
                        continue;
                    }
                    Vector3 drift = new Vector3(
                        Mathf.Sin(time * fly.Rate.x + fly.Phase.x),
                        0.5f * Mathf.Sin(time * fly.Rate.y + fly.Phase.y),
                        Mathf.Sin(time * fly.Rate.z + fly.Phase.z)) * 0.9f;
                    batch.Add(Matrix4x4.TRS(home + drift, facing, Vector3.one * scale));
                    ShownCount++;
                }
            }
            if (batch.Count > 0)
            {
                var parameters = new RenderParams(material)
                {
                    shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off,
                    receiveShadows = false,
                    worldBounds = new Bounds(Vector3.zero, Vector3.one * 1e5f),
                };
                batch.Draw(parameters, quad);
            }
        }

        // Finds the deposits under the marked parcels near the viewer and seats the swarms over them, keeping swarms that
        // are still where they were.
        private void Reseat(Vector3 viewer)
        {
            if (land == null)
            {
                land = FindAnyObjectByType<FireflyLand>();
            }
            if (flute == null)
            {
                flute = FindAnyObjectByType<PlayerFlute>();
            }
            nearSpots.Clear();
            OreField ores = worldView.Ores;
            Vector3 local = worldView.transform.InverseTransformPoint(viewer);
            var at = new Vector2(local.x, local.z);
            if (land != null && ores != null && SilverId() >= 0)
            {
                foreach (Vector2Int parcel in land.Marked.All)
                {
                    Rect area = land.AreaOf(parcel);
                    if (Vector2.Distance(area.center, at) > viewRange + area.width * 0.71f)
                    {
                        continue;
                    }
                    nearSpots.AddRange(DepositsOf(parcel, area, ores));
                }
            }
            // The nearest deposits get the swarms first (GL945): with every swarm going to the parcel marked first, a second
            // marked parcel (often one the player doesn't own) had none once the first filled the count.
            nearSpots.Sort((a, b) => (a - at).sqrMagnitude.CompareTo((b - at).sqrMagnitude));
            int seatable = Mathf.Min(nearSpots.Count, Mathf.CeilToInt(count / (float)Mathf.Max(1, perDeposit)));
            seatedNow.Clear();
            for (int s = 0; s < seatable; s++)
            {
                seatedNow.Add(nearSpots[s]);
            }
            if (seatedNow.SetEquals(swarms.Keys))
            {
                return;
            }
            // A swarm whose deposit is still among the nearest keeps its flies; the others are seated anew.
            foreach (Vector2 gone in new List<Vector2>(swarms.Keys))
            {
                if (!seatedNow.Contains(gone))
                {
                    swarms.Remove(gone);
                }
            }
            flies.Clear();
            for (int s = 0; s < seatable && flies.Count < count; s++)
            {
                Vector2 spot = nearSpots[s];
                if (!swarms.TryGetValue(spot, out List<Firefly> swarm))
                {
                    swarm = new List<Firefly>();
                    // GL958: while the flute plays at night, a new swarm flies in slowly instead of being there at once.
                    bool called = flute != null && flute.IsPlaying;
                    for (int i = 0; i < perDeposit; i++)
                    {
                        swarm.Add(Seat(spot, called));
                    }
                    swarms[spot] = swarm;
                }
                for (int i = 0; i < swarm.Count && flies.Count < count; i++)
                {
                    flies.Add(swarm[i]);
                }
            }
        }

        private List<Vector2> DepositsOf(Vector2Int parcel, Rect area, OreField ores)
        {
            if (!deposits.TryGetValue(parcel, out List<Vector2> spots))
            {
                spots = new List<Vector2>();
                float top = worldView.World.Grid.ChunkWorldSize.y * worldView.Config.WorldHeightInChunks;
                FireflySpots.Collect(ores, (byte)silverId, area, 0f, top, scratch, spots);
                deposits[parcel] = spots;
            }
            return spots;
        }

        // A firefly drifting over the ground near a deposit's X,Z (local), seated in world space.
        private Firefly Seat(Vector2 spot, bool called)
        {
            float angle = Range(0f, Mathf.PI * 2f);
            float distance = spread * Mathf.Sqrt((float)random.NextDouble());
            float x = spot.x + Mathf.Cos(angle) * distance;
            float z = spot.y + Mathf.Sin(angle) * distance;
            float ground = 0f;
            if (worldView.Generator != null)
            {
                float top = worldView.World.Grid.ChunkWorldSize.y * worldView.Config.WorldHeightInChunks;
                ground = TerrainSurface.HeightAt(worldView.Generator, x, z, 0f, top);
            }
            Vector3 home = worldView.transform.TransformPoint(new Vector3(x, ground + Range(height.x, height.y), z));
            var fly = new Firefly
            {
                Home = home,
                Phase = new Vector3(Range(0f, 6.3f), Range(0f, 6.3f), Range(0f, 6.3f)),
                Rate = new Vector3(Range(0.3f, 0.8f), Range(0.5f, 1.1f), Range(0.3f, 0.8f)),
                Blink = Range(0f, 1f),
                BlinkRate = Range(0.25f, 0.5f),
            };
            if (called)
            {
                float away = Range(0f, Mathf.PI * 2f);
                float far = Range(ArriveFrom.x, ArriveFrom.y);
                fly.Start = home + new Vector3(Mathf.Cos(away) * far, Range(3f, 8f), Mathf.Sin(away) * far);
                fly.ArriveAt = Time.time + Range(0f, ArriveSpread);
                fly.ArriveTime = Range(ArriveTravel.x, ArriveTravel.y);
            }
            return fly;
        }

        private int SilverId()
        {
            if (silverId < 0)
            {
                MaterialRegistry registry = worldView.Config.Materials;
                if (silver == null && registry != null)
                {
                    silver = registry.Find("Silver");
                }
                if (silver != null)
                {
                    silverId = silver.Id;
                }
            }
            return silverId;
        }

        private float Range(float min, float max)
        {
            return min + (float)random.NextDouble() * (max - min);
        }
    }
}
