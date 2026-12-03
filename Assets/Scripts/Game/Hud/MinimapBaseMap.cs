using System;
using System.Collections.Generic;
using Clube.Core;
using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// The minimap's base map (GL980): a square of the world round the player, read from the world's data
    /// (<see cref="MinimapSurface"/>: heights, ground colours, water, trees, ore, boulders) and stamped by the
    /// <see cref="IMinimapFeatureSource"/>s (bushes, buildings, towns) into three textures the sketch shader draws from.
    /// The square is larger than the map shows, so it is read again only when the player has walked far enough from
    /// its middle, when the world was edited near it, or now and then for what grows and flows; each read is spread
    /// over frames, and the last picture stays up meanwhile.
    /// </summary>
    public sealed class MinimapBaseMap : IDisposable
    {
        /// <summary>Metres a column of the base map covers.</summary>
        public const float CellSize = 1f;

        /// <summary>Outline cells per column a side: bushes and walls keep their shape.</summary>
        public const int Detail = 2;

        // Seconds a redraw waits after an edit near the player, after chunks loaded, and at most between redraws.
        private const float EditWait = 1f;
        private const float LoadWait = 6f;
        private const float Refresh = 20f;

        private readonly float slack;
        private readonly MinimapSurface surface;
        private readonly MinimapFeatureCanvas canvas;
        private readonly List<IMinimapFeatureSource> sources = new List<IMinimapFeatureSource>();
        private readonly Texture2D heights, ground, features;
        private readonly Color32[] featurePixels;
        private SlicedWork drawing;
        private Vector2 drawingOrigin;
        private World watched;
        private WorldView watchedView;
        private bool edited, loaded;
        private float lastDrawn = float.NegativeInfinity;

        /// <param name="window">Metres the picture shown spans (the turning square's diagonal).</param>
        /// <param name="slack">Metres past the window on each side: how far the player walks before a redraw.</param>
        public MinimapBaseMap(float window, float slack)
        {
            this.slack = Mathf.Max(4f, slack);
            int side = Mathf.CeilToInt((window + 2f * this.slack) / CellSize);
            surface = new MinimapSurface(side, CellSize);
            canvas = new MinimapFeatureCanvas(side * Detail, CellSize / Detail);
            featurePixels = new Color32[canvas.Side * canvas.Side];
            heights = new Texture2D(side, side, TextureFormat.RFloat, false, true)
            {
                name = "Minimap heights", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
            };
            ground = new Texture2D(side, side, TextureFormat.RGBA32, false, false)
            {
                name = "Minimap ground", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
            };
            features = new Texture2D(canvas.Side, canvas.Side, TextureFormat.RGBA32, false, true)
            {
                name = "Minimap features", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point,
            };
            sources.Add(new BushMapFeatures());
            sources.Add(new SettlementMapFeatures());
        }

        /// <summary>Heights (r, metres in the world's frame), bilinear.</summary>
        public Texture Heights => heights;

        /// <summary>Ground colour (rgb) and water depth (a, full at <see cref="MinimapSurface.FullWater"/>), bilinear.</summary>
        public Texture Ground => ground;

        /// <summary>Features (r: <see cref="MapFeature"/> as a byte) and town ground (g), unfiltered.</summary>
        public Texture Features => features;

        /// <summary>Columns of the base map a side.</summary>
        public int Side => surface.Side;

        /// <summary>True once a picture has been read.</summary>
        public bool HasPicture { get; private set; }

        /// <summary>The (x, z) of the shown picture's south-west corner, in the world's frame.</summary>
        public Vector2 Origin { get; private set; }

        /// <summary>Metres the picture spans a side.</summary>
        public float Span => surface.Side * CellSize;

        /// <summary>Seconds of main-thread work the last redraw took, all slices together.</summary>
        public float LastDrawMilliseconds { get; private set; }

        private float drawingMilliseconds;

        /// <summary>
        /// Keeps the picture round <paramref name="player"/> (x, z in the view's frame) current: starts a redraw when
        /// one is due, and works on it for at most <paramref name="milliseconds"/>.
        /// </summary>
        public void Tick(WorldView view, Vector2 player, float milliseconds)
        {
            if (view == null || view.World == null)
            {
                return;
            }
            Watch(view);
            if (drawing == null)
            {
                if (!Due(player))
                {
                    return;
                }
                Begin(view, player);
            }
            float started = Time.realtimeSinceStartup;
            bool done = drawing.Run(milliseconds);
            if (done)
            {
                drawing.Dispose();
                drawing = null;
                Finish(view);
            }
            drawingMilliseconds += (Time.realtimeSinceStartup - started) * 1000f;
            if (done)
            {
                LastDrawMilliseconds = drawingMilliseconds;
            }
        }

        /// <summary>The part of the picture to show, as a texture rectangle: <paramref name="window"/> metres a side round the player.</summary>
        public Rect UvRect(Vector2 player, float window)
        {
            float span = Span;
            Vector2 low = (player - Vector2.one * (window * 0.5f) - Origin) / span;
            return new Rect(low, Vector2.one * (window / span));
        }

        public void Dispose()
        {
            Unwatch();
            drawing?.Dispose();
            drawing = null;
            UnityEngine.Object.Destroy(heights);
            UnityEngine.Object.Destroy(ground);
            UnityEngine.Object.Destroy(features);
        }

        private bool Due(Vector2 player)
        {
            float now = Time.unscaledTime;
            if (!HasPicture)
            {
                return true;
            }
            Vector2 middle = Origin + Vector2.one * (Span * 0.5f);
            float drift = Mathf.Max(Mathf.Abs(player.x - middle.x), Mathf.Abs(player.y - middle.y));
            return drift > slack * 0.8f
                || (edited && now - lastDrawn >= EditWait)
                || (loaded && now - lastDrawn >= LoadWait)
                || now - lastDrawn >= Refresh;
        }

        private void Begin(WorldView view, Vector2 player)
        {
            // On whole columns, so the picture doesn't shimmer as it moves.
            drawingOrigin = new Vector2(Mathf.Floor(player.x / CellSize), Mathf.Floor(player.y / CellSize)) * CellSize
                - Vector2.one * (Span * 0.5f);
            edited = loaded = false;
            drawingMilliseconds = 0f;
            WorldConfig config = view.Config;
            drawing = new SlicedWork(surface.Read(view.World, config.Materials, view.Generator as HeightfieldGenerator, drawingOrigin,
                config.IsoLevel, config.WorldHeightInChunks));
        }

        private void Finish(WorldView view)
        {
            canvas.CopyFrom(surface);
            foreach (IMinimapFeatureSource source in sources)
            {
                source.Stamp(canvas, view);
            }
            heights.SetPixelData(surface.Heights, 0);
            heights.Apply(false);
            ground.SetPixels32(surface.Ground);
            ground.Apply(false);
            for (int i = 0; i < featurePixels.Length; i++)
            {
                featurePixels[i] = new Color32((byte)canvas.Features[i], canvas.Town[i] ? (byte)255 : (byte)0, 0, 255);
            }
            features.SetPixels32(featurePixels);
            features.Apply(false);
            Origin = drawingOrigin;
            HasPicture = true;
            lastDrawn = Time.unscaledTime;
        }

        // Edits and newly loaded chunks near the picture call for a redraw.
        private void Watch(WorldView view)
        {
            if (watched == view.World && watchedView == view)
            {
                return;
            }
            Unwatch();
            watched = view.World;
            watchedView = view;
            watched.DensityChanged += OnEdited;
            watchedView.ChunkLoaded += OnLoaded;
        }

        private void Unwatch()
        {
            if (watched != null)
            {
                watched.DensityChanged -= OnEdited;
            }
            if (watchedView != null)
            {
                watchedView.ChunkLoaded -= OnLoaded;
            }
            watched = null;
            watchedView = null;
        }

        private void OnEdited(Vector3Int sample)
        {
            if (!edited && watched != null && Near(watched.Grid.VoxelToChunk(sample)))
            {
                edited = true;
            }
        }

        private void OnLoaded(Vector3Int chunk)
        {
            if (!loaded && Near(chunk))
            {
                loaded = true;
            }
        }

        private bool Near(Vector3Int chunk)
        {
            if (watched == null || !HasPicture)
            {
                return false;
            }
            Vector3 origin = watched.Grid.ChunkOrigin(chunk);
            Vector3 size = watched.Grid.ChunkWorldSize;
            return new Rect(origin.x, origin.z, size.x, size.z).Overlaps(new Rect(Origin, Vector2.one * Span));
        }
    }
}
