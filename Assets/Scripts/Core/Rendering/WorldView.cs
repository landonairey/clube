using System;
using System.Collections.Generic;
using UnityEngine;

namespace Clube.Core
{
    /// <summary>
    /// A streamed world in the scene (M1, M3): keeps the chunks around a focus point (the
    /// camera or player) loaded, rendered and, near the focus, collidable, and unloads the
    /// rest. The world's sample (0,0,0) sits at this transform's origin.
    /// </summary>
    /// <remarks>
    /// <para>A façade over four parts, each with one job:</para>
    /// <list type="bullet">
    /// <item><see cref="World"/>: the chunk data, seamless borders (M2) and the edit paths (M5).</item>
    /// <item><see cref="ChunkPipeline"/>: generation, meshing and collider jobs on the worker
    /// threads (K35, P3).</item>
    /// <item><see cref="WorldStreamer"/>: what to load, mesh and bake each frame, nearest first,
    /// within a main-thread time budget; edits rebuild in the frame they happen.</item>
    /// <item><see cref="ChunkRendererPool"/>: the pooled GameObjects drawing chunks with a surface.</item>
    /// </list>
    /// <para>The render distance is a player setting (A3, M3), so it's set from outside:
    /// the game's settings in the Game scene, the lab panel in WorldLab.</para>
    /// <para>A config change that keeps the terrain (iso level, edge placement, shading,
    /// material display) rebuilds every mesh over the next frames; one that changes it
    /// (generator, seed, sizes) regenerates the world, dropping edits.</para>
    /// </remarks>
    public class WorldView : MonoBehaviour, IEditableTerrain
    {
        public const int MinRenderDistance = 1;
        public const int MaxRenderDistance = 64;

        /// <summary>The smallest detail distance in use (P18): the finest coarse level leaves out its middle that far from the focus.</summary>
        public const int MinDetailDistance = 8;

        [SerializeField]
        private WorldConfig config;

        [Tooltip("Materials for chunk renderers: the terrain material, then overlays (the build grid), drawn only within the overlay radius.")]
        [SerializeField]
        private Material[] chunkMaterials;

        [Tooltip("What chunks load around: the camera or player. Defaults to the main camera.")]
        [SerializeField]
        private Transform focus;

        [Tooltip("Radius in chunks, horizontally, of the area kept loaded (M3). Set by the player setting at runtime.")]
        [SerializeField, Range(MinRenderDistance, MaxRenderDistance)]
        private int renderDistance = 4;

        [Tooltip("Main-thread time per frame for taking finished chunks and meshes, in milliseconds. " +
                 "The jobs themselves run on worker threads; this caps how long the frame waits on their results.")]
        [SerializeField, Range(0.5f, 16f)]
        private float frameBudgetMilliseconds = 3f;

        [Tooltip("The budget while the area first loads (at the start, after regenerating, or when the render distance grows), " +
                 "until it is all loaded and meshed. A big area loads in seconds instead of minutes, at a lower frame rate meanwhile.")]
        [SerializeField, Range(0.5f, 100f)]
        private float loadingBudgetMilliseconds = 30f;

        [Tooltip("The budget once the first load is on to the hidden chunks past the detail distance (the coarse terrain " +
                 "stands in for them), so the game plays smoothly meanwhile. 0: the loading budget to the end.")]
        [SerializeField, Range(0f, 100f)]
        private float farLoadingBudgetMilliseconds = 8f;

        [Tooltip("How far from the focus, horizontally in metres, chunks draw the overlay materials (every chunk material after the first). " +
                 "Each overlay is a second pass over every triangle, so far chunks skip it. 0: every chunk.")]
        [SerializeField, Min(0f)]
        private float overlayRadius = 32f;

        [Tooltip("Radius in chunks, horizontally, within which loaded chunks are drawn (P18). Past it they stay loaded but " +
                 "hidden, and the coarse terrain draws the ground there, once it is built (TerrainLodView); columns holding an " +
                 "edited chunk are always drawn. 0: every loaded chunk. Set by the player setting at runtime.")]
        [SerializeField, Range(0, MaxRenderDistance)]
        private int detailDistance = 24;

        [Tooltip("Jobs of each kind (generation, meshing, colliders) running at once. 0: two per worker thread.")]
        [SerializeField, Min(0)]
        private int maxJobsInFlight;

        [Tooltip("Give chunks near the focus a MeshCollider, so a player can walk on the terrain (M6).")]
        [SerializeField]
        private bool chunkColliders = true;

        [Tooltip("How far from the focus, horizontally in metres, chunks keep a collider. Collision shapes are cooked in jobs.")]
        [SerializeField, Min(1f)]
        private float colliderRadius = 24f;

