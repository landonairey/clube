using System.Collections.Generic;
using Clube.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Clube.Game
{
    /// <summary>
    /// Shooting the bow (GL905). With a <see cref="BowDefinition"/> in one hand and arrows in the other's active slot (GL907,
    /// <see cref="Hotbar.TryGetBowPair"/>), holding Attack draws the bow and holds it; the reticle starts as a rough circle and
    /// shrinks to a dot the longer it is held, and the shot's spread follows its size
    /// (<see cref="ArcheryShot.SpreadDegrees"/>). Letting go looses an arrow from that stack as a real
    /// <see cref="ArrowFlight"/>, at the bow's speed (less for a short draw) and under the bow's pull, so a better bow carries
    /// further. The shot spends the arrow and wears the bow (GL916). Half a pair held gets a hint under the crosshair (<see cref="Hotbar.BowHint"/>).
    /// Sounds from <see cref="PlayerSounds"/>: the release, the arrow's flight from the arrow, and a hit marker when it
    /// strikes an animal.
    /// </summary>
    [RequireComponent(typeof(PlayerToolUser))]
    public class PlayerBow : MonoBehaviour, IGuiDrawer
    {
        // The rough circle: this many dots, each a little in or out of true, so it reads as loose rather than drawn.
        private const int ReticleDots = 14;
        private const float DotSize = 3f;

        private static readonly float[] Wobble = { 1.06f, 0.93f, 1.02f, 0.9f, 1.08f, 0.97f, 1.04f, 0.92f, 1.07f, 0.95f, 1.01f, 0.91f, 1.05f, 0.98f };

        private readonly Dictionary<ArrowDefinition, Mesh> arrowMeshes = new Dictionary<ArrowDefinition, Mesh>();
        private PlayerController player;
        private PlayerToolUser tools;
        private PlayerInventory inventory;
        private PlayerToolSounds toolSounds;
        private HeldToolView heldView;
        private Hotbar hotbar;
        private BowDefinition drawnBow;
        private bool drawing;
        private float drawStart;

        /// <summary>The bow ready to shoot, in either hand with arrows in the other, or null.</summary>
        public BowDefinition Bow => hotbar != null && hotbar.TryGetBowPair(out int slot, out _)
            ? inventory.Inventory[slot].Item as BowDefinition : null;

        /// <summary>True while the bow is being drawn or held drawn.</summary>
        public bool IsDrawing => drawing;

        /// <summary>Seconds the current draw has been held, or 0.</summary>
        public float HeldSeconds => drawing ? Time.time - drawStart : 0f;

        /// <summary>How far the bow is drawn, 0 to 1 (the held pose, <see cref="HeldToolView"/>).</summary>
        public float DrawShare => drawing ? ArcheryShot.DrawShare(HeldSeconds) : 0f;

        /// <summary>True when the bow's reticle takes the place of the crosshair: a bow and arrows in hand, playing.</summary>
        public bool ShowsReticle => Bow != null && Playing;

        /// <summary>Raised when an arrow is loosed.</summary>
        public event System.Action<ArrowDefinition> Loosed;

        private bool Playing => player != null && player.enabled && !player.IsCursorFree;

        int IGuiDrawer.GuiDepth => 0;

        private void Awake()
        {
            player = GetComponent<PlayerController>();
            tools = GetComponent<PlayerToolUser>();
            inventory = GetComponent<PlayerInventory>();
            toolSounds = GetComponent<PlayerToolSounds>();
            heldView = GetComponent<HeldToolView>();
            hotbar = GetComponent<Hotbar>();
        }

        private void OnEnable()
        {
            GuiHost.Add(this);
        }

        private void OnDisable()
        {
            GuiHost.Remove(this);
            drawing = false;
        }

        private void OnDestroy()
        {
            foreach (Mesh mesh in arrowMeshes.Values)
            {
                Destroy(mesh);
            }
        }

        private void Update()
        {
            InputAction use = tools.UseInput;
            BowDefinition bow = Bow;
            if (bow == null || use == null || !Playing)
            {
                drawing = false;
                return;
            }
            // Changing bows lets the draw down.
            if (drawing && bow != drawnBow)
            {
                drawing = false;
            }
            if (!drawing)
            {
                if (use.WasPressedThisFrame())
                {
                    drawing = true;
                    drawnBow = bow;
                    drawStart = Time.time;
                }
                return;
            }
            if (use.IsPressed())
            {
                return;
            }
            float held = HeldSeconds;
            drawing = false;
            if (held >= ArcheryShot.MinimumDrawSeconds)
            {
                Loose(bow, held);
            }
        }

        /// <summary>
        /// Looses the held bow as if drawn for <paramref name="heldSeconds"/> (what letting go of Attack does): an arrow from
        /// the other hand's stack flies along the view. Returns the arrow in flight, or null without a bow and arrows in hand.
        /// </summary>
        public ArrowFlight Shoot(float heldSeconds)
        {
            BowDefinition bow = Bow;
            return bow != null ? Loose(bow, heldSeconds) : null;
        }

        // Looses an arrow from the other hand's stack: spent from it, flying along the aim strayed by the draw's spread.
        private ArrowFlight Loose(BowDefinition bow, float held)
        {
            if (!hotbar.TryGetBowPair(out int bowSlot, out int slot))
            {
                return null;
            }
            Inventory carried = inventory.Inventory;
            var arrow = (ArrowDefinition)carried[slot].Item;
            carried.RemoveAt(slot, 1);
            // GL916: each shot wears the bow; the last one breaks it, and that arrow still flies.
            if (bow.MaxHits > 0 && carried.Wear(bowSlot, bow.MaxHits))
            {
                tools.ReportBroken(bow);
            }

            Transform head = player.Head != null ? player.Head : transform;
            Vector3 direction = ArcheryShot.Scatter(head.forward, ArcheryShot.SpreadDegrees(held), Random.value, Random.value);
            Vector3 velocity = direction * ArcheryShot.LaunchSpeed(bow, held);
            Vector3 from = head.position + head.forward * 0.4f;
            Material material = heldView != null ? heldView.Material : null;
            ArrowFlight flight = ArrowFlight.Launch(arrow, MeshFor(arrow), material, from, velocity, ArcheryShot.Gravity(bow),
                transform, OnArrowHitAnimal);

            PlayerSounds sounds = toolSounds != null ? toolSounds.Sounds : null;
            if (sounds != null)
            {
                sounds.Play(sounds.BowRelease, toolSounds.Source);
                sounds.Play(sounds.ArrowFlight, flight.AddSource(), 0.7f);
            }
            Loosed?.Invoke(arrow);
            return flight;
        }

        private void OnArrowHitAnimal(bool killed)
        {
            PlayerSounds sounds = toolSounds != null ? toolSounds.Sounds : null;
            if (sounds != null && toolSounds.Source != null)
            {
                sounds.Play(sounds.HitMarker, toolSounds.Source, killed ? 1f : 0.85f);
            }
        }

        private Mesh MeshFor(ArrowDefinition arrow)
        {
            if (!arrowMeshes.TryGetValue(arrow, out Mesh mesh))
            {
                var model = new LowPolyMeshBuilder();
                ArcheryMeshes.AddArrow(model, arrow.ShaftTint, arrow.TipTint, arrow.IsPlain);
                mesh = model.Make(arrow.DisplayName);
                arrowMeshes[arrow] = mesh;
            }
            return mesh;
        }

        // The reticle: a rough circle of dots as wide as the shot may stray, shrinking to one dot as the draw steadies.
        void IGuiDrawer.DrawGui()
        {
            if (!Playing || hotbar == null)
            {
                return;
            }
            GameUi.Apply();
            var centre = new Vector2(UiScale.Width * 0.5f, UiScale.Height * 0.5f);
            if (!hotbar.TryGetBowPair(out _, out int slot))
            {
                string hint = hotbar.BowHint;
                if (hint != null)
                {
                    // Below the tool's name and the "broke" line.
                    GUI.Label(new Rect(centre.x - 130f, centre.y + 72f, 320f, 28f), hint);
                }
                return;
            }
            float spread = ArcheryShot.SpreadDegrees(HeldSeconds);
            Camera view = Camera.main;
            float halfFov = (view != null ? view.fieldOfView : 60f) * 0.5f * Mathf.Deg2Rad;
            float radius = Mathf.Tan(spread * Mathf.Deg2Rad) / Mathf.Tan(halfFov) * UiScale.Height * 0.5f;
            Color was = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.9f);
            if (radius < DotSize)
            {
                GUI.DrawTexture(new Rect(centre.x - DotSize * 0.5f, centre.y - DotSize * 0.5f, DotSize, DotSize), Texture2D.whiteTexture);
            }
            else
            {
                for (int i = 0; i < ReticleDots; i++)
                {
                    float angle = i * Mathf.PI * 2f / ReticleDots;
                    float r = radius * Wobble[i];
                    var at = new Vector2(centre.x + Mathf.Cos(angle) * r, centre.y + Mathf.Sin(angle) * r);
                    GUI.DrawTexture(new Rect(at.x - DotSize * 0.5f, at.y - DotSize * 0.5f, DotSize, DotSize), Texture2D.whiteTexture);
                }
            }
            GUI.color = was;
            ItemStack arrows = inventory.Inventory[slot];
            GUI.Label(new Rect(centre.x + 12f, centre.y + 36f, 260f, 28f), $"{arrows.Item.DisplayName} x{arrows.Count}");
        }
    }
}
