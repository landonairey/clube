using System;
using System.Collections.Generic;
using Clube.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Clube.Debug
{
    /// <summary>
    /// The ore view's node marks (O7; GL948): a cross at each node's centroid and rings at 1σ, 2σ and 3σ, only for the parcels
    /// within <see cref="NearParcels"/> of the viewer's (a 7 x 7 square). Each parcel is its own line mesh, holding the nodes
    /// centred in it, so crossing into the next parcel builds one new row (a few parcels a frame) instead of the whole area:
    /// rebuilding everything near the loaded chunks on every chunk load took 74 ms a time and stuttered. Nodes come from
    /// the seeded ore field, not the loaded chunks, so streaming doesn't rebuild anything.
    /// </summary>
    internal sealed class OreNodeRings : IDisposable
    {
        /// <summary>Parcels each way from the viewer's that are marked (GL948: 3, a 7 x 7 square).</summary>
        public const int NearParcels = 3;

        // Parcels built per frame, nearest first: one parcel's nodes over the whole height take about 4 ms (GL948).
        private const int ParcelsPerFrame = 1;

        private const int RingSegments = 32;
        private const float CrossSize = 0.5f;

        private readonly Transform parent;
        private readonly Material material;
        private readonly Dictionary<Vector2Int, Built> parcels = new Dictionary<Vector2Int, Built>();
        private readonly List<Vector2Int> far = new List<Vector2Int>();
        private readonly List<OreNode> nodes = new List<OreNode>();
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Color32> colors = new List<Color32>();
        private readonly List<int> indices = new List<int>();
        private float builtMinY = float.NaN;
        private float builtMaxY = float.NaN;
        private bool builtWithMeshes;
        private bool builtWithSpread;

        public OreNodeRings(Transform parent, Material material)
        {
            this.parent = parent;
            this.material = material;
        }

        /// <summary>The nodes in the parcels built so far.</summary>
        public int NodeCount { get; private set; }

        /// <summary>
        /// Builds what's missing round <paramref name="viewer"/> (local X,Z) and drops parcels gone out of range.
        /// <paramref name="drawMeshes"/> false only counts the nodes (the panel's readout). <paramref name="heights"/> is the
        /// loaded area's vertical span; when it changes everything is built again.
        /// </summary>
        public void Update(OreField ores, MaterialRegistry registry, Vector2 viewer, float parcelSize, Bounds heights,
            bool drawMeshes, bool showSpread)
        {
            if (ores == null)
            {
                return;
            }
            if (heights.min.y != builtMinY || heights.max.y != builtMaxY || drawMeshes != builtWithMeshes || showSpread != builtWithSpread)
            {
                Clear();
                builtMinY = heights.min.y;
                builtMaxY = heights.max.y;
                builtWithMeshes = drawMeshes;
                builtWithSpread = showSpread;
            }

            var centre = new Vector2Int(Mathf.FloorToInt(viewer.x / parcelSize), Mathf.FloorToInt(viewer.y / parcelSize));
            far.Clear();
            foreach (Vector2Int parcel in parcels.Keys)
            {
                if (Mathf.Abs(parcel.x - centre.x) > NearParcels || Mathf.Abs(parcel.y - centre.y) > NearParcels)
                {
                    far.Add(parcel);
                }
            }
            foreach (Vector2Int parcel in far)
            {
                Remove(parcel);
            }

            // Nearest first: the viewer's parcel, then each square ring outwards.
            int built = 0;
            for (int reach = 0; reach <= NearParcels && built < ParcelsPerFrame; reach++)
            {
                for (int z = -reach; z <= reach && built < ParcelsPerFrame; z++)
                {
                    for (int x = -reach; x <= reach && built < ParcelsPerFrame; x++)
                    {
                        if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != reach)
                        {
                            continue;
                        }
                        Vector2Int parcel = centre + new Vector2Int(x, z);
                        if (!parcels.ContainsKey(parcel))
                        {
                            Build(parcel, ores, registry, parcelSize);
                            built++;
                        }
                    }
                }
            }
        }

        /// <summary>Drops every parcel's mesh.</summary>
        public void Clear()
        {
            foreach (Built built in parcels.Values)
            {
                built.Lines?.Dispose();
            }
            parcels.Clear();
            NodeCount = 0;
        }

        public void Dispose()
        {
            Clear();
        }

        private void Remove(Vector2Int parcel)
        {
            Built built = parcels[parcel];
            built.Lines?.Dispose();
            NodeCount -= built.Count;
            parcels.Remove(parcel);
        }

        private void Build(Vector2Int parcel, OreField ores, MaterialRegistry registry, float parcelSize)
        {
            float x0 = parcel.x * parcelSize;
            float z0 = parcel.y * parcelSize;
            var area = new Bounds();
            area.SetMinMax(new Vector3(x0, builtMinY, z0), new Vector3(x0 + parcelSize, builtMaxY, z0 + parcelSize));
            nodes.Clear();
            ores.CollectNodes(area, nodes);
            vertices.Clear();
            colors.Clear();
            indices.Clear();
            int count = 0;
            foreach (OreNode node in nodes)
            {
                // A node belongs to the parcel holding its centre, so one reaching into two is drawn once.
                Vector3 c = node.Centre;
                if (c.x < x0 || c.x >= x0 + parcelSize || c.z < z0 || c.z >= z0 + parcelSize)
                {
                    continue;
                }
                count++;
                if (!builtWithMeshes)
                {
                    continue;
                }
                Color32 color = OreDebugView.ColorOf(registry, node.Material);
                for (int axis = 0; axis < 3; axis++)
                {
                    Vector3 direction = Vector3.zero;
                    direction[axis] = CrossSize;
                    AddLine(c - direction, c + direction, color);
                }
                if (builtWithSpread)
                {
                    for (int sigmas = 1; sigmas <= 3; sigmas++)
                    {
                        Color32 ringColor = color;
                        ringColor.a = (byte)(255 / sigmas);
                        AddRings(c, node.Spread * sigmas, ringColor);
                    }
                }
            }

            LabMeshObject lines = null;
            if (vertices.Count > 0)
            {
                lines = new LabMeshObject(parent, $"Ore Nodes {parcel.x},{parcel.y}", material);
                Mesh mesh = lines.Mesh;
                mesh.indexFormat = vertices.Count > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16;
                mesh.SetVertices(vertices);
                mesh.SetColors(colors);
                mesh.SetIndices(indices, MeshTopology.Lines, 0);
                mesh.RecalculateBounds();
                lines.Visible = true;
            }
            parcels[parcel] = new Built(lines, count);
            NodeCount += count;
        }

        private void AddLine(Vector3 from, Vector3 to, Color32 color)
        {
            indices.Add(vertices.Count);
            vertices.Add(from);
            colors.Add(color);
            indices.Add(vertices.Count);
            vertices.Add(to);
            colors.Add(color);
        }

        // An ellipse in each axis plane, with the node's σ per axis as radii.
        private void AddRings(Vector3 centre, Vector3 radii, Color32 color)
        {
            for (int plane = 0; plane < 3; plane++)
            {
                int a = plane;
                int b = (plane + 1) % 3;
                Vector3 previous = Vector3.zero;
                for (int i = 0; i <= RingSegments; i++)
                {
                    float angle = i * Mathf.PI * 2f / RingSegments;
                    Vector3 point = centre;
                    point[a] += Mathf.Cos(angle) * radii[a];
                    point[b] += Mathf.Sin(angle) * radii[b];
                    if (i > 0)
                    {
                        AddLine(previous, point, color);
                    }
                    previous = point;
                }
            }
        }

        private readonly struct Built
        {
            public readonly LabMeshObject Lines;
            public readonly int Count;

            public Built(LabMeshObject lines, int count)
            {
                Lines = lines;
                Count = count;
            }
        }
    }
}
