using Clube.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Clube.Game
{
    /// <summary>
    /// Placing and picking up objects (GL23, first pass of PK17). With a placeable item (a
    /// furnace, an anvil, a merchant table) in the selected hotbar slot, the player is in build
    /// mode: the build cell they look at is lit, a local patch of the build grid shows around it
    /// (<see cref="BuildGridDisplay"/>), and a see-through preview stands in the cell, turned to
    /// face them. Build (B) places it there, spending the item; the grid hides again once
    /// nothing placeable is selected. Holding Build while looking at a placed object picks it
    /// back up, with whatever a station holds.
    /// </summary>
    [RequireComponent(typeof(PlayerInventory), typeof(Hotbar), typeof(PlayerController))]
    public class PlayerBuilder : MonoBehaviour, IGuiDrawer
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField]
        private WorldView worldView;

        [SerializeField]
        private BuildGridDisplay grid;

        [Tooltip("Places (press) and picks up (hold) (B).")]
        [SerializeField]
        private InputActionReference buildAction;

        [Tooltip("Turns what's being placed a quarter turn (R).")]
        [SerializeField]
        private InputActionReference rotateAction;

        [Tooltip("A transparent material with a _BaseColor for the preview (BrushPreview, URP Unlit).")]
        [SerializeField]
        private Material previewMaterial;

        [SerializeField]
        private Color clearColor = new Color(0.4f, 1f, 0.6f, 0.35f);

        [SerializeField]
        private Color blockedColor = new Color(1f, 0.3f, 0.25f, 0.35f);

        [Tooltip("How far from the head things can be placed or picked up, in metres.")]
        [SerializeField, Min(1f)]
        private float reach = 6f;

        [Tooltip("Seconds Build must be held on a placed object to pick it up.")]
        [SerializeField, Range(0.1f, 2f)]
        private float holdSeconds = 0.5f;

        [Tooltip("Ground rising more than this across a build cell, in metres, is too steep to build on (GL84).")]
        [SerializeField, Min(0.05f)]
        private float maxRise = 0.5f;

        private readonly Collider[] overlaps = new Collider[16];
        private PlayerInventory inventory;
        private Hotbar hotbar;
        private PlayerController player;
        private PlayerParcels parcels;
        private GameObject preview;
        private bool placingTorch;
        private int placingSlot = -1;
        private PlaceableDefinition previewItem;
        private MaterialPropertyBlock properties;
        private float pressedAt;
        private PlacedObject pressedOn;
        private GUIStyle hintStyle;
        private string hint;
        private int quarterTurns;
        private PlaceableDefinition aimedItem;
        private Vector3 aimedPosition;
        private Quaternion aimedRotation;
        private PlaceableDefinition rulesItem;
        private IPlacementRule[] rules;

        /// <summary>True while a placeable item is selected and aimed at free ground within reach.</summary>
        public bool CanPlace { get; private set; }

        /// <summary>The placed object aimed at within reach, while nothing placeable is selected.</summary>
        public PlacedObject Target { get; private set; }

        /// <summary>Raised after an object is placed, with it.</summary>
        public event System.Action<PlacedObject> Placed;

        /// <summary>Turns what's being placed a quarter turn, on top of facing the player (what R does, GL28).</summary>
        public void Rotate()
        {
            quarterTurns = (quarterTurns + 1) % 4;
        }

        /// <summary>Places the selected item where the preview stands (what Build does). False when it can't go there.</summary>
        public bool TryPlace()
        {
            if (!CanPlace)
            {
                return false;
            }
            ItemStack held = hotbar.SelectedStack;
            GameObject placed = Instantiate(aimedItem.Prefab, aimedPosition, aimedRotation);
            placed.name = aimedItem.DisplayName;
            // A structure's prefab carries its own (TerrainStructure needs one).
            PlacedObject placedObject = placed.TryGetComponent(out PlacedObject own) ? own : placed.AddComponent<PlacedObject>();
            placedObject.Item = aimedItem;
            placedObject.Contents = held.Contents;
            placedObject.Quality = held.Quality;
            // A torch is lit as it goes down, burning on from what it burned in the hand (GL287).
            if (aimedItem is TorchDefinition torch && torch.Lit != null)
            {
                placedObject.Item = torch.Lit;
                placedObject.Wear = torch.IsLit ? held.Wear : 0;
            }
            // Built from a mix, a station works as well as the share of what it's made of (GL100).
            if (placed.TryGetComponent(out StationObject station))
            {
                station.MadeOf(held.Quality);
            }
            // A chest of poorer wood holds less (GL249).
            if (placed.TryGetComponent(out StorageChest chest))
            {
                chest.MadeOf(held.Quality);
            }
            // One item by amount, so a part item (an anvil made as 0.85 of one before GL843) is used up too and doesn't stay.
            inventory.Inventory.RemoveAmount(hotbar.SelectedSlot, System.Math.Min(1f, held.Amount));
            CanPlace = false;
            Placed?.Invoke(placedObject);
            return true;
        }

        /// <summary>Picks the aimed placed object back up into the inventory (what holding Build does). False when there's none, or no room.</summary>
        public bool TryPickUp()
        {
            if (Target == null)
            {
                return false;
            }
            if (!Target.PickUpInto(inventory.Inventory))
            {
                hint = "Not enough room to pick it up";
                return false;
            }
            Target = null;
            return true;
        }

        private void Awake()
        {
            inventory = GetComponent<PlayerInventory>();
            hotbar = GetComponent<Hotbar>();
            player = GetComponent<PlayerController>();
            parcels = GetComponent<PlayerParcels>();
            properties = new MaterialPropertyBlock();
        }

        private void OnEnable()
        {
            GuiHost.Add(this);
            buildAction?.action.Enable();
            rotateAction?.action.Enable();
        }

        private void OnDisable()
        {
            GuiHost.Remove(this);
            StopBuilding();
        }

        private void OnDestroy()
        {
            Destroy(preview);
        }

        private void Update()
        {
            hint = null;
            CanPlace = false;
            Target = null;
            if (!player.enabled || player.IsCursorFree || worldView == null || !worldView.IsReady)
            {
                StopBuilding();
                return;
            }

            InputAction action = buildAction != null ? buildAction.action : null;
            // Aimed at something already placed, Build's hold picks it up even with another placeable in hand.
            // A torch is held in the hand (GL294); B takes it into placing, and a second B puts it down.
            if (hotbar.SelectedSlot != placingSlot || !(hotbar.SelectedStack.Item is TorchDefinition))
            {
                placingTorch = false;
            }
            if (hotbar.SelectedStack.Item is TorchDefinition && !placingTorch && Aimed() == null)
            {
                StopBuilding();
                hint = "B  Place torch";
                if (action != null && action.WasPressedThisFrame())
                {
                    placingTorch = true;
                    placingSlot = hotbar.SelectedSlot;
                }
                return;
            }
            if (hotbar.SelectedStack.Item is PlaceableDefinition placeable && placeable.Prefab != null && Aimed() == null)
            {
                Build(placeable, action);
                return;
            }

            StopBuilding();
            PickUp(action);
        }

        private void Build(PlaceableDefinition placeable, InputAction action)
        {
            Transform head = player.Head != null ? player.Head : transform;
            if (!worldView.Raycast(new Ray(head.position, head.forward), out Vector3 hit)
                || (hit - head.position).sqrMagnitude > reach * reach)
            {
                StopBuilding();
                return;
            }
            if (placeable is TorchDefinition)
            {
                BuildTorch(placeable, action, head, hit);
                return;
            }

            // The cell aimed at; the object stands on the ground at its centre, facing the player.
            var cells = new BuildGrid(worldView.Config.BuildCellSize);
            Vector3 local = worldView.transform.InverseTransformPoint(hit);
            Vector2Int cell = cells.Cell(local);
            Vector2 centre = cells.Centre(cell);
            Vector3 position = Ground(new Vector3(centre.x, local.y, centre.y));
            Vector3 toPlayer = transform.position - position;
            // Facing the player, then turned by R a quarter at a time (GL28).
            if (rotateAction != null && rotateAction.action.WasPressedThisFrame())
            {
                Rotate();
            }
            float yaw = Mathf.Round(Mathf.Atan2(toPlayer.x, toPlayer.z) * Mathf.Rad2Deg / 90f) * 90f + quarterTurns * 90f;
            Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);

            // The ground across the cell (GL83, GL84): too steep, or a stump, and nothing goes there.
            GroundUnder(cells, cell, local.y, position, out float rise, out bool onWorktop);
            bool steep = rise > maxRise;

            ShowPreview(placeable, position, rotation, out Bounds bounds);
            bool locked = parcels != null && !parcels.CanEdit(position);
            string ruled = RuleRefusal(placeable, position, rotation);
            bool blocked = locked || steep || onWorktop || ruled != null || Blocked(bounds, rotation);
            properties.SetColor(BaseColorId, blocked ? blockedColor : clearColor);
            foreach (MeshRenderer part in preview.GetComponentsInChildren<MeshRenderer>())
            {
                part.SetPropertyBlock(properties);
            }
            if (grid != null)
            {
                // On a slope the grid floats level at the item's height instead of running up the ground.
                var cellMin = new Vector2(cell.x, cell.y) * cells.CellSize;
                if (steep)
                {
                    grid.ShowFloating(cellMin, cells.CellSize, position.y, false);
                }
                else
                {
                    grid.Show(cellMin, cells.CellSize);
                }
            }

            aimedItem = placeable;
            aimedPosition = position;
            aimedRotation = rotation;
            CanPlace = !blocked;
            hint = locked ? "You don't own this land"
                : ruled != null ? ruled
                : onWorktop ? $"A {placeable.DisplayName.ToLowerInvariant()} can't go on a stump"
                : steep ? "Too steep to build here"
                : blocked ? $"Something is in the way of the {placeable.DisplayName.ToLowerInvariant()}" : $"B  Place {placeable.DisplayName.ToLowerInvariant()}    R  Rotate";
            if (action != null && action.WasPressedThisFrame())
            {
                TryPlace();
            }
        }

        // A torch goes on the centre of the voxel aimed at (GL353), not a build cell: the open voxel in front of the surface hit,
        // standing on the floor inside it, so it fits in a mining tunnel. Searched from inside that voxel, not from 3 m above
        // like a station's cell, which found the surface over a tunnel and stood the torch outside its walls.
        private void BuildTorch(PlaceableDefinition placeable, InputAction action, Transform head, Vector3 hit)
        {
            if (grid != null)
            {
                grid.Hide();
            }
            float voxel = worldView.World.Grid.VoxelSize;
            Vector3 local = worldView.transform.InverseTransformPoint(hit);
            Vector3 along = worldView.transform.InverseTransformDirection(head.forward).normalized;
            // The voxel on the open side of the surface, and its centre.
            Vector3Int open = worldView.World.Grid.WorldToVoxel(local - along * (voxel * 0.5f));
            Vector3 centre = ((Vector3)open + Vector3.one * 0.5f) * voxel;
            // Its floor: the ground straight under its centre, within a voxel and a little; else where the aim hit.
            Vector3 from = worldView.transform.TransformPoint(centre + Vector3.up * (voxel * 0.45f));
            Vector3 position = worldView.transform.TransformPoint(new Vector3(centre.x, local.y, centre.z));
            if (worldView.Raycast(new Ray(from, -worldView.transform.up), out Vector3 floor) && (from - floor).sqrMagnitude <= (voxel * 2f) * (voxel * 2f))
            {
                position = floor;
            }
            Vector3 toPlayer = transform.position - position;
            float yaw = Mathf.Round(Mathf.Atan2(toPlayer.x, toPlayer.z) * Mathf.Rad2Deg / 90f) * 90f;
            Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);

            ShowPreview(placeable, position, rotation, out Bounds bounds);
            bool locked = parcels != null && !parcels.CanEdit(position);
            bool blocked = locked || Blocked(bounds, rotation);
            properties.SetColor(BaseColorId, blocked ? blockedColor : clearColor);
            foreach (MeshRenderer part in preview.GetComponentsInChildren<MeshRenderer>())
            {
                part.SetPropertyBlock(properties);
            }
            aimedItem = placeable;
            aimedPosition = position;
            aimedRotation = rotation;
            CanPlace = !blocked;
            hint = locked ? "You don't own this land" : blocked ? "Something is in the way of the torch" : "B  Place torch";
            if (action != null && action.WasPressedThisFrame())
            {
                TryPlace();
            }
        }

        // Hold Build on a placed object to pick it up.
        private void PickUp(InputAction action)
        {
            Target = Aimed();
            if (Target != null)
            {
                hint = $"Hold {KeyBindings.Key("Build", "B")}  Pick up {Target.Item?.DisplayName.ToLowerInvariant()}";
            }
            if (action == null)
            {
                return;
            }
            if (action.WasPressedThisFrame())
            {
                pressedAt = Time.time;
                pressedOn = Target;
            }
            if (action.IsPressed() && pressedOn != null && pressedOn == Target && Time.time - pressedAt >= holdSeconds)
            {
                TryPickUp();
                pressedOn = null;
            }
        }

        // The placed object under the crosshair within reach, if any.
        private PlacedObject Aimed()
        {
            Transform head = player.Head != null ? player.Head : transform;
            if (Physics.Raycast(head.position, head.forward, out RaycastHit hit, reach, ~0, QueryTriggerInteraction.Ignore))
            {
                PlacedObject placed = hit.collider.GetComponentInParent<PlacedObject>();
                return placed != null && !placed.Fixed ? placed : null;
            }
            return null;
        }

        // How much the ground rises across a cell (its corners and centre, just inside the edges), and
        // whether any of it is a worktop such as a stump, which nothing is built on.
        private void GroundUnder(BuildGrid cells, Vector2Int cell, float aimedHeight, Vector3 centre, out float rise, out bool onWorktop)
        {
            float low = centre.y;
            float high = centre.y;
            onWorktop = IsWorktop(centre);
            float inset = cells.CellSize * 0.1f;
            var min = new Vector2(cell.x, cell.y) * cells.CellSize;
            for (int corner = 0; corner < 4; corner++)
            {
                float x = min.x + (corner % 2 == 0 ? inset : cells.CellSize - inset);
                float z = min.y + (corner < 2 ? inset : cells.CellSize - inset);
                Vector3 ground = Ground(new Vector3(x, aimedHeight, z));
                low = Mathf.Min(low, ground.y);
                high = Mathf.Max(high, ground.y);
                onWorktop |= IsWorktop(ground);
            }
            rise = high - low;
        }

        // The material just under a ground point is a worktop (GL83).
        private bool IsWorktop(Vector3 ground)
        {
            World world = worldView.World;
            MaterialRegistry materials = worldView.Config.Materials;
            if (materials == null)
            {
                return false;
            }
            Vector3 local = worldView.transform.InverseTransformPoint(ground) - Vector3.up * (world.Grid.VoxelSize * 0.5f);
            byte? id = world.GetMaterial(world.Grid.WorldToNearestSample(local));
            VoxelMaterial material = id.HasValue ? materials.Get(id.Value) : null;
            return material != null && material.IsWorktop;
        }

        // The terrain surface straight below (or above) a point, relative to the world origin; world space out.
        private Vector3 Ground(Vector3 local)
        {
            Vector3 above = worldView.transform.TransformPoint(local + Vector3.up * 3f);
            return worldView.Raycast(new Ray(above, -worldView.transform.up), out Vector3 ground)
                ? ground
                : worldView.transform.TransformPoint(local);
        }

        // The first refusal of the prefab's own placement rules (GL982: a water wheel in running river water); null when none refuses.
        private string RuleRefusal(PlaceableDefinition placeable, Vector3 position, Quaternion rotation)
        {
            if (rulesItem != placeable)
            {
                rulesItem = placeable;
                rules = placeable.Prefab.GetComponents<IPlacementRule>();
            }
            foreach (IPlacementRule rule in rules)
            {
                string refusal = rule.Refusal(worldView, position, rotation);
                if (refusal != null)
                {
                    return refusal;
                }
            }
            return null;
        }

        private bool Blocked(Bounds bounds, Quaternion rotation)
        {
            int count = Physics.OverlapBoxNonAlloc(bounds.center, bounds.extents * 0.9f, overlaps, rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (overlaps[i].GetComponentInParent<PlacedObject>() != null || overlaps[i].transform.IsChildOf(transform))
                {
                    return true;
                }
            }
            return false;
        }

        // A see-through copy of the item's meshes, rebuilt when the item changes.
        private void ShowPreview(PlaceableDefinition placeable, Vector3 position, Quaternion rotation, out Bounds bounds)
        {
            if (preview == null || previewItem != placeable)
            {
                Destroy(preview);
                preview = new GameObject($"{placeable.DisplayName} preview");
                previewItem = placeable;
                foreach (MeshFilter part in placeable.Prefab.GetComponentsInChildren<MeshFilter>())
                {
                    var child = new GameObject(part.name);
                    child.transform.SetParent(preview.transform, false);
                    Transform source = part.transform;
                    child.transform.localPosition = placeable.Prefab.transform.InverseTransformPoint(source.position);
                    child.transform.localRotation = Quaternion.Inverse(placeable.Prefab.transform.rotation) * source.rotation;
                    child.transform.localScale = source.lossyScale;
                    child.AddComponent<MeshFilter>().sharedMesh = part.sharedMesh;
                    var shown = child.AddComponent<MeshRenderer>();
                    var materials = new Material[part.sharedMesh != null ? part.sharedMesh.subMeshCount : 1];
                    for (int i = 0; i < materials.Length; i++)
                    {
                        materials[i] = previewMaterial;
                    }
                    shown.sharedMaterials = materials;
                    shown.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            preview.SetActive(true);
            preview.transform.SetPositionAndRotation(position, rotation);

            // Local bounds of the meshes, centred in world space, for the overlap check.
            bounds = new Bounds(position, Vector3.zero);
            bool first = true;
            foreach (MeshFilter part in preview.GetComponentsInChildren<MeshFilter>())
            {
                if (part.sharedMesh == null)
                {
                    continue;
                }
                Bounds local = part.sharedMesh.bounds;
                Vector3 centre = part.transform.TransformPoint(local.center);
                Vector3 size = Vector3.Scale(local.size, part.transform.lossyScale);
                if (first)
                {
                    bounds = new Bounds(centre, size);
                    first = false;
                }
                else
                {
                    bounds.Encapsulate(new Bounds(centre, size));
                }
            }
        }

        private void StopBuilding()
        {
            if (preview != null)
            {
                preview.SetActive(false);
            }
            if (grid != null)
            {
                grid.Hide();
            }
        }

        int IGuiDrawer.GuiDepth => 0;

        void IGuiDrawer.DrawGui()
        {
            GameUi.Apply();
            if (hint == null || !player.enabled || player.IsCursorFree)
            {
                return;
            }
            hintStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = GameUi.Font(16) };
            GameUi.OutlinedLabel(new Rect(0f, UiScale.Height * 0.5f + 46f, UiScale.Width, 28f), hint, hintStyle);
        }
    }
}