        private WorldConfig runtimeConfig;
        private ITerrainGenerator generator;
        private OreField ores;
        private TreeField trees;
        private IStampField boulders;
        private ChunkRendererPool renderers;
        private WorldStreamer streamer;
        private readonly List<IColumnHold> holds = new List<IColumnHold>();
        private string terrainFingerprint;
        private bool regenerateRequested;
        private bool remeshRequested;

        /// <summary>How many of a column's layers are proven uniform changed (GL773): those layers count as meshed.</summary>
        public event Action<Vector2Int> ProvenLayersChanged;

        /// <summary>Raised when a chunk's data is loaded into the world (it may not have a renderer: see <see cref="ChunkMeshed"/>).</summary>
        public event Action<Vector3Int> ChunkLoaded;

        /// <summary>Raised when a chunk is unloaded.</summary>
        public event Action<Vector3Int> ChunkUnloaded;

        /// <summary>Raised after a chunk's mesh is (re)built; the renderer is null for a chunk without a surface or renderer.</summary>
        public event Action<Vector3Int, ChunkRenderer> ChunkMeshed;

        public World World { get; private set; }

        /// <summary>The config in use: the Play mode copy while playing, otherwise the assigned asset.</summary>
        public WorldConfig Config => runtimeConfig != null ? runtimeConfig : config;

        /// <summary>Why the terrain couldn't be generated (e.g. no heightmap), or null.</summary>
        public string Problem { get; private set; }

        public bool IsReady => World != null;

        // Inspector edits in Play mode reach the streamer too.
        private void OnValidate()
        {
            renderDistance = Mathf.Clamp(renderDistance, MinRenderDistance, MaxRenderDistance);
            DetailDistance = detailDistance;
            if (streamer != null)
            {
                streamer.RenderDistance = renderDistance;
            }
        }

        /// <summary>
        /// Radius in chunks within which loaded chunks are drawn (P18); 0 draws every loaded chunk. Anything
        /// from 1 is at least <see cref="MinDetailDistance"/>. It applies only while
        /// <see cref="CoarseTerrainReady"/>, so the ground past it is never left empty.
        /// </summary>
        public int DetailDistance
        {
            get => detailDistance;
            set => detailDistance = value <= 0 ? 0 : Mathf.Clamp(value, MinDetailDistance, MaxRenderDistance);
        }

        /// <summary>
        /// Set by whatever draws the ground past the detail distance (the coarse terrain, P7c) while it's
        /// built and shown; until then every loaded chunk is drawn.
        /// </summary>
        public bool CoarseTerrainReady { get; set; }

        /// <summary>The detail distance in use now: 0 (every chunk drawn) until the coarse terrain is ready.</summary>
        public int EffectiveDetailDistance => CoarseTerrainReady && detailDistance > 0 && detailDistance < renderDistance ? detailDistance : 0;

        /// <summary>True when the world draws the column's chunks (x, z); see <see cref="WorldStreamer.IsColumnDrawn"/>.</summary>
        public bool IsColumnDrawn(Vector2Int column)
        {
            return streamer == null || streamer.IsColumnDrawn(column);
        }

        /// <summary>Changes whenever which columns are drawn may have; never repeats.</summary>
        public int DrawVersion => streamer?.DrawVersion ?? 0;

        /// <summary>
        /// How far from the focus, in metres, the voxel chunks are drawn now: the draw radius (the detail distance, shrunk
        /// with the focus's height, once the coarse terrain takes over past it), else the render distance.
        /// </summary>
        public float DrawnDistance
        {
            get
            {
                int chunks = streamer != null && DetailDistance > 0 && CoarseTerrainReady
                    ? Mathf.Min(streamer.DrawRadius, renderDistance)
                    : renderDistance;
                return chunks * (World != null ? World.Grid.ChunkWorldSize.x : Config.ChunkSize.x * Config.VoxelSize);
            }
        }

        /// <summary>Radius in chunks of the loaded area, horizontally (M3).</summary>
        public int RenderDistance
        {
            get => renderDistance;
            set
            {
                renderDistance = Mathf.Clamp(value, MinRenderDistance, MaxRenderDistance);
                if (streamer != null)
                {
                    streamer.RenderDistance = renderDistance;
                }
            }
        }

        public Transform Focus
        {
            get => focus != null ? focus : Camera.main != null ? Camera.main.transform : null;
            set => focus = value;
        }

        /// <summary>Wanted chunks still waiting to load.</summary>
        public int PendingCount => streamer?.PendingCount ?? 0;

