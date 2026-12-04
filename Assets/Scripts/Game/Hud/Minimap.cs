using Clube.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Clube.Game
{
    /// <summary>
    /// A minimap in the top-left corner (GL461): a hand-sketched map of the land round the player (GL980), turned so the
    /// way they face is up (GL927), with an arrow for them pointing up and an N on the rim towards north. It is drawn
    /// from the world's data, not filmed: <see cref="MinimapBaseMap"/> reads heights, ground colours, water, trees, ore,
    /// boulders, bushes, buildings and towns round the player into textures now and then, and the Minimap shader
    /// sketches them every frame (elevation lines, blue waterways, outlines in inks). After dark the picture is
    /// brightened (GL928). Over the map, under the arrow, the <see cref="Markers"/> layer draws moving things (GL981).
    /// The lab HUD box sits under it (<see cref="HudLayout"/>).
    /// </summary>
    public class Minimap : MonoBehaviour
    {
        [Tooltip("Metres from the player to the map's edge.")]
        [SerializeField, Min(8f)]
        private float radius = 48f;

        [Tooltip("The map's size on screen, in UI units (GL971: 390, was 260).")]
        [SerializeField, Min(64f)]
        private float size = 390f;

        [Tooltip("Metres between the map's elevation lines (GL980; GL995: 3.75, was 5); every fourth is drawn heavier.")]
        [SerializeField, Min(0.5f)]
        private float contourInterval = 3.75f;

        [Tooltip("Metres the base map reaches past what shows on each side: how far the player walks before it is read again.")]
        [SerializeField, Min(4f)]
        private float slack = 20f;

        [Tooltip("Milliseconds a frame the base map may spend being read again, while it is.")]
        [SerializeField, Min(0.1f)]
        private float drawBudget = 1.5f;

        [Tooltip("The gamma the map is brightened by at midnight (GL928): 1 leaves it as drawn. Fades in as daylight goes.")]
        [SerializeField, Range(1f, 4f)]
        private float nightGamma = 2f;

        private const float Margin = 10f;
        // The picture is this much larger than the map shows (the square's diagonal), so it fills it at any turn.
        private const float Spare = 1.4143f;
        private const float NorthInset = 11f;
        // In Resources, so the demo build carries it.
        private const string ShaderName = "Minimap";
        private static readonly int GammaId = Shader.PropertyToID("_Gamma");
        private static readonly int GroundId = Shader.PropertyToID("_GroundTex");
        private static readonly int FeatureId = Shader.PropertyToID("_FeatureTex");
        private static readonly int CellsId = Shader.PropertyToID("_Cells");
        private static readonly int DetailId = Shader.PropertyToID("_Detail");
        private static readonly int CellSizeId = Shader.PropertyToID("_CellSize");
        private static readonly int ContourId = Shader.PropertyToID("_ContourInterval");

        private PlayerController player;
        private PlayerToolUser tools;
        private MinimapBaseMap baseMap;
        private Texture2D arrow;
        private RectTransform frame;
        private RawImage mapImage;
        private Material mapMaterial;
        private Text north;
        // Made once, so drawing the markers allocates nothing a frame.
        private System.Func<Vector3, Vector2> toMapPixels;
        private DayNightCycle dayNight;
        private Image markerEdge, markerFill;
        private PlayerWaypoint waypoint;
        private RawImage waypointImage;
        private Texture2D waypointIcon;
        private int waypointShown = -1;
        private const float WaypointIconSize = 22f;

        /// <summary>Something to mark on the map, such as who a quest says to talk to (GL513); null for nothing.</summary>
        public Transform Marker { get; set; }

        /// <summary>
        /// True keeps the map off the HUD and stops reading it (GL987: the opening tutorial has no minimap); back to false and
        /// it shows again.
        /// </summary>
        public bool Hidden { get; set; }

        /// <summary>The layer moving things are drawn on (GL981): add an <see cref="IMinimapMarkerSource"/> to it. Null until the map is first shown.</summary>
        public MinimapMarkerLayer Markers { get; private set; }

        /// <summary>The base map the sketch is drawn from (timings, for the lab).</summary>
        public MinimapBaseMap BaseMap => baseMap;

        private float Window => radius * 2f * Spare;

        private void Awake()
        {
            player = GetComponent<PlayerController>();
            waypoint = GetComponent<PlayerWaypoint>();
            tools = GetComponent<PlayerToolUser>();
        }

        private void OnDestroy()
        {
            if (frame != null)
            {
                Destroy(frame.gameObject);
            }
            baseMap?.Dispose();
            baseMap = null;
            if (arrow != null)
            {
                Destroy(arrow);
            }
            if (waypointIcon != null)
            {
                Destroy(waypointIcon);
            }
            if (mapMaterial != null)
            {
                Destroy(mapMaterial);
            }
        }

        private void LateUpdate()
        {
            WorldView view = tools != null ? tools.WorldView : null;
            if (view != null && player != null && player.enabled && !Hidden)
            {
                baseMap ??= new MinimapBaseMap(Window, slack);
                baseMap.Tick(view, PlayerInView(view), drawBudget);
            }
            Refresh(view);
        }

        // The player's (x, z) in the world view's frame, which the base map is read in.
        private Vector2 PlayerInView(WorldView view)
        {
            Vector3 local = view.transform.InverseTransformPoint(transform.position);
            return new Vector2(local.x, local.z);
        }

        // The map on the HUD canvas (GL777): built once, then only moved: the picture turns and the marks slide.
        private void Refresh(WorldView view)
        {
            bool visible = !Hidden && baseMap != null && baseMap.HasPicture && player != null && player.enabled && view != null;
            if (frame == null)
            {
                BuildView();
            }
            HudCanvas.SetShown(frame.gameObject, visible);
            if (!visible)
            {
                return;
            }
            mapImage.texture = baseMap.Heights;
            mapImage.uvRect = baseMap.UvRect(PlayerInView(view), Window);
            if (mapMaterial != null)
            {
                mapMaterial.SetTexture(GroundId, baseMap.Ground);
                mapMaterial.SetTexture(FeatureId, baseMap.Features);
                mapMaterial.SetFloat(CellsId, baseMap.Side);
                mapMaterial.SetFloat(DetailId, MinimapBaseMap.Detail);
                mapMaterial.SetFloat(CellSizeId, MinimapBaseMap.CellSize);
                mapMaterial.SetFloat(ContourId, contourInterval);
            }
            // The picture is drawn north up and turned here every frame.
            float yaw = transform.eulerAngles.y;
            mapImage.rectTransform.localRotation = Quaternion.Euler(0f, 0f, yaw);
            Brighten();
            ShowNorth();
            toMapPixels ??= OnMapPixels;
            Markers.Draw(transform.position, radius * Spare, size * 0.5f, yaw, toMapPixels);
            ShowMarker();
            ShowWaypoint();
            HudLayout.ReportMinimap(Margin + size + 3f);
        }

        private void BuildView()
        {
            // The dark border is the frame's own image; the map and the rest sit 3 pixels in.
            frame = HudCanvas.Fill(HudCanvas.Root, "Minimap", new Color(0f, 0f, 0f, 0.7f)).rectTransform;
            HudCanvas.Place(frame, Margin - 3f, Margin - 3f, size + 6f, size + 6f);
            // Its own canvas, not snapped to whole pixels like the rest of the HUD (GL968): the map turns every frame.
            HudCanvas.Unsnapped(frame);
            // The map's square cuts off the corners of the larger, turning picture.
            var window = (RectTransform)new GameObject("MapWindow", typeof(RectTransform), typeof(RectMask2D)).transform;
            window.SetParent(frame, false);
            HudCanvas.Place(window, 3f, 3f, size, size);
            mapImage = HudCanvas.Picture(window, "Map");
            RectTransform picture = mapImage.rectTransform;
            picture.anchorMin = picture.anchorMax = picture.pivot = new Vector2(0.5f, 0.5f);
            picture.anchoredPosition = Vector2.zero;
            picture.sizeDelta = new Vector2(size, size) * Spare;
            Shader shader = Resources.Load<Shader>(ShaderName);
            if (shader != null)
            {
                mapMaterial ??= new Material(shader) { name = "Minimap" };
                mapImage.material = mapMaterial;
            }
            // Moving things (GL981), clipped to the map's square, under the player's arrow.
            var markerRoot = (RectTransform)new GameObject("Markers", typeof(RectTransform), typeof(RectMask2D)).transform;
            markerRoot.SetParent(frame, false);
            markerRoot.anchorMin = markerRoot.anchorMax = markerRoot.pivot = new Vector2(0f, 1f);
            HudCanvas.Place(markerRoot, 3f, 3f, size, size);
            Markers = new MinimapMarkerLayer(markerRoot);
            Markers.Add(new MinimapBlips());
            // The player: an arrow at the middle, always pointing up.
            arrow ??= PaintArrow();
            RawImage arrowImage = HudCanvas.Picture(frame, "Arrow");
            arrowImage.texture = arrow;
            arrowImage.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            arrowImage.rectTransform.anchoredPosition = new Vector2(3f + size * 0.5f, -(3f + size * 0.5f));
            arrowImage.rectTransform.sizeDelta = new Vector2(18f, 22f);
            north = HudCanvas.Label(frame, "North", GameUi.Font(13), FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.9f, 0.9f, 0.9f));
            north.text = "N";
            markerEdge = HudCanvas.Fill(frame, "MarkerEdge", new Color(0.1f, 0.1f, 0.1f));
            markerFill = HudCanvas.Fill(markerEdge.transform, "Marker", new Color(1f, 0.85f, 0.15f));
            HudCanvas.Place(markerFill.rectTransform, 2f, 2f, 10f, 10f);
            markerEdge.rectTransform.sizeDelta = new Vector2(14f, 14f);
            waypointImage = HudCanvas.Picture(frame, "Waypoint");
            waypointImage.rectTransform.sizeDelta = new Vector2(WaypointIconSize, WaypointIconSize);
        }

        // GL928: no boost by day, the full night gamma at night, following the daylight between.
        private void Brighten()
        {
            if (mapMaterial == null)
            {
                return;
            }
            if (dayNight == null && tools != null && tools.WorldView != null)
            {
                dayNight = tools.WorldView.GetComponent<DayNightCycle>();
            }
            float daylight = dayNight != null && dayNight.isActiveAndEnabled ? dayNight.Daylight : 1f;
            mapMaterial.SetFloat(GammaId, Mathf.Lerp(nightGamma, 1f, daylight));
        }

        // The N slides round the rim to where north is, staying upright.
        private void ShowNorth()
        {
            // Far past the map's range, so it's held on the rim.
            Vector2 towards = MapWaypoint.TurnedToFacing(new Vector2(0f, radius * 10f), transform.eulerAngles.y);
            Vector2 at = MapWaypoint.OnMinimap(towards, radius, size * 0.5f, NorthInset, out _);
            HudCanvas.Place(north.rectTransform, 3f + size * 0.5f + at.x - 10f, 3f + size * 0.5f + at.y - 11f, 20f, 22f);
        }

        // Where a world position is from the player, turned as the map is.
        private Vector2 FromPlayer(Vector3 world)
        {
            Vector3 offset = world - transform.position;
            return MapWaypoint.TurnedToFacing(new Vector2(offset.x, offset.z), transform.eulerAngles.y);
        }

        // GL981: the same in the map's pixels from its middle (x right, y up), which the marker layer places by.
        private Vector2 OnMapPixels(Vector3 world)
        {
            return FromPlayer(world) * (size * 0.5f / Mathf.Max(0.001f, radius));
        }

        // GL867: the map waypoint (GL866) as its highlighted icon, the settlement's badge or the pin: at its real spot
        // when the map reaches it, otherwise on the map's rim along the bearing from the player, so it moves round the
        // rim as the player walks or turns and shows which way to go.
        private void ShowWaypoint()
        {
            waypoint ??= GetComponent<PlayerWaypoint>();
            MapSession session = MapSession.Current;
            bool on = waypoint != null && waypoint.Current.IsSet && session != null && session.IsReady;
            HudCanvas.SetShown(waypointImage.gameObject, on);
            if (!on)
            {
                return;
            }
            if (waypointShown != waypoint.Version)
            {
                waypointShown = waypoint.Version;
                if (waypointIcon != null)
                {
                    Destroy(waypointIcon);
                }
                PlannedSettlement settlement = waypoint.SettlementIn(session.Plan);
                bool home = waypoint.Current.IsHome;
                string icon = settlement != null ? settlement.Type.Icon : home ? "home" : "pin";
                // GL953: Home keeps its gold, as on the map.
                Color shape = settlement != null ? new Color(0.78f, 0.80f, 0.84f) : home ? WorldMapScreen.HomeGold : WorldMapScreen.WaypointColour;
                waypointIcon = MapIconTexture.Paint(icon, 44, new Color(0.17f, 0.10f, 0.06f), WorldMapScreen.WaypointColour, shape);
                waypointImage.texture = waypointIcon;
            }
            Vector2 position = waypoint.Current.Position;
            Vector3 world = session.WorldView.transform.TransformPoint(new Vector3(position.x, 0f, position.y));
            Vector2 at = MapWaypoint.OnMinimap(FromPlayer(world), radius, size * 0.5f, WaypointIconSize * 0.5f, out _);
            float x = 3f + size * 0.5f + at.x, y = 3f + size * 0.5f + at.y;
            HudCanvas.Place(waypointImage.rectTransform, x - WaypointIconSize * 0.5f, y - WaypointIconSize * 0.5f, WaypointIconSize, WaypointIconSize);
        }

        // The quest marker: a yellow square where it is, held at the map's edge when it's further than the map shows.
        private void ShowMarker()
        {
            bool on = Marker != null && Marker.gameObject.activeInHierarchy;
            HudCanvas.SetShown(markerEdge.gameObject, on);
            if (!on)
            {
                return;
            }
            Vector2 onMap = MapWaypoint.OnMinimap(FromPlayer(Marker.position), radius, size * 0.5f, 8f, out _);
            Vector2 at = new Vector2(3f + size * 0.5f + onMap.x, 3f + size * 0.5f + onMap.y);
            HudCanvas.Place(markerEdge.rectTransform, at.x - 7f, at.y - 7f, 14f, 14f);
        }

        // A gold arrow with a dark edge, pointing up (GL991: the Home marker's gold, so "you" and "home" read alike).
        private static Texture2D PaintArrow()
        {
            const int width = 18, tall = 22;
            var texture = new Texture2D(width, tall, TextureFormat.RGBA32, false) { name = "Minimap arrow" };
            for (int y = 0; y < tall; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    // A triangle from the bottom corners to the top middle, notched at the bottom.
                    float fromTop = (tall - 1 - y) / (float)(tall - 1);
                    float half = fromTop * (width * 0.5f);
                    float dx = Mathf.Abs(x + 0.5f - width * 0.5f);
                    bool inside = dx <= half && !(y < 5 && dx < (5 - y) * 0.9f);
                    bool edge = inside && (dx > half - 1.5f || y < 1);
                    texture.SetPixel(x, y, !inside ? Color.clear : edge ? new Color(0.1f, 0.1f, 0.1f) : WorldMapScreen.HomeGold);
                }
            }
            texture.Apply();
            return texture;
        }
    }
}
