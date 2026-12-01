using System.Collections.Generic;
using Clube.Core;
using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// The hand or tool the player holds in the right hand, drawn in the lower right of the view (GL269), and its swing: a
    /// pick or hammer drops straight down onto the aim, stops there and recoils back; a hatchet or hand axe does the same at
    /// an angle across the trunk; a shovel thrusts and scoops; a chisel taps; a bare hand swipes across; a spear thrusts
    /// along the aim (<see cref="SpearThrust"/>, GL917). A swing plays on
    /// every use (<see cref="PlayerToolUser.Struck"/>, a hit that took nothing, a picked bush), shorter than the cooldown
    /// (GL270). Between swings it sways gently with breathing (quicker after running) and with the player's movement, which
    /// it trails a little. Hidden while a
    /// placeable is held or a screen is open. At dawn a note says tools are quicker (the early bird's bonus).
    /// In the list inventory the left hand's item is drawn too, mirrored on the left; it sways but never swings.
    /// </summary>
    public class HeldToolView : MonoBehaviour, IGuiDrawer
    {
        // A swing's keyframes: time 0-1, then the offset from rest (position, metres in the camera's frame) and the turn
        // (degrees, x then y then z) at that time.
        private struct Key
        {
            public float Time;
            public Vector3 Offset;
            public Vector3 Turn;

            public Key(float time, Vector3 offset, Vector3 turn)
            {
                Time = time;
                Offset = offset;
                Turn = turn;
            }
        }

        // A pick or hammer: raised high, dropped straight down onto the aim, stopped there a moment by the ground, then
        // knocked back towards the player before settling.
        private static readonly Key[] Strike =
        {
            new Key(0f, Vector3.zero, Vector3.zero),
            new Key(0.28f, new Vector3(-0.02f, 0.14f, -0.05f), new Vector3(-58f, 0f, 0f)),
            new Key(0.42f, new Vector3(-0.07f, -0.06f, 0.16f), new Vector3(62f, -4f, 0f)),
            new Key(0.52f, new Vector3(-0.07f, -0.06f, 0.16f), new Vector3(60f, -4f, 0f)),
            new Key(0.66f, new Vector3(-0.03f, 0.03f, -0.04f), new Vector3(-14f, 0f, 0f)),
            new Key(1f, Vector3.zero, Vector3.zero),
        };

        // A hatchet or hand axe: the same drop and recoil, but coming in at an angle across the trunk.
        private static readonly Key[] Chop =
        {
            new Key(0f, Vector3.zero, Vector3.zero),
            new Key(0.28f, new Vector3(0.05f, 0.12f, -0.05f), new Vector3(-48f, 20f, -38f)),
            new Key(0.42f, new Vector3(-0.12f, -0.04f, 0.15f), new Vector3(50f, -22f, 30f)),
            new Key(0.52f, new Vector3(-0.12f, -0.04f, 0.15f), new Vector3(48f, -22f, 30f)),
            new Key(0.66f, new Vector3(-0.02f, 0.03f, -0.04f), new Vector3(-12f, 6f, -8f)),
            new Key(1f, Vector3.zero, Vector3.zero),
        };

        private static readonly Key[] Dig =
        {
            new Key(0f, Vector3.zero, Vector3.zero),
            new Key(0.35f, new Vector3(-0.03f, -0.08f, 0.16f), new Vector3(35f, 0f, 0f)),
            new Key(0.6f, new Vector3(-0.02f, 0.02f, 0.08f), new Vector3(-25f, 0f, 5f)),
            new Key(1f, Vector3.zero, Vector3.zero),
        };

        private static readonly Key[] Tap =
        {
            new Key(0f, Vector3.zero, Vector3.zero),
            new Key(0.3f, new Vector3(0f, 0.02f, -0.02f), new Vector3(-12f, 0f, 0f)),
            new Key(0.45f, new Vector3(-0.01f, -0.03f, 0.07f), new Vector3(15f, 0f, 0f)),
            new Key(1f, Vector3.zero, Vector3.zero),
        };

        // A bare hand: a swipe from the right across in front, low over the ground, then back.
        private static readonly Key[] Grab =
        {
            new Key(0f, Vector3.zero, Vector3.zero),
            new Key(0.22f, new Vector3(0.06f, -0.02f, 0.06f), new Vector3(10f, 25f, -15f)),
            new Key(0.5f, new Vector3(-0.26f, -0.08f, 0.16f), new Vector3(35f, -45f, 20f)),
            new Key(0.62f, new Vector3(-0.28f, -0.07f, 0.14f), new Vector3(30f, -50f, 22f)),
            new Key(1f, Vector3.zero, Vector3.zero),
        };

        [Tooltip("The Clube/Held Item material.")]
        [SerializeField]
        private Material material;

        [Tooltip("Where the held item rests in the camera's frame: right, down, forward (metres).")]
        [SerializeField]
        private Vector3 restPosition = new Vector3(0.24f, -0.26f, 0.52f);

        [Tooltip("How it's turned at rest (degrees).")]
        [SerializeField]
        private Vector3 restTurn = new Vector3(-8f, -14f, 6f);

        [Tooltip("Seconds a swing takes.")]
        [SerializeField, Range(0.15f, 0.8f)]
        private float swingSeconds = 0.42f;

        private readonly Dictionary<ItemDefinition, Mesh> meshes = new Dictionary<ItemDefinition, Mesh>();
        private readonly Dictionary<ItemDefinition, HeldItemMeshes.HeldItem> lumps = new Dictionary<ItemDefinition, HeldItemMeshes.HeldItem>();
        private PlayerToolUser toolUser;
        private PlayerController player;
        private CharacterController body;
        private Camera view;
        private GameObject held;
        private MeshFilter filter;
        private Material instance;
        private FlameCluster flame;
        private ItemDefinition shown;
        private Hotbar hotbar;
        private PlayerInventory inventory;
        private GameObject leftHeld;
        private MeshFilter leftFilter;
        private Material leftInstance;
        private FlameCluster leftFlame;
        private ItemDefinition leftShown;
        private BoulderBashing bashing;
        private PlayerBow bow;
        private PlayerFlute flute;

        // GL905: the fully drawn bow's pose, against its rest.
        private static readonly Vector3 DrawnBowOffset = new Vector3(-0.17f, 0.09f, 0.05f);
        private static readonly Vector3 DrawnBowTurn = new Vector3(8f, 14f, -18f);

        // GL933: the flute raised to the mouth, against the rest pose: across the bottom of the view, the fist on the right.
        private static readonly Vector3 RaisedFluteOffset = new Vector3(-0.21f, 0.05f, -0.07f);
        private static readonly Vector3 RaisedFluteTurn = new Vector3(8f, 6f, 80f);
        private WorldView worldView;
        private bool shownSet;
        private Key[] swing;
        private bool thrusting;
        // GL917: the spear is drawn apart from the arm holding it, so a thrust turns the one and not the other.
        private GameObject spear;
        private MeshFilter spearFilter;
        private Mesh armMesh;
        private readonly Dictionary<ItemDefinition, Mesh> spears = new Dictionary<ItemDefinition, Mesh>();
        private bool oreReloading;
        private float swingTime = 1f;
        private float bobPhase;
        private float breathPhase;
        private float exertion;
        private Vector3 lag;
        private GUIStyle noteStyle;

        private const float TwoPi = Mathf.PI * 2f;
        private static readonly int MainTex = Shader.PropertyToID("_MainTex");
        private static readonly int Tiling = Shader.PropertyToID("_Tiling");
        private static readonly int Gloss = Shader.PropertyToID("_Gloss");

        /// <summary>The Clube/Held Item material, which dropped items are drawn with too (GL610).</summary>
        public Material Material => material;

        /// <summary>True while a swing plays.</summary>
        public bool Swinging => swingTime < 1f;

        private void Awake()
        {
            toolUser = GetComponent<PlayerToolUser>();
            player = GetComponent<PlayerController>();
            body = GetComponent<CharacterController>();
            view = GetComponentInChildren<Camera>(true);
            hotbar = GetComponent<Hotbar>();
            inventory = GetComponent<PlayerInventory>();
            bashing = GetComponent<BoulderBashing>();
        }

        private void OnEnable()
        {
            GuiHost.Add(this);
            if (toolUser != null)
            {
                toolUser.Struck += OnStruck;
                toolUser.Blocked += OnBlocked;
                toolUser.BushPicked += OnBushPicked;
                toolUser.Missed += OnMissed;
                toolUser.TargetStruck += OnMissed;
            }
            if (bashing != null)
            {
                bashing.OreCrushed += OnOreCrushed;
            }
        }

        private void OnDisable()
        {
            GuiHost.Remove(this);
            if (toolUser != null)
            {
                toolUser.Struck -= OnStruck;
                toolUser.Blocked -= OnBlocked;
                toolUser.BushPicked -= OnBushPicked;
                toolUser.Missed -= OnMissed;
                toolUser.TargetStruck -= OnMissed;
            }
            if (bashing != null)
            {
                bashing.OreCrushed -= OnOreCrushed;
            }
            if (held != null)
            {
                held.SetActive(false);
            }
            if (leftHeld != null)
            {
                leftHeld.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            foreach (Mesh mesh in meshes.Values)
            {
                Destroy(mesh);
            }
            foreach (Mesh mesh in spears.Values)
            {
                Destroy(mesh);
            }
            if (armMesh != null)
            {
                Destroy(armMesh);
            }
            if (instance != null)
            {
                Destroy(instance);
            }
            if (leftInstance != null)
            {
                Destroy(leftInstance);
            }
        }

        private void OnStruck(StrikeResult result)
        {
            Swing(toolUser.Current);
        }

        private void OnBlocked(string why)
        {
            Swing(toolUser.Current);
        }

        // A swing at nothing still swings (GL302).
        private void OnMissed(ToolDefinition tool)
        {
            Swing(tool);
        }

        private void OnBushPicked(Bush bush)
        {
            Swing(Grab);
        }

        // The hand brings the ore down on the boulder (GL459). While Place is held the crush cycle drives the pose instead
        // (GL898): the piece just struck is gone, and the next one comes up into the hand.
        private void OnOreCrushed(Vector3 at, VoxelMaterial ore)
        {
            if (bashing.IsCrushing)
            {
                oreReloading = true;
                return;
            }
            Swing(Strike);
        }

        // Where a held piece of ore is in its crush cycle (GL898), phase 0-1 with the crush at 1: after a crush it is gone
        // (the particles fly), then a new piece rises into the hand, then it winds up and strikes, landing as the cycle ends.
        // False while the piece is gone.
        private bool CrushPose(float phase, out Vector3 offset, out Vector3 turn)
        {
            const float Gone = 0.3f;
            const float Risen = 0.5f;
            // Strike's keyframe at 0.42 is the blow landing.
            const float Impact = 0.42f;
            offset = Vector3.zero;
            turn = Vector3.zero;
            if (oreReloading && phase < Gone)
            {
                return false;
            }
            if (oreReloading && phase < Risen)
            {
                float rise = 1f - (phase - Gone) / (Risen - Gone);
                offset = new Vector3(0f, -0.25f * rise * rise, 0f);
                return true;
            }
            float start = oreReloading ? Risen : 0f;
            Sample(Strike, Mathf.Clamp01((phase - start) / (1f - start)) * Impact, out offset, out turn);
            return true;
        }

        private void Swing(Key[] keys)
        {
            swing = keys;
            thrusting = false;
            swingTime = 0f;
        }

        // A tool's use: its keyframed swing, or the spear's thrust (GL917).
        private void Swing(ToolDefinition tool)
        {
            if (HeldToolMeshes.ShapeOf(tool) != HeldShape.Spear)
            {
                Swing(SwingFor(tool));
                return;
            }
            swing = null;
            thrusting = true;
            swingTime = 0f;
        }

        private static Key[] SwingFor(ToolDefinition tool)
        {
            switch (HeldToolMeshes.ShapeOf(tool))
            {
                case HeldShape.Pick:
                case HeldShape.Hammer:
                    return Strike;
                case HeldShape.Hatchet:
                case HeldShape.HandAxe:
                    return Chop;
                case HeldShape.Shovel:
                    return Dig;
                case HeldShape.CarvingKnife:
                case HeldShape.Chisel:
                    return Tap;
                default:
                    return Grab;
            }
        }

        private void LateUpdate()
        {
            if (view == null || material == null || toolUser == null)
            {
                return;
            }
            EnsureHeld();
            ToolDefinition tool = toolUser.Current;
            // A torch or a bucket selected is held in place of the hand (GL287, GL319).
            ItemDefinition selected = hotbar != null ? hotbar.SelectedStack.Item : null;
            bool carried = IsCarried(selected);
            bool playing = player != null && player.enabled && !player.IsInMenu;
            bool visible = (tool != null || carried) && playing;
            held.SetActive(visible);

            // Sway: breathing (slow when still, quicker and deeper after running), the step's bob while moving, and a
            // lag against the way the player moves, so the tool trails a little behind.
            Vector3 velocity = body != null ? body.velocity : Vector3.zero;
            float speed = new Vector2(velocity.x, velocity.z).magnitude;
            float pace = Mathf.Clamp01(speed / 5f);
            exertion = Mathf.MoveTowards(exertion, pace, Time.deltaTime * (pace > exertion ? 0.4f : 0.08f));
            breathPhase += Time.deltaTime * TwoPi * Mathf.Lerp(0.22f, 0.5f, exertion);
            bobPhase += Time.deltaTime * Mathf.Lerp(0f, 10f, pace);
            float breath = Mathf.Sin(breathPhase) * Mathf.Lerp(0.004f, 0.009f, exertion);
            float step = Mathf.Lerp(0f, 0.013f, pace);
            Vector3 sway = new Vector3(Mathf.Cos(bobPhase * 0.5f) * step * 0.7f, breath + Mathf.Sin(bobPhase) * step, 0f);
            Vector3 local = view.transform.InverseTransformDirection(velocity);
            lag = Vector3.Lerp(lag, local, 1f - Mathf.Exp(-6f * Time.deltaTime));
            sway -= new Vector3(lag.x, lag.y, lag.z * 0.5f) * 0.006f;
            Vector3 swayTurn = new Vector3(-lag.y * 0.8f + breath * 120f, 0f, lag.x * 1.5f);

            UpdateLeft(playing, sway, swayTurn);
            if (!visible)
            {
                return;
            }
            ItemDefinition item = carried ? selected : tool;
            if (!shownSet || item != shown)
            {
                shown = item;
                shownSet = true;
                filter.sharedMesh = MeshFor(item, instance);
                ShowSpear(item as ToolDefinition);
                ShowFlame(item is TorchDefinition lit && lit.IsLit);
            }

            // The swing, eased between its keyframes.
            Vector3 offset = Vector3.zero, turn = Vector3.zero;
            if ((swing != null || thrusting) && swingTime < 1f)
            {
                swingTime = Mathf.Min(1f, swingTime + Time.deltaTime / swingSeconds);
                if (swing != null)
                {
                    Sample(swing, swingTime, out offset, out turn);
                }
            }
            if (item is BowDefinition)
            {
                float drawn = Drawn();
                offset += DrawnBowOffset * drawn;
                turn += DrawnBowTurn * drawn;
            }
            if (item is FluteDefinition)
            {
                float raised = Raised();
                offset += RaisedFluteOffset * raised;
                turn += RaisedFluteTurn * raised;
            }
            if (bashing != null && bashing.IsCrushing && carried)
            {
                swingTime = 1f;
                if (!CrushPose(bashing.CrushPhase, out offset, out turn))
                {
                    held.SetActive(false);
                    return;
                }
            }
            else
            {
                oreReloading = false;
            }

            Transform t = held.transform;
            t.localPosition = restPosition + offset + sway;
            t.localRotation = Quaternion.Euler(restTurn + turn + swayTurn);
            if (spear != null && spear.activeSelf)
            {
                // The thrust moves the hand and turns the spear in it; the arm keeps its rest turn.
                Quaternion shaft = t.localRotation;
                if (thrusting && swingTime < 1f)
                {
                    SpearThrust.Pose(swingTime, t.localPosition, t.localRotation, out Vector3 position, out shaft);
                    t.localPosition = position;
                }
                spear.transform.localRotation = Quaternion.Inverse(t.localRotation) * shaft;
            }
            if (flame != null && flame.Shown && hotbar != null && hotbar.SelectedStack.Item is TorchDefinition burning)
            {
                flame.Animate(Mathf.Lerp(0.55f, 1f, burning.Left(hotbar.SelectedStack) * 4f));
            }
        }

        // A spear in the right hand: the arm as the held model, the spear alone as its child.
        private void ShowSpear(ToolDefinition tool)
        {
            bool holds = tool != null && HeldToolMeshes.ShapeOf(tool) == HeldShape.Spear;
            if (spear != null)
            {
                spear.SetActive(holds);
            }
            if (!holds)
            {
                return;
            }
            if (spear == null)
            {
                spear = NewHeldObject("Held spear", instance, out spearFilter);
                spear.transform.SetParent(held.transform, false);
            }
            if (armMesh == null)
            {
                armMesh = HeldToolMeshes.BuildArm();
            }
            if (!spears.TryGetValue(tool, out Mesh mesh))
            {
                mesh = HeldToolMeshes.Build(tool, false);
                spears.Add(tool, mesh);
            }
            filter.sharedMesh = armMesh;
            spearFilter.sharedMesh = mesh;
        }

        // GL905: drawing the bow brings it in to the middle of the view, upright and canted, as the string comes back.
        private float Drawn()
        {
            if (bow == null)
            {
                TryGetComponent(out bow);
            }
            return bow != null ? Mathf.SmoothStep(0f, 1f, bow.DrawShare) : 0f;
        }

        // GL933: playing the flute raises it to the mouth, across the bottom of the view.
        private float Raised()
        {
            if (flute == null)
            {
                TryGetComponent(out flute);
            }
            return flute != null ? flute.RaisedShare : 0f;
        }

        private static bool IsCarried(ItemDefinition item)
        {
            return item is TorchDefinition || item is BucketDefinition || HeldItemMeshes.IsHeldAsModel(item);
        }

        // The list inventory's left hand (prototype): what it holds, drawn mirrored on the left of the view. It never swings,
        // since tools work from the right hand; a bow there draws (GL907). A torch there burns and lights the way (TorchBurner).
        private void UpdateLeft(bool playing, Vector3 sway, Vector3 swayTurn)
        {
            ItemDefinition item = hotbar != null && inventory != null && inventory.UsesList ? hotbar.LeftStack.Item : null;
            bool visible = playing && (item is ToolDefinition || IsCarried(item));
            if (!visible)
            {
                if (leftHeld != null)
                {
                    leftHeld.SetActive(false);
                }
                return;
            }
            if (leftHeld == null)
            {
                leftInstance = new Material(material) { name = material.name + " (left)" };
                leftHeld = NewHeldObject("Held left", leftInstance, out leftFilter);
            }
            leftHeld.SetActive(true);
            if (item != leftShown)
            {
                leftShown = item;
                leftFilter.sharedMesh = MeshFor(item, leftInstance);
                bool lit = item is TorchDefinition torch && torch.IsLit;
                if (lit && leftFlame == null)
                {
                    leftFlame = new FlameCluster(leftHeld.transform, new Vector3(0.006f, 0.405f, 0.035f), 0.085f, leftInstance);
                }
                if (leftFlame != null)
                {
                    leftFlame.Shown = lit;
                }
            }
            var mirror = new Vector3(-1f, 1f, 1f);
            Transform t = leftHeld.transform;
            // The rest pose and a bow's draw are mirrored.
            float drawn = item is BowDefinition ? Drawn() : 0f;
            Vector3 turned = restTurn + DrawnBowTurn * drawn + swayTurn;
            t.localPosition = Vector3.Scale(restPosition + DrawnBowOffset * drawn + sway, mirror);
            t.localRotation = Quaternion.Euler(turned.x, -turned.y, -turned.z);
            if (leftFlame != null && leftFlame.Shown && hotbar.LeftStack.Item is TorchDefinition burning)
            {
                leftFlame.Animate(Mathf.Lerp(0.55f, 1f, burning.Left(hotbar.LeftStack) * 4f));
            }
        }

        private static void Sample(Key[] keys, float time, out Vector3 offset, out Vector3 turn)
        {
            for (int i = 1; i < keys.Length; i++)
            {
                if (time <= keys[i].Time)
                {
                    Key a = keys[i - 1], b = keys[i];
                    float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a.Time, b.Time, time));
                    offset = Vector3.Lerp(a.Offset, b.Offset, t);
                    turn = Vector3.Lerp(a.Turn, b.Turn, t);
                    return;
                }
            }
            offset = keys[keys.Length - 1].Offset;
            turn = keys[keys.Length - 1].Turn;
        }

        private void EnsureHeld()
        {
            if (held != null)
            {
                return;
            }
            instance = new Material(material) { name = material.name + " (held)" };
            held = NewHeldObject("Held tool", instance, out filter);
        }

        private GameObject NewHeldObject(string name, Material shared, out MeshFilter meshFilter)
        {
            var go = new GameObject(name);
            go.transform.SetParent(view.transform, false);
            meshFilter = go.AddComponent<MeshFilter>();
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = shared;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return go;
        }

        // A lit torch's flame: the dancing cluster on the torch head (GL314), in the held material (vertex alpha 0 glows).
        private void ShowFlame(bool lit)
        {
            if (lit && flame == null)
            {
                flame = new FlameCluster(held.transform, new Vector3(0.006f, 0.405f, 0.035f), 0.085f, instance);
            }
            if (flame != null)
            {
                flame.Shown = lit;
            }
        }

        private Mesh MeshFor(ItemDefinition item, Material target)
        {
            if (!meshes.TryGetValue(item, out Mesh mesh))
            {
                if (HeldItemMeshes.IsHeldAsModel(item))
                {
                    HeldItemMeshes.HeldItem made = HeldItemMeshes.For(item, Materials());
                    lumps.Add(item, made);
                    mesh = made.Mesh;
                }
                else
                {
                    mesh = item is TorchDefinition torch ? HeldToolMeshes.BuildTorch(torch.IsLit)
                        : item is BucketDefinition ? HeldToolMeshes.BuildBucket()
                        : HeldToolMeshes.Build(item as ToolDefinition);
                }
                meshes.Add(item, mesh);
            }
            // The texture a lump of ore or stone wears (GL754); the rest of the held things are vertex-coloured.
            bool textured = lumps.TryGetValue(item, out HeldItemMeshes.HeldItem lump) && lump.Texture != null;
            target.SetTexture(MainTex, textured ? lump.Texture : Texture2D.whiteTexture);
            target.SetFloat(Tiling, textured ? lump.Tiling : 1f);
            target.SetFloat(Gloss, textured ? lump.Gloss : 0f);
            return mesh;
        }

        // The terrain materials a held lump of ore or stone takes its colour from (GL693).
        private MaterialRegistry Materials()
        {
            if (worldView == null)
            {
                worldView = FindAnyObjectByType<WorldView>();
            }
            return worldView != null ? worldView.Config.Materials : null;
        }

        int IGuiDrawer.GuiDepth => 0;

        void IGuiDrawer.DrawGui()
        {
            GameUi.Apply();
            if (toolUser == null || player == null || !player.enabled || player.IsInMenu || !toolUser.EarlyBird)
            {
                return;
            }
            noteStyle ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = GameUi.Font(13),
                normal = { textColor = new Color(1f, 0.85f, 0.45f) },
            };
            // GL937: at the top centre, where nothing else sits, clear of the key list and the notices under the crosshair.
            GameUi.OutlinedLabel(new Rect(UiScale.Width * 0.5f - 300f, 12f, 600f, 30f), $"Early bird: tools 25% quicker until {Mathf.FloorToInt(toolUser.EarlyBirdEnds):00}:{Mathf.RoundToInt(toolUser.EarlyBirdEnds % 1f * 60f):00}", noteStyle);
        }
    }
}