        /// <summary>True while the area loads in bulk, with the larger loading budget.</summary>
        public bool IsLoading => streamer?.IsLoading ?? false;

        /// <summary>
        /// True while the bulk load holds someone up: a curtain is waiting for it, or ground that will be drawn is still
        /// arriving. Work rationed by the frame may then take more of it. False while only hidden chunks past the detail
        /// distance load (GL759): that can go on for minutes with the game being played.
        /// </summary>
        public bool IsLoadingInSight => IsLoading && (Hurry || (streamer?.IsLoadingDrawnArea ?? false));

        /// <summary>Loads these chunks ahead of the rest (GL770): a road or settlement piece near the player is waiting for them.</summary>
        public void RequestChunks(List<Vector3Int> chunks)
        {
            streamer?.Request(chunks);
        }

        /// <summary>
        /// Set while something waits behind a curtain for the ground round the focus (GL653: a spawn): nothing is being
        /// watched, so work that is rationed by the frame (writing roads and settlements into the ground) may take most of it.
        /// </summary>
        public bool Hurry { get; set; }

        /// <summary>Live streaming counts: jobs in flight, renderers, vertices, main-thread time.</summary>
        public StreamingStats Stats => streamer?.Stats ?? default;

        /// <summary>Every renderer showing a chunk, by coordinate. Chunks without a surface have none.</summary>
        public IReadOnlyDictionary<Vector3Int, ChunkRenderer> Renderers => renderers != null
            ? renderers.Active
            : (IReadOnlyDictionary<Vector3Int, ChunkRenderer>)new Dictionary<Vector3Int, ChunkRenderer>();

        /// <summary>The materials chunks near the focus draw with: the surface, then any overlays (empty before Play mode).</summary>
        public Material[] ChunkMaterials => renderers?.Materials ?? new Material[0];

        /// <summary>Stops drawing every chunk, keeping them loaded (a lab's X-ray view).</summary>
        public bool ChunksHidden
        {
            get => renderers != null && renderers.Hidden;
            set
            {
                if (renderers != null)
                {
                    renderers.Hidden = value;
                }
            }
        }

        /// <summary>Where ore is placed (3D), for lab views; null when the terrain has no ores.</summary>
        public OreField Ores => ores;

        /// <summary>Where trees grow (GL30); null when the terrain has no trees.</summary>
        public TreeField Trees => trees;

        /// <summary>The terrain as generated, before edits; null when it couldn't be made (see <see cref="Problem"/>).</summary>
        public ITerrainGenerator Generator => generator;

        /// <summary>The material chunk surfaces draw with (the registry's, when the config shows materials).</summary>
        public Material SurfaceMaterial { get; private set; }

        /// <summary>The chunk under the focus point.</summary>
        public Vector3Int FocusChunk => World.Grid.WorldToChunk(transform.InverseTransformPoint(Focus.position));

        public float VoxelSize => Config.VoxelSize;

        public bool Raycast(Ray worldRay, out Vector3 worldPoint)
        {
            bool hit = Raycast(worldRay, out WorldHit worldHit);
            worldPoint = hit ? transform.TransformPoint(worldHit.Point) : default;
            return hit;
        }

        /// <summary>Where a world-space ray first meets the loaded terrain, with the chunk and voxel hit.</summary>
        public bool Raycast(Ray worldRay, out WorldHit hit)
        {
            hit = default;
            if (World == null)
            {
                return false;
            }
            var localRay = new Ray(transform.InverseTransformPoint(worldRay.origin), transform.InverseTransformDirection(worldRay.direction));
            float maxDistance = (renderDistance + 2) * World.Grid.ChunkWorldSize.magnitude * 2f;
            return World.Raycast(localRay, Config.MeshSettings, maxDistance, out hit);
        }

        public BrushResult ApplyBrush(Vector3 worldCentre, BrushSettings brush, BrushOperation operation)
        {
            return World != null ? World.ApplyBrush(transform.InverseTransformPoint(worldCentre), brush, operation) : default;
        }

        /// <summary>World position of a chunk's origin.</summary>
        public Vector3 ChunkWorldOrigin(Vector3Int coord)
        {
            return transform.TransformPoint(World.Grid.ChunkOrigin(coord));
        }

        public bool TryGetRenderer(Vector3Int coord, out ChunkRenderer chunkRenderer)
        {
            chunkRenderer = null;
            return renderers != null && renderers.TryGet(coord, out chunkRenderer);
        }

