using System.Collections.Generic;
using Clube.Core;
using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// Makes worktop terrain (<see cref="VoxelMaterial.IsWorktop"/>: a tree's stump, GL36, or Flat Rock
    /// chiselled from a surface rock, GL88) usable like a station. A worktop is only terrain data, so when <see cref="PlayerInteractor"/> aims
    /// at a chunk's surface this finds the worktop samples there, takes the connected piece as
    /// one stump, and hands back a <see cref="StationObject"/> made for it the first time. The
    /// station keeps what's been put on it for as long as the game runs.
    /// </summary>
    public class StumpWorktops : MonoBehaviour
    {
        /// <summary>A worktop material other than the stump, with its own name and recipes (GL88).</summary>
        [System.Serializable]
        public class Kind
        {
            public VoxelMaterial Material;
            public string Name = "Flat Rock";
            public StationKind Station = StationKind.FlatRock;
            public List<Recipe> Recipes = new List<Recipe>();
        }

        /// <summary>The material of a claimed stump's twine bands (prototype, item 8), found in the registry by name.</summary>
        public const string TwineName = "Stump twine";

        // The largest stump looked at, in samples; a safety stop for the search.
        private const int MaxSamples = 4096;

        private static readonly Vector3Int[] Neighbours = BuildNeighbours();

        [Tooltip("What can be made at a stump.")]
        [SerializeField]
        private List<Recipe> recipes = new List<Recipe>();

        [Tooltip("Other worktop materials (Flat Rock, GL88): what each is called and what can be made at it. Any other worktop is a stump.")]
        [SerializeField]
        private List<Kind> kinds = new List<Kind>();

        private readonly Dictionary<Vector3Int, StationObject> stations = new Dictionary<Vector3Int, StationObject>();
        private readonly Dictionary<Vector3Int, UnclaimedWorksite> unclaimed = new Dictionary<Vector3Int, UnclaimedWorksite>();
        private readonly HashSet<Vector3Int> seen = new HashSet<Vector3Int>();
        private readonly Dictionary<Vector3Int, bool> claimedSamples = new Dictionary<Vector3Int, bool>();
        private int claimsFrame = -1;
        private readonly Stack<Vector3Int> pending = new Stack<Vector3Int>();

        /// <summary>The samples of the worktop piece the last <see cref="Find"/> found, for the interact outline (GL368).</summary>
        public IReadOnlyCollection<Vector3Int> LastPiece => seen;

        /// <summary>The worktop under a ray hit on the terrain, or null when it isn't one.</summary>
        public IInteractable Find(RaycastHit hit)
        {
            WorldView view = hit.collider.GetComponentInParent<WorldView>();
            if (view == null || !view.IsReady)
            {
                return null;
            }

            World world = view.World;
            MaterialRegistry registry = view.Config.Materials;
            if (registry == null)
            {
                return null;
            }

            // The surface lies between samples: look at the ones around the hit, from just inside it.
            Vector3 local = view.transform.InverseTransformPoint(hit.point - hit.normal * view.VoxelSize * 0.5f);
            Vector3Int near = world.Grid.WorldToNearestSample(local);
            bool found = false;
            Vector3Int start = default;
            float best = float.PositiveInfinity;
            for (int z = -1; z <= 1; z++)
            {
                for (int y = -1; y <= 1; y++)
                {
                    for (int x = -1; x <= 1; x++)
                    {
                        Vector3Int sample = near + new Vector3Int(x, y, z);
                        // Only a bare top counts (GL240): wood still standing on the stump keeps it from being used.
                        if (!IsWorktopSample(world, registry, view.Config.IsoLevel, sample)
                            || !IsOpenAbove(world, view.Config.IsoLevel, sample))
                        {
                            continue;
                        }
                        float distance = (world.Grid.SampleToWorld(sample) - local).sqrMagnitude;
                        if (distance < best)
                        {
                            best = distance;
                            start = sample;
                            found = true;
                        }
                    }
                }
            }
            if (!found)
            {
                return null;
            }

            Vector3Int key = LowestSample(world, registry, view.Config.IsoLevel, start);
            // A stump is claimed before it can be used (prototype, backlog 2026-11-24 item 8): its twine bands say so.
            VoxelMaterial twine = registry.Find(TwineName);
            if (twine != null && KindOf(world.GetMaterial(key)) == null && !WorksiteClaim.IsClaimed(world, seen, twine.Id, twine.Id))
            {
                if (!unclaimed.TryGetValue(key, out UnclaimedWorksite notice))
                {
                    float iso = view.Config.IsoLevel;
                    // The piece last found is this stump's: it is the one under the crosshair when the claim is made.
                    notice = new UnclaimedWorksite("stump", () => WorksiteClaim.ClaimStump(world, new List<Vector3Int>(seen), iso, twine.Id));
                    unclaimed[key] = notice;
                }
                return notice;
            }
            if (!stations.TryGetValue(key, out StationObject station) || station == null)
            {
                Kind kind = KindOf(world.GetMaterial(key));
                var made = new GameObject(kind != null ? kind.Name + " worktop" : "Stump worktop");
                made.transform.SetParent(transform, false);
                made.transform.position = view.transform.TransformPoint(world.Grid.SampleToWorld(key));
                station = made.AddComponent<StationObject>();
                if (kind != null)
                {
                    // The flat rock takes a hammer fitted to it (GL703).
                    station.Configure(kind.Name, kind.Station, kind.Recipes, upgradable: kind.Station == StationKind.FlatRock);
                }
                else
                {
                    station.Configure("Stump", StationKind.Worktop, recipes);
                    // GL956: a claimed stump is only let go from its screen.
                    Vector3Int at = key;
                    StationObject made2 = station;
                    station.Unclaim = () => UnclaimStump(view, at, made2);
                }
                stations[key] = station;
            }
            return station;
        }

        // GL956: the twine comes back off the stump at this key and its station goes, so it can be claimed again or cut away.
        private void UnclaimStump(WorldView view, Vector3Int key, StationObject station)
        {
            VoxelMaterial twine = view.Config.Materials != null ? view.Config.Materials.Find(TwineName) : null;
            if (twine == null)
            {
                return;
            }
            if (IsWorktopSample(view.World, view.Config.Materials, view.Config.IsoLevel, key))
            {
                LowestSample(view.World, view.Config.Materials, view.Config.IsoLevel, key);
                WorksiteClaim.Unclaim(view.World, new List<Vector3Int>(seen), twine.Id, twine.Id);
            }
            stations.Remove(key);
            unclaimed.Remove(key);
            if (station != null)
            {
                Destroy(station.gameObject);
            }
        }

        /// <summary>
        /// GL956: whether this sample is part of a claimed stump (its piece of worktop wood carries twine), so tools leave it
        /// alone. A piece's answer is kept for every sample of it for the rest of the frame.
        /// </summary>
        public bool IsClaimedStump(World world, MaterialRegistry registry, float iso, Vector3Int sample)
        {
            if (claimsFrame != Time.frameCount)
            {
                claimsFrame = Time.frameCount;
                claimedSamples.Clear();
            }
            if (claimedSamples.TryGetValue(sample, out bool known))
            {
                return known;
            }
            VoxelMaterial twine = registry != null ? registry.Find(TwineName) : null;
            if (twine == null || !IsWorktopSample(world, registry, iso, sample) || KindOf(world.GetMaterial(sample)) != null)
            {
                return false;
            }
            var piece = new HashSet<Vector3Int> { sample };
            var open = new Stack<Vector3Int>();
            open.Push(sample);
            bool claimed = false;
            while (open.Count > 0 && piece.Count < MaxSamples)
            {
                Vector3Int at = open.Pop();
                claimed |= world.GetMaterial(at) == twine.Id;
                foreach (Vector3Int step in Neighbours)
                {
                    Vector3Int next = at + step;
                    if (!piece.Contains(next) && IsWorktopSample(world, registry, iso, next))
                    {
                        piece.Add(next);
                        open.Push(next);
                    }
                }
            }
            foreach (Vector3Int part in piece)
            {
                claimedSamples[part] = claimed;
            }
            return claimed;
        }

        private Kind KindOf(byte? material)
        {
            foreach (Kind kind in kinds)
            {
                if (kind.Material != null && material.HasValue && kind.Material.Id == material.Value)
                {
                    return kind;
                }
            }
            return null;
        }

        // The connected piece of worktop samples is one stump; its lowest sample names it.
        private Vector3Int LowestSample(World world, MaterialRegistry registry, float iso, Vector3Int start)
        {
            seen.Clear();
            pending.Clear();
            seen.Add(start);
            pending.Push(start);
            Vector3Int lowest = start;
            while (pending.Count > 0 && seen.Count < MaxSamples)
            {
                Vector3Int sample = pending.Pop();
                if (IsLower(sample, lowest))
                {
                    lowest = sample;
                }
                foreach (Vector3Int step in Neighbours)
                {
                    Vector3Int next = sample + step;
                    if (!seen.Contains(next) && IsWorktopSample(world, registry, iso, next))
                    {
                        seen.Add(next);
                        pending.Push(next);
                    }
                }
            }
            return lowest;
        }

        private static bool IsLower(Vector3Int a, Vector3Int b)
        {
            if (a.y != b.y)
            {
                return a.y < b.y;
            }
            return a.x != b.x ? a.x < b.x : a.z < b.z;
        }

        // Whether the sample over this one is air: the worktop's top is bare there.
        private static bool IsOpenAbove(World world, float iso, Vector3Int sample)
        {
            float? above = world.GetDensity(sample + Vector3Int.up);
            return !above.HasValue || above.Value < iso;
        }

        private static bool IsWorktopSample(World world, MaterialRegistry registry, float iso, Vector3Int sample)
        {
            float? density = world.GetDensity(sample);
            if (!density.HasValue || density.Value < iso)
            {
                return false;
            }
            byte? id = world.GetMaterial(sample);
            if (!id.HasValue)
            {
                return false;
            }
            VoxelMaterial material = registry.Get(id.Value);
            return material != null && material.IsWorktop;
        }

        private static Vector3Int[] BuildNeighbours()
        {
            var steps = new List<Vector3Int>();
            for (int z = -1; z <= 1; z++)
            {
                for (int y = -1; y <= 1; y++)
                {
                    for (int x = -1; x <= 1; x++)
                    {
                        if (x != 0 || y != 0 || z != 0)
                        {
                            steps.Add(new Vector3Int(x, y, z));
                        }
                    }
                }
            }
            return steps.ToArray();
        }
    }
}
