using System.Collections.Generic;
using Clube.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Clube.Debug
{
    /// <summary>
    /// WorldLab's ore view (O7, O8): marks every ore node within 3 parcels of the viewer (GL948; a cross at
    /// the centroid, and rings at 1σ, 2σ and 3σ in each axis plane, in the ore's debug colour),
    /// and an X-ray mode that hides the terrain and shows each solid ore sample as a small
    /// cube. Also counts solid samples per material in every loaded chunk for the panel's ore
    /// readout. Reads the world view's public data only (A4).
    /// </summary>
    /// <remarks>
    /// Chunks are scanned once when they load or rebuild and the results kept, so an edit
    /// rescans one chunk, not the world.
    /// </remarks>
    [RequireComponent(typeof(WorldView))]
    public class OreDebugView : MonoBehaviour
    {
        // Frames the counts keep updating after the panel last read them.
        private const int ScanWhileReadFrames = 30;

        // Milliseconds a frame may spend counting chunks (GL74): a whole world at once stalled 0.6 s.
        private const double ScanBudgetMilliseconds = 2.0;

        // A parcel's width where the scene has no land grid: PlayerParcels' default 8 chunks of 4 m.
        private const float FallbackParcelSize = 32f;

        [Tooltip("Mark each ore node: a cross at its centroid.")]
        [SerializeField]
        private bool showNodes;

        [Tooltip("Rings at 1σ, 2σ and 3σ around each node.")]
        [SerializeField]
        private bool showSpread = true;

        [Tooltip("Hide the terrain and show solid ore samples only.")]
        [SerializeField]
        private bool xRay;

        [Tooltip("Size of an X-ray cube, as a share of the voxel size.")]
        [SerializeField, Range(0.1f, 1f)]
        private float cubeSize = 0.5f;

        [Tooltip("Material that shows vertex colours (LabVertexColor).")]
        [SerializeField]
        private Material vertexColorMaterial;

        private readonly Dictionary<Vector3Int, ChunkScan> scans = new Dictionary<Vector3Int, ChunkScan>();
        private readonly HashSet<Vector3Int> dirty = new HashSet<Vector3Int>();
        private readonly List<Vector3Int> scanned = new List<Vector3Int>();
        private readonly System.Diagnostics.Stopwatch scanClock = new System.Diagnostics.Stopwatch();
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Color32> colors = new List<Color32>();
        private readonly List<int> indices = new List<int>();
        private readonly int[] loadedCounts = new int[MaterialRegistry.MaxMaterials];
        private readonly bool[] wanted = new bool[MaterialRegistry.MaxMaterials];

        private WorldView worldView;
        private OreNodeRings rings;
        private LabMeshObject oreCubes;
        private bool nodesChanged = true;
        private bool cubesChanged = true;
        private bool terrainHidden;
        private Clube.Game.PlayerParcels parcels;
        private bool parcelsLookedUp;

        // The last frame something read the counts; scanning stops a while after nobody does.
        private int countsReadFrame = -ScanWhileReadFrames;

        /// <summary>Solid samples per material id over every loaded chunk (border samples count once per chunk).</summary>
        public IReadOnlyList<int> LoadedCounts
        {
            get
            {
                countsReadFrame = Time.frameCount;
                return loadedCounts;
            }
        }

        public bool ShowNodes
        {
            get => showNodes;
            set => Set(ref showNodes, value);
        }

        public bool ShowSpread
        {
            get => showSpread;
            set => Set(ref showSpread, value);
        }

        public bool XRay
        {
            get => xRay;
            set => Set(ref xRay, value);
        }

        /// <summary>The ore nodes within 3 parcels of the viewer (GL948), as last drawn.</summary>
        public int NodeCount => rings != null ? rings.NodeCount : 0;

        /// <summary>Loaded chunks still waiting to be counted; the counts are partial until this is 0.</summary>
        public int ChunksToCount => dirty.Count;

        /// <summary>Solid samples per material id in one loaded chunk, or null if it hasn't been scanned.</summary>
        public IReadOnlyList<int> CountsFor(Vector3Int coord)
        {
            countsReadFrame = Time.frameCount;
            return scans.TryGetValue(coord, out ChunkScan scan) ? scan.Counts : null;
        }

        private void Awake()
        {
            worldView = GetComponent<WorldView>();
        }

        private void OnEnable()
        {
            worldView.ChunkLoaded += OnChunkLoaded;
            worldView.ChunkUnloaded += OnChunkUnloaded;
            worldView.ChunkMeshed += OnChunkMeshed;
            if (worldView.World != null)
            {
                foreach (Vector3Int coord in worldView.World.Chunks.Keys)
                {
                    OnChunkLoaded(coord);
                }
            }
        }

        private void OnDisable()
        {
            worldView.ChunkLoaded -= OnChunkLoaded;
            worldView.ChunkUnloaded -= OnChunkUnloaded;
            worldView.ChunkMeshed -= OnChunkMeshed;
            scans.Clear();
            dirty.Clear();
            SetTerrainHidden(false);
            rings?.Clear();
            if (oreCubes != null)
            {
                oreCubes.Visible = false;
            }
        }

        private void OnDestroy()
        {
            rings?.Dispose();
            oreCubes?.Dispose();
        }

        // Called by Unity whenever an Inspector value changes, including in Play mode.
        private void OnValidate()
        {
            nodesChanged = true;
            cubesChanged = true;
        }

        private void LateUpdate()
        {
            if (worldView.World == null)
            {
                return;
            }

            // Scanning reads every sample of a chunk, so only while the counts or the X-ray are in use.
            bool scanning = xRay || Time.frameCount - countsReadFrame < ScanWhileReadFrames;
            if (dirty.Count > 0 && scanning)
            {
                ScanDirtyChunks();
                // The X-ray cubes are rebuilt once the pass is through, not every frame of it.
                cubesChanged |= dirty.Count == 0;
            }
            // Node marks, only while they show or are counted, and only near the viewer (GL948).
            if (nodesChanged)
            {
                nodesChanged = false;
                rings?.Clear();
            }
            if ((showNodes || scanning) && worldView.World.LoadedCount > 0)
            {
                UpdateNodes();
            }
            else if (!showNodes && !scanning)
            {
                rings?.Clear();
            }
            if (cubesChanged)
            {
                cubesChanged = false;
                RebuildCubes();
            }

            SetTerrainHidden(xRay);
        }

        private void OnChunkLoaded(Vector3Int coord)
        {
            dirty.Add(coord);
        }

        // A rebuilt mesh means the chunk may have been edited: count it again.
        private void OnChunkMeshed(Vector3Int coord, ChunkRenderer chunkRenderer)
        {
            dirty.Add(coord);
        }

        private void OnChunkUnloaded(Vector3Int coord)
        {
            if (scans.TryGetValue(coord, out ChunkScan scan))
            {
                AddCounts(scan, -1);
                scans.Remove(coord);
            }
            dirty.Remove(coord);
            cubesChanged = true;
        }

        private void ScanDirtyChunks()
        {
            MaterialRegistry registry = worldView.Config.Materials;
            System.Array.Clear(wanted, 0, wanted.Length);
            if (registry != null)
            {
                foreach (VoxelMaterial material in registry.Materials)
                {
                    if (material != null && material.Category == VoxelMaterialCategory.Ore)
                    {
                        wanted[material.Id] = true;
                    }
                }
            }

            // A few milliseconds of chunks a frame; the totals are kept as running sums, so a
            // rescanned chunk swaps its old counts for its new ones.
            float iso = worldView.Config.IsoLevel;
            scanned.Clear();
            scanClock.Restart();
            foreach (Vector3Int coord in dirty)
            {
                if (scanClock.Elapsed.TotalMilliseconds > ScanBudgetMilliseconds)
                {
                    break;
                }
                scanned.Add(coord);
                if (!worldView.World.TryGetChunk(coord, out Chunk chunk))
                {
                    continue;
                }
                if (scans.TryGetValue(coord, out ChunkScan scan))
                {
                    AddCounts(scan, -1);
                }
                else
                {
                    scan = new ChunkScan();
                    scans.Add(coord, scan);
                }
                MaterialCensus.Count(chunk, iso, scan.Counts, wanted, scan.OreSamples);
                scan.OreMaterials.Clear();
                foreach (Vector3Int sample in scan.OreSamples)
                {
                    scan.OreMaterials.Add(chunk.GetMaterial(sample));
                }
                AddCounts(scan, 1);
            }
            foreach (Vector3Int coord in scanned)
            {
                dirty.Remove(coord);
            }
        }

        // Adds (sign 1) or takes away (-1) one chunk's counts from the loaded totals.
        private void AddCounts(ChunkScan scan, int sign)
        {
            for (int i = 0; i < loadedCounts.Length; i++)
            {
                loadedCounts[i] += sign * scan.Counts[i];
            }
        }

        // The node marks round the viewer (GL948): only the 7 x 7 parcels near the camera, built a few parcels a frame.
        private void UpdateNodes()
        {
            Camera viewer = Camera.main;
            if (viewer == null)
            {
                return;
            }
            rings ??= new OreNodeRings(transform, vertexColorMaterial);
            Vector3 local = worldView.transform.InverseTransformPoint(viewer.transform.position);
            // The world's whole height: nodes are seeded, not loaded, so this never changes while playing.
            var heights = new Bounds();
            heights.SetMinMax(Vector3.zero, new Vector3(0f, worldView.World.Grid.ChunkWorldSize.y * worldView.Config.WorldHeightInChunks, 0f));
            rings.Update(worldView.Ores, worldView.Config.Materials, new Vector2(local.x, local.z), ParcelSize(), heights,
                showNodes, showSpread);
        }

        // A cube at every solid ore sample, as one triangle mesh.
        private void RebuildCubes()
        {
            if (!xRay)
            {
                if (oreCubes != null)
                {
                    oreCubes.Visible = false;
                }
                return;
            }

            oreCubes ??= new LabMeshObject(transform, "Ore Samples", vertexColorMaterial);
            vertices.Clear();
            colors.Clear();
            indices.Clear();
            MaterialRegistry registry = worldView.Config.Materials;
            float voxelSize = worldView.Config.VoxelSize;
            float half = voxelSize * cubeSize * 0.5f;
            foreach (KeyValuePair<Vector3Int, ChunkScan> entry in scans)
            {
                Vector3 origin = worldView.World.Grid.ChunkOrigin(entry.Key);
                ChunkScan scan = entry.Value;
                for (int i = 0; i < scan.OreSamples.Count; i++)
                {
                    AddCube(origin + (Vector3)scan.OreSamples[i] * voxelSize, half, ColorOf(registry, scan.OreMaterials[i]));
                }
            }

            Mesh mesh = oreCubes.Mesh;
            mesh.Clear();
            mesh.indexFormat = vertices.Count > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
            oreCubes.Visible = true;
        }

        // The player's land grid width, or PlayerParcels' default (8 chunks of 4 m) where the scene has none.
        private float ParcelSize()
        {
            if (parcels == null && !parcelsLookedUp)
            {
                parcelsLookedUp = true;
                parcels = FindAnyObjectByType<Clube.Game.PlayerParcels>();
            }
            return parcels != null && parcels.Parcels != null ? parcels.Parcels.Size : FallbackParcelSize;
        }

        private void AddCube(Vector3 centre, float half, Color32 color)
        {
            int start = vertices.Count;
            for (int corner = 0; corner < 8; corner++)
            {
                vertices.Add(centre + new Vector3((corner & 1) == 0 ? -half : half, (corner & 2) == 0 ? -half : half, (corner & 4) == 0 ? -half : half));
                colors.Add(color);
            }
            foreach (int index in CubeTriangles)
            {
                indices.Add(start + index);
            }
        }

        // Corner bits: x = 1, y = 2, z = 4; clockwise from outside, as Unity's front faces are.
        private static readonly int[] CubeTriangles =
        {
            0, 2, 3, 0, 3, 1, // -z
            4, 5, 7, 4, 7, 6, // +z
            0, 4, 6, 0, 6, 2, // -x
            1, 3, 7, 1, 7, 5, // +x
            0, 1, 5, 0, 5, 4, // -y
            2, 6, 7, 2, 7, 3, // +y
        };

        internal static Color32 ColorOf(MaterialRegistry registry, byte id)
        {
            VoxelMaterial material = registry != null ? registry.Get(id) : null;
            return material != null ? material.DebugColor : Color.magenta;
        }

        private void SetTerrainHidden(bool hidden)
        {
            if (hidden == terrainHidden)
            {
                return;
            }
            terrainHidden = hidden;
            // Chunks loaded later are drawn by the same regions, so they stay hidden too (GL776).
            worldView.ChunksHidden = hidden;
        }

        private void Set(ref bool field, bool value)
        {
            if (field == value)
            {
                return;
            }
            field = value;
            nodesChanged = true;
            cubesChanged = true;
        }

        /// <summary>What one chunk's scan found.</summary>
        private sealed class ChunkScan
        {
            public readonly int[] Counts = new int[MaterialRegistry.MaxMaterials];
            public readonly List<Vector3Int> OreSamples = new List<Vector3Int>();
            public readonly List<byte> OreMaterials = new List<byte>();
        }
    }
}