        /// <summary>
        /// True once the chunk column under a world position is loaded, meshed and has its
        /// colliders: the ground there can be stood on (M6).
        /// </summary>
        public bool HasGround(Vector3 worldPosition)
        {
            if (streamer == null)
            {
                return false;
            }
            Vector3Int coord = World.Grid.WorldToChunk(transform.InverseTransformPoint(worldPosition));
            return streamer.IsColumnSettled(new Vector2Int(coord.x, coord.z));
        }

        /// <summary>
        /// True once every chunk column within <paramref name="radius"/> metres of a world position is loaded, written
        /// (no <see cref="IColumnHold"/> holds it) and meshed (GL653: a spawn waits
        /// for the ground round it, not only under it). <paramref name="settled"/> and <paramref name="columns"/> count them.
        /// </summary>
        public bool IsSettledAround(Vector3 worldPosition, float radius, out int settled, out int columns)
        {
            settled = columns = 0;
            if (streamer == null)
            {
                return false;
            }
            Vector3Int centre = World.Grid.WorldToChunk(transform.InverseTransformPoint(worldPosition));
            int reach = Mathf.Max(0, Mathf.CeilToInt(radius / World.Grid.ChunkWorldSize.x));
            RectInt? area = Config.FixedColumns;
            for (int z = -reach; z <= reach; z++)
            {
                for (int x = -reach; x <= reach; x++)
                {
                    var column = new Vector2Int(centre.x + x, centre.z + z);
                    if (x * x + z * z > reach * reach || (area.HasValue && !area.Value.Contains(column)))
                    {
                        continue;
                    }
                    columns++;
                    if (streamer.IsColumnSettled(column, false))
                    {
                        settled++;
                    }
                }
            }
            return settled == columns;
        }

        /// <summary>How far a chunk column has got (see <see cref="WorldStreamer.ColumnState"/>).</summary>
        public void ColumnState(Vector2Int column, out int loaded, out int meshed, out bool held)
        {
            loaded = meshed = 0;
            held = false;
            streamer?.ColumnState(column, out loaded, out meshed, out held);
        }

        /// <summary>Keeps chunk columns from being shown until something has written into them (GL653); see <see cref="IColumnHold"/>.</summary>
        public void AddHold(IColumnHold hold)
        {
            if (hold != null && !holds.Contains(hold))
            {
                holds.Add(hold);
            }
        }

        public void RemoveHold(IColumnHold hold)
        {
            holds.Remove(hold);
        }

        /// <summary>True while any hold keeps the chunk column (x, z) from being shown.</summary>
        public bool IsHeld(Vector2Int column)
        {
            foreach (IColumnHold hold in holds)
            {
                if (hold.Holds(column))
                {
                    return true;
                }
            }
            return false;
        }

        private void Awake()
        {
            if (config == null)
            {
                UnityEngine.Debug.LogError($"{nameof(WorldView)} on '{name}' has no {nameof(WorldConfig)} assigned.", this);
                enabled = false;
                return;
            }

            runtimeConfig = Instantiate(config);
            runtimeConfig.name = $"{config.name} (Play mode copy)";
            // e.g. a new game's seed (GL203), before the first chunk is generated.
            foreach (IWorldConfigOverride change in GetComponents<IWorldConfigOverride>())
            {
                change.Apply(runtimeConfig);
            }
            renderers = new ChunkRendererPool(transform, chunkColliders, RenderMaterials());
            StartWorld();
        }

        private void OnEnable()
        {
            if (Config != null)
            {
                Config.Changed += OnConfigChanged;
            }
        }

        private void OnDisable()
        {
            if (Config != null)
            {
                Config.Changed -= OnConfigChanged;
            }
        }

        private void OnDestroy()
        {
            // The scene is going: free the jobs' native memory, leave the renderers to Unity.
            streamer?.Dispose();
            streamer = null;
            if (runtimeConfig != null)
            {
                Destroy(runtimeConfig);
            }
        }

        private void Update()
        {
            using FrameCost.Scope cost = FrameCost.Of("Streaming (WorldView.Update)");
            FrameBudget.StartFrame(Time.frameCount);
            if (World == null || Focus == null)
            {
                return;
            }

            if (regenerateRequested)
            {
                regenerateRequested = false;
                remeshRequested = false;
                renderers.SetMaterials(RenderMaterials());
                StopWorld();
                StartWorld();
            }
            else if (remeshRequested)
            {
                remeshRequested = false;
                renderers.SetMaterials(RenderMaterials());
                streamer.SealEdges = Config.SealEdges;
                streamer.RemeshAll();
            }

            streamer.DetailDistance = EffectiveDetailDistance;
            streamer.Hurry = Hurry;
            streamer.Update(FocusLocal);
        }

