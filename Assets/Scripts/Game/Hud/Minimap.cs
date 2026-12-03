using Clube.Core;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering.Universal;

namespace Clube.Game
{
    /// <summary>
    /// A minimap in the top-left corner (GL461): a top-down view of the land round the player, turned so the way they face
    /// is up (GL927), with an arrow for them pointing up and an N on the rim towards north. After dark the picture is
    /// brightened (GL928). An orthographic camera above the player renders into a small texture a few times a
    /// second (switched on for one frame at a time), so the map shows the real terrain, trees, water and buildings, edits
    /// included, without drawing the world a second time every frame. The lab HUD box sits under it (<see cref="HudLayout"/>).
    /// </summary>
    public class Minimap : MonoBehaviour
    {
        [Tooltip("Metres from the player to the map's edge.")]
        [SerializeField, Min(8f)]
        private float radius = 48f;

        [Tooltip("The map's size on screen, in UI units (GL971: 390, was 260).")]
        [SerializeField, Min(64f)]
        private float size = 390f;

        [Tooltip("Seconds between redraws of the map.")]
        [SerializeField, Min(0.05f)]
        private float interval = 0.4f;

        [Tooltip("How high over the land round the player the map's camera looks down from, in metres: under the clouds.")]
        [SerializeField, Min(10f)]
        private float height = 60f;

        [Tooltip("Pixels of the map's texture a side, across the part that shows.")]
        [SerializeField, Min(64)]
        private int resolution = 384;

        [Tooltip("The gamma the map is brightened by at midnight (GL928): 1 leaves it as drawn. Fades in as daylight goes.")]
        [SerializeField, Range(1f, 4f)]
        private float nightGamma = 2f;

        private const float Margin = 10f;
        // The camera sees this much more than the map shows (the square's diagonal), so the picture fills it at any turn.
        private const float Spare = 1.4143f;
        private const float NorthInset = 11f;
        // In Resources, so the demo build carries it.
        private const string ShaderName = "Minimap";
        private static readonly int GammaId = Shader.PropertyToID("_Gamma");
        // Where the land's height is looked up round the player, as a share of the radius, and at how many points (GL888).
        private const float LookOut = 0.75f;
        private const int LookPoints = 8;

        private PlayerController player;
        private PlayerToolUser tools;
        private Camera mapCamera;
        private RenderTexture texture;
        private Texture2D arrow;
        private RectTransform frame;
        private RawImage mapImage;
        private Material mapMaterial;
        private Text north;
        private DayNightCycle dayNight;
        private Image markerEdge, markerFill;
        private PlayerWaypoint waypoint;
        private RawImage waypointImage;
        private Texture2D waypointIcon;
        private int waypointShown = -1;
        private const float WaypointIconSize = 22f;
        private float nextDraw;
        private bool drawnThisFrame;

        /// <summary>Something to mark on the map, such as who a quest says to talk to (GL513); null for nothing.</summary>
        public Transform Marker { get; set; }

        private void Awake()
        {
            player = GetComponent<PlayerController>();
            waypoint = GetComponent<PlayerWaypoint>();
            tools = GetComponent<PlayerToolUser>();
        }

        private void OnEnable()
        {
            if (mapCamera == null)
            {
                int side = Mathf.CeilToInt(resolution * Spare);
                texture = new RenderTexture(side, side, 24) { name = "Minimap" };
                var host = new GameObject("Minimap camera");
                mapCamera = host.AddComponent<Camera>();
                mapCamera.orthographic = true;
                mapCamera.orthographicSize = radius * Spare;
                mapCamera.nearClipPlane = 1f;
                mapCamera.clearFlags = CameraClearFlags.SolidColor;
                mapCamera.backgroundColor = new Color(0.1f, 0.12f, 0.14f);
                mapCamera.targetTexture = texture;
                mapCamera.depth = -10f;
                mapCamera.enabled = false;
                UniversalAdditionalCameraData data = mapCamera.GetUniversalAdditionalCameraData();
                data.renderShadows = false;
                data.renderPostProcessing = false;
                data.requiresDepthTexture = false;
                data.requiresColorTexture = false;
            }
        }

        private void OnDisable()
        {
            if (mapCamera != null)
            {
                mapCamera.enabled = false;
            }
        }

        private void OnDestroy()
        {
            if (frame != null)
            {
                Destroy(frame.gameObject);
            }
            if (mapCamera != null)
            {
                Destroy(mapCamera.gameObject);
            }
            if (texture != null)
            {
                texture.Release();
                Destroy(texture);
            }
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
            Refresh();
            if (mapCamera == null)
            {
                return;
            }
            // Off again after the frame it drew in.
            if (drawnThisFrame)
            {
                mapCamera.enabled = false;
                drawnThisFrame = false;
            }
            if (Time.unscaledTime < nextDraw || player == null || !player.enabled)
            {
                return;
            }
            nextDraw = Time.unscaledTime + interval;
            Vector3 at = transform.position;
            float eye = LandHeightRound(at) + height;
            mapCamera.transform.SetPositionAndRotation(new Vector3(at.x, eye, at.z), Quaternion.Euler(90f, 0f, 0f));
            // Far enough to see the bottom of the deepest pit under the land round it.
            mapCamera.farClipPlane = eye - at.y + 200f;
            mapCamera.enabled = true;
            drawnThisFrame = true;
        }

        // The highest ground (world y) at the player and round them, looked up from the top of the world, so the camera
        // stays above the land however deep the player has dug (GL888). Never below the player.
        private float LandHeightRound(Vector3 at)
        {
            WorldView view = tools != null ? tools.WorldView : null;
            if (view == null || view.World == null)
            {
                return at.y;
            }
            float top = view.transform.position.y + view.Config.WorldHeightInChunks * view.World.Grid.ChunkWorldSize.y + 1f;
            float highest = at.y;
            for (int i = 0; i <= LookPoints; i++)
            {
                Vector3 offset = Vector3.zero;
                if (i > 0)
                {
                    float angle = (i - 1) * Mathf.PI * 2f / LookPoints;
                    offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (radius * LookOut);
                }
                if (view.Raycast(new Ray(new Vector3(at.x + offset.x, top, at.z + offset.z), Vector3.down), out Vector3 hit))
                {
                    highest = Mathf.Max(highest, hit.y);
                }
            }
            return highest;
        }

        // The map on the HUD canvas (GL777): built once, then only moved: the picture turns and the marks slide.
        private void Refresh()
        {
            bool visible = texture != null && player != null && player.enabled;
            if (frame == null)
            {
                BuildView();
            }
            HudCanvas.SetShown(frame.gameObject, visible);
            if (!visible)
            {
                return;
            }
            // The picture is drawn north up and turned here every frame, so it follows the player between redraws.
            mapImage.rectTransform.localRotation = Quaternion.Euler(0f, 0f, transform.eulerAngles.y);
            Brighten();
            ShowNorth();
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
            mapImage.texture = texture;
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
                Color shape = settlement != null ? new Color(0.78f, 0.80f, 0.84f) : home ? new Color(1f, 0.78f, 0.12f) : WorldMapScreen.WaypointColour;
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

        // A white arrow with a dark edge, pointing up.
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
                    texture.SetPixel(x, y, !inside ? Color.clear : edge ? new Color(0.1f, 0.1f, 0.1f) : Color.white);
                }
            }
            texture.Apply();
            return texture;
        }
    }
}