        // After the frame's edits (tools and the player edit in Update).
        private void LateUpdate()
        {
            using FrameCost.Scope cost = FrameCost.Of("Chunk drawing (WorldView.LateUpdate)");
            using (FrameCost.Scope control = FrameCost.Of("control: empty scope"))
            {
            }
            if (streamer != null && Focus != null)
            {
                streamer.RebuildEdited(FocusLocal);
            }
        }

        private Vector3 FocusLocal => transform.InverseTransformPoint(Focus.position);

        // The chunk materials for the config, remembering the surface one for the coarse terrain (P7c).
        private Material[] RenderMaterials()
        {
            Material[] materials = TerrainRenderMaterials.For(chunkMaterials, Config);
            SurfaceMaterial = materials != null && materials.Length > 0 ? materials[0] : null;
            return materials;
        }

        private void StartWorld()
        {
            if (!ChunkIndexBudget.Fits16Bit(Config.ChunkSize) && !SystemInfo.supports32bitsIndexBuffer)
            {
                UnityEngine.Debug.LogWarning(
                    $"{Config.ChunkSize.x}x{Config.ChunkSize.y}x{Config.ChunkSize.z} chunks can need up to " +
                    $"{ChunkIndexBudget.MaxVertices(Config.ChunkSize):N0} vertices, but this GPU has no 32-bit index buffers; " +
                    "use 16³ chunks or smaller.", this);
            }
            World = new World(Config.ChunkSize, Config.VoxelSize, Config.CreateStorage);
            terrainFingerprint = TerrainFingerprint();
            CreateGenerator();
            var pipeline = new ChunkPipeline(World.Grid, generator, Config.Terrain.Layers, ores, World.PreferredFormat, World.StorageFactory, trees, Config.Terrain.StartArea, boulders);
            streamer = new WorldStreamer(World, pipeline, renderers, () => Config.MeshSettings, new StreamingSettings
            {
                RenderDistance = renderDistance,
                HeightInChunks = Config.WorldHeightInChunks,
                MaxJobsInFlight = maxJobsInFlight,
                FrameBudgetMilliseconds = frameBudgetMilliseconds,
                LoadingBudgetMilliseconds = loadingBudgetMilliseconds,
                FarLoadingBudgetMilliseconds = farLoadingBudgetMilliseconds,
                OverlayRadius = overlayRadius,
                Colliders = chunkColliders,
                ColliderRadius = colliderRadius,
                MaxEditsPerFrame = 32,
                FixedColumns = Config.FixedColumns,
                SealEdges = Config.SealEdges,
                SparseChunks = true,
            });
            streamer.Hold = IsHeld;
            streamer.ChunkLoaded += coord => ChunkLoaded?.Invoke(coord);
            streamer.ChunkUnloaded += coord => ChunkUnloaded?.Invoke(coord);
            streamer.ChunkMeshed += (coord, chunkRenderer) => ChunkMeshed?.Invoke(coord, chunkRenderer);
            streamer.ProvenLayersChanged += column => ProvenLayersChanged?.Invoke(column);
        }

        // Waits for every job and pools every renderer; the world's data goes with it.
        private void StopWorld()
        {
            streamer?.UnloadAll();
            streamer?.Dispose();
            streamer = null;

            // Edits go with the old terrain; their memory goes back to the pool for the new one.
            World?.Clear();
        }

        private void CreateGenerator()
        {
            try
            {
                generator = TerrainGenerators.Create(Config.Terrain);
                ores = OreField.Create(Config.Terrain, generator);
                // Trees keep off the large boulders (GL974).
                BoulderField large = BoulderField.Create(Config.Terrain, generator, Config.VoxelSize);
                trees = TreeField.Create(Config.Terrain, generator, large);
                boulders = StampFields.Combine(large, RiverDebris.Create(Config.Terrain, generator));
                Problem = null;
            }
            catch (Exception exception) when (exception is InvalidOperationException || exception is ArgumentException)
            {
                // e.g. the heightmap generator with no heightmap: load empty chunks and say why.
                generator = null;
                ores = null;
                trees = null;
                boulders = null;
                Problem = exception.Message;
            }
        }

        // Only the terrain-shaping values force a regenerate; the rest just remesh.
        private string TerrainFingerprint()
        {
            return $"{Config.ChunkSize}|{Config.VoxelSize}|{Config.WorldHeightInChunks}|{Config.Storage}|{Config.OctreeMaxDepth}|{Config.FixedColumns}|" +
                   JsonUtility.ToJson(Config.Terrain);
        }

        private void OnConfigChanged()
        {
            if (TerrainFingerprint() != terrainFingerprint)
            {
                regenerateRequested = true;
            }
            else
            {
                remeshRequested = true;
            }
        }
    }
}
