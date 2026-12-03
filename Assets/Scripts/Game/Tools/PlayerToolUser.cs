using System;
using System.Collections.Generic;
using Clube.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Clube.Game
{
    /// <summary>
    /// The player working the ground with a tool (GL1, GL2, GL5): aims at the voxel under the
    /// view's centre, finds the voxels the held tool reaches and their solid corners, and hits
    /// those on Use, at the tool's rate while held. Rock cracks, loosens and is collected (<see cref="ToolStrike"/>);
    /// each collected item is reported through <see cref="Collected"/>.
    /// </summary>
    /// <remarks>
    /// The tool is whatever the <see cref="Hotbar"/>'s selected slot holds (GL7), or the bare
    /// <see cref="hand"/> when that isn't a tool. Only works while the
    /// <see cref="PlayerController"/> is enabled and its cursor is locked.
    /// </remarks>
    [RequireComponent(typeof(PlayerController))]
    public class PlayerToolUser : MonoBehaviour, IGuiDrawer
    {
        [SerializeField]
        private WorldView worldView;

        [Tooltip("Hits with the held tool (Attack).")]
        [SerializeField]
        private InputActionReference useAction;

        [Tooltip("Picks the held item; without one, the hand is always held.")]
        [SerializeField]
        private Hotbar hotbar;

        [Tooltip("Used when the selected hotbar slot holds no tool: bare hands.")]
        [SerializeField]
        private ToolDefinition hand;

        [Tooltip("Hard materials break in stages, solid → cracked → loose (GL3). Off: each comes off whole when broken (the 2026-10-13 hit-count playtest).")]
        [SerializeField]
        private bool breakInStages;

        [Tooltip("How far from the head a tool reaches, in metres.")]
        [SerializeField, Min(0f)]
        private float reach = 4f;

        [Tooltip("The collecting test (GL96): how a hit takes the ground, and the sphere modes' sizes and amounts.")]
        [SerializeField]
        private CollectingSettings collecting = new CollectingSettings();

        private readonly List<Vector3Int> targets = new List<Vector3Int>();

        // The aimed voxel's corners holding ground, when a hit takes only the sample under the dot (GL154,
        // GL155): the hand looks among them for a loose stone to lift whole.
        private readonly List<Vector3Int> aimedCorners = new List<Vector3Int>();
        private readonly List<Vector3Int> measuredSamples = new List<Vector3Int>();
        private readonly List<PendingGather> pendingGathers = new List<PendingGather>();
        private readonly RegionVolume regionVolume = new RegionVolume();
        private float solidBefore;
        private bool measuring;
        // The voxel's other corners a hand or hand axe hit mixes in (GL172).
        private readonly List<Vector3Int> mixTargets = new List<Vector3Int>();
        private readonly Dictionary<VoxelMaterial, float> owed = new Dictionary<VoxelMaterial, float>();
        private readonly Dictionary<VoxelMaterial, float> minedOwed = new Dictionary<VoxelMaterial, float>();
        private readonly Gathering gathering = new Gathering();
        private readonly List<GatheredStack> gathered = new List<GatheredStack>();
        private VoxelMaterial aimedTarget;
        private readonly List<ItemDefinition> collected = new List<ItemDefinition>();
        private readonly List<MinedSample> minedFrom = new List<MinedSample>();
        private PlayerController player;
        private PlayerConsumables consumables;
        private PlayerInteractor interactor;
        private PlayerParcels parcels;
        private StumpWorktops stumps;
        private BoulderWorksites boulders;
        private bool claimInReach;
        private OreKnowledge knowledge;
        private PlayerSkills skills;
        private float nextHitTime;
        private DayNightCycle dayNight;
        private string brokenName;
        private float brokenUntil;
        private BushScatter bushes;
        // After a bush is picked, the held Attack does nothing more until it is let go (GL241): the ground behind stays.
        private bool waitForRelease;
        // GL975: this Attack press has dug or picked something, so while it's held the bushes and reeds the view passes
        // over are picked too, at the tool's pace, without stopping the dig.
        private bool holdGathering;
        // This frame's aim is on ground the tool isn't made for (GL242): only the sample under the dot is worked.
        private bool offKindHit;

        private ToolTipPopup toolTips;

        /// <summary>Raised for each item a hit collects, one at a time, with its contents (mixed ore, GL32).</summary>
        public event Action<ItemStack> Collected;

        /// <summary>Raised when a hit takes nothing of what it's aimed at, with why (GL152: "Maple wood needs a better tool", GL925).</summary>
        public event Action<string> Blocked;

        /// <summary>Raised for each sample a hit breaks and collects, with its material (GL47: experience).</summary>
        public event Action<VoxelMaterial> Mined;

        /// <summary>
        /// Raised for each sample a hit breaks and collects, with its material, where it was (world
        /// position) and what it held (GL73: the mining journal's depth and grade).
        /// </summary>
        public event Action<VoxelMaterial, Vector3, Composition> Unearthed;

        /// <summary>Raised when a hit lands, with what it did.</summary>
        public event Action<StrikeResult> Struck;

        /// <summary>Raised after a chisel hit (GL87), with the voxels it reached and what it did.</summary>
        public event Action<VoxelReach, ChiselResult> Chiselled;

        /// <summary>Raised when an Attack press picks the bush aimed at (GL238): it's gone, and drops its leaves and sticks.</summary>
        public event Action<Bush> BushPicked;

        /// <summary>Raised when Attack strikes an <see cref="IToolTarget"/> (an animal, GL607) with the tool.</summary>
        public event Action<ToolDefinition> TargetStruck;

        /// <summary>Raised when Attack swings at nothing in reach (GL302): the swing and a whoosh, no hit.</summary>
        public event Action<ToolDefinition> Missed;

        /// <summary>A hit aimed at a plant (a tree's wood or leaves) landed, on the samples of this box (GL344: felling looks there).</summary>
        public event Action<VoxelBox> Chopped;

        /// <summary>Whether the view is on a bush within reach, in front of the ground (GL238).</summary>
        public bool HasBush { get; private set; }

        /// <summary>The bush aimed at, while <see cref="HasBush"/>.</summary>
        public Bush AimedBush { get; private set; }

        /// <summary>
        /// The tool in hand: the selected hotbar slot's, or the hand. Null with neither, and while
        /// a placeable item or a bucket is selected (the hands are carrying it, GL23, GL319), or the
        /// arrows of a bow held in the left hand (GL907).
        /// </summary>
        public ToolDefinition Current => hotbar == null ? hand
            : hotbar.SelectedStack.Item is PlaceableDefinition || hotbar.SelectedStack.Item is BucketDefinition ? null
            : hotbar.SelectedStack.Item is ArrowDefinition && hotbar.LeftStack.Item is BowDefinition ? null
            : hotbar.ToolStack.Item is ToolDefinition tool ? tool
            : hand;

        /// <summary>
        /// True when a real tool is in hand (a pick, axe, shovel, chisel...), not the bare hand or a non-tool item.
        /// </summary>
        public bool HoldsTool => Current != null && Current != hand;

        /// <summary>The material under the dot when the last hit landed, or null (for its sound).</summary>
        public VoxelMaterial HitMaterial { get; private set; }

        /// <summary>How hits take the ground (GL96); the lab panel switches it in play.</summary>
        public CollectingSettings Collecting => collecting;

        /// <summary>True when this frame's reach is an area-of-impact sphere (GL96) rather than voxels.</summary>
        public bool ReachIsSphere { get; private set; }

        /// <summary>The sphere's centre (world view space) and radius in metres; valid while <see cref="ReachIsSphere"/>.</summary>
        public Vector3 ImpactCentre { get; private set; }

        public float ImpactRadius { get; private set; }

        /// <summary>Whether a voxel is in this frame's reach: inside the voxel reach, or its middle inside the sphere.</summary>
        public bool Reaches(Vector3Int voxel)
        {
            if (!ReachIsSphere)
            {
                return Reach.Contains(voxel);
            }
            float size = worldView.World.Grid.VoxelSize;
            return (((Vector3)voxel + Vector3.one * 0.5f) * size - ImpactCentre).sqrMagnitude <= ImpactRadius * ImpactRadius;
        }

        /// <summary>True when the held tool is aimed at ground within reach this frame.</summary>
        public bool HasReach { get; private set; }

        /// <summary>The voxels the held tool reaches this frame (global voxel indices); valid while <see cref="HasReach"/>.</summary>
        public VoxelReach Reach { get; private set; }

        /// <summary>The samples the held tool would hit this frame, as global samples of <see cref="World"/>.</summary>
        public IReadOnlyList<Vector3Int> Targets => targets;

        /// <summary>Damage carried by half-broken samples.</summary>
        public StrikeDamage Damage { get; } = new StrikeDamage();

        /// <summary>The world being worked on, or null before it exists.</summary>
        public WorldView WorldView => worldView;

        /// <summary>The Attack input (left mouse), or null when none is set: the bow draws on it too (GL905).</summary>
        public UnityEngine.InputSystem.InputAction UseInput => useAction != null ? useAction.action : null;

        private void Awake()
        {
            player = GetComponent<PlayerController>();
            consumables = GetComponent<PlayerConsumables>();
            interactor = GetComponent<PlayerInteractor>();
            parcels = GetComponent<PlayerParcels>();
            stumps = GetComponent<StumpWorktops>();
            boulders = GetComponent<BoulderWorksites>();
            knowledge = GetComponent<OreKnowledge>();
            skills = GetComponent<PlayerSkills>();
            // GL895: the wrong-tool popups, on the player without a scene edit.
            if (!TryGetComponent(out toolTips))
            {
                toolTips = gameObject.AddComponent<ToolTipPopup>();
            }
        }

        private void OnEnable()
        {
            GuiHost.Add(this);
            useAction?.action.Enable();
        }

        private void OnDisable()
        {
            GuiHost.Remove(this);
            targets.Clear();
            HasReach = false;
            HasBush = false;
            ReachIsSphere = false;
        }

        private void Update()
        {
            targets.Clear();
            offKindHit = false;
            HasReach = false;
            HasBush = false;
            ReachIsSphere = false;
            if (useAction == null || !useAction.action.IsPressed() || useAction.action.WasPressedThisFrame())
            {
                // A new press (or none) starts gathering afresh (GL975).
                holdGathering = false;
            }
            if (!player.enabled || player.IsCursorFree || worldView == null || !worldView.IsReady)
            {
                return;
            }

            // Looking at a station or another usable thing: Interact is for it, and the
            // ground behind it is left alone. A furnace or campfire is ground itself: tools still break it (GL141).
            if (interactor != null && interactor.Target != null && !interactor.TargetIsGround)
            {
                return;
            }

            ToolDefinition tool = Current;
            // A bow or flute in hand: Attack draws and looses it (PlayerBow, GL905) or plays it (PlayerFlute, GL933), and
            // never works the ground or grabs.
            if (tool == null || tool is BowDefinition || tool is FluteDefinition)
            {
                return;
            }

            string locked = Lockout?.Invoke();
            if (locked != null)
            {
                if (useAction != null && useAction.action.WasPressedThisFrame())
                {
                    lockHint = locked;
                    lockHintUntil = Time.time + 2.5f;
                }
                return;
            }

            bool pressed = useAction != null && useAction.action.WasPressedThisFrame();
            bool held = useAction != null && useAction.action.IsPressed();

            // A bush in front of the ground: Attack picks it whole (GL238), and the ground behind is left alone. A held
            // Attack that is already digging or picking picks each bush or reed clump it passes over (GL975).
            if (AimBush(out Bush bush))
            {
                HasBush = true;
                AimedBush = bush;
                bool sweeping = held && holdGathering && !pressed;
                if ((pressed || sweeping) && Time.time >= nextHitTime && bushes.Pick(bush))
                {
                    nextHitTime = Time.time + CooldownFor(tool);
                    BushPicked?.Invoke(bush);
                    // Only a fresh press on a bush leaves the ground behind alone until let go (GL241); a dig sweeping
                    // over one carries on.
                    waitForRelease |= !sweeping;
                    holdGathering = true;
                }
                return;
            }

            // An animal in front of the ground: Attack strikes it with the held tool (GL607), and the ground is left alone.
            if (AimToolTarget(out IToolTarget struck))
            {
                if (useAction != null && useAction.action.WasPressedThisFrame() && Time.time >= nextHitTime)
                {
                    Strike(struck, tool);
                }
                return;
            }

            // The press that picked a bush doesn't go on to dig the grass that was behind it (GL241).
            if (waitForRelease)
            {
                if (useAction != null && useAction.action.IsPressed())
                {
                    return;
                }
                waitForRelease = false;
            }

            claimInReach = false;
            if (boulders == null)
            {
                // BoulderBashing adds it in its own Awake, which may come after this one's.
                boulders = GetComponent<BoulderWorksites>();
            }
            FindTargets(tool);
            // GL956: a claimed stump or boulder is left whole; the player is told how to free it.
            if (claimInReach && useAction != null && useAction.action.WasPressedThisFrame())
            {
                lockHint = $"Claimed: unclaim it from its screen ({KeyBindings.Key("Interact", "E")}) before cutting it away";
                lockHintUntil = Time.time + 2.5f;
            }
            if (ShouldHit(tool))
            {
                Hit(tool);
                holdGathering = true;
            }
            else if (targets.Count == 0 && useAction != null && useAction.action.WasPressedThisFrame() && Time.time >= nextHitTime)
            {
                // Nothing in reach (the sky, ground too far): the tool still swings, through the air (GL302).
                nextHitTime = Time.time + CooldownFor(tool);
                Missed?.Invoke(tool);
            }
        }

        /// <summary>Hands an item to whoever takes what the tools collect (the inventory, the pickup notice): a bush's drops (GL237, GL238).</summary>
        public void Deliver(ItemStack stack)
        {
            if (!stack.IsEmpty)
            {
                Collected?.Invoke(stack);
            }
        }

        /// <summary>
        /// Hits a tool target with a tool (GL607), as an Attack press on it does: the swing's cooldown and wear, and
        /// <see cref="TargetStruck"/>. The press doesn't go on to dig what was behind it.
        /// </summary>
        public void Strike(IToolTarget target, ToolDefinition tool)
        {
            Transform head = player.Head != null ? player.Head : transform;
            nextHitTime = Time.time + CooldownFor(tool);
            target.Strike(tool, head.position);
            WearTool(tool);
            TargetStruck?.Invoke(tool);
            waitForRelease = true;
        }

        // What the view is on within reach that a tool can strike, when nothing (ground, a wall) stands in front of it.
        private bool AimToolTarget(out IToolTarget target)
        {
            target = null;
            Transform head = player.Head != null ? player.Head : transform;
            int count = Physics.RaycastNonAlloc(head.position, head.forward, targetHits, reach, ~0, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = targetHits[i];
                if (hit.collider.transform.IsChildOf(transform) || hit.distance >= nearest)
                {
                    continue;
                }
                nearest = hit.distance;
                target = hit.collider.GetComponentInParent<IToolTarget>();
            }
            if (target != null && !target.CanBeStruck)
            {
                target = null;
            }
            return target != null;
        }

        private readonly RaycastHit[] targetHits = new RaycastHit[8];

        // The bush the view is on within reach, when no ground stands in front of it.
        private bool AimBush(out Bush bush)
        {
            bush = default;
            if (bushes == null)
            {
                bushes = worldView.GetComponent<BushScatter>();
                if (bushes == null)
                {
                    return false;
                }
            }
            Transform head = player.Head != null ? player.Head : transform;
            var ray = new Ray(head.position, head.forward);
            if (!bushes.Raycast(ray, reach, out bush, out float distance))
            {
                return false;
            }
            return !worldView.Raycast(ray, out WorldHit hit)
                   || (worldView.transform.TransformPoint(hit.Point) - head.position).magnitude > distance;
        }

        // Locked land (GL42) and claimed stumps and boulders (GL956) are left alone: the tool works right up to them.
        private void DropLocked()
        {
            targets.RemoveAll(sample => !CanWork(sample));
        }

        /// <summary>Whether a hit may change this sample: not on locked land (GL42), not part of a claimed stump or boulder (GL956).</summary>
        private bool CanWork(Vector3Int sample)
        {
            if (parcels != null && !parcels.CanEditSample(sample))
            {
                return false;
            }
            bool claimed = (boulders != null && boulders.Locks(sample))
                || (stumps != null && stumps.IsClaimedStump(worldView.World, worldView.Config.Materials, worldView.Config.IsoLevel, sample));
            claimInReach |= claimed;
            return !claimed;
        }

        private void FindTargets(ToolDefinition tool)
        {
            Transform head = player.Head != null ? player.Head : transform;
            if (!worldView.Raycast(new Ray(head.position, head.forward), out WorldHit hit)
                || (worldView.transform.TransformPoint(hit.Point) - head.position).sqrMagnitude > reach * reach)
            {
                return;
            }
            // Where the hit lands: what's under the dot is what it's aimed at (GL120).
            ImpactCentre = hit.Point;

            if (tool.Chisels)
            {
                AimChisel(hit);
                return;
            }
            if (collecting.UsesSphere)
            {
                AimSphere(tool, hit);
                return;
            }

            // A tool made for one kind of ground reaches wide only on it; elsewhere it hits the aimed voxel alone.
            Vector3Int aimed = ToolStrike.AimedVoxel(worldView.World, hit);
            VoxelMaterial ground = tool.WideOn == ReachOn.Anything
                ? null
                : ToolStrike.AimedMaterial(worldView.World, aimed, worldView.Config.IsoLevel, worldView.Config.Materials);
            Reach = tool.ReachesWideOn(ground) ? tool.ImpactAround(aimed) : VoxelReach.Around(aimed, 1, false);
            HasReach = true;
            ToolStrike.FindTargets(worldView.World, Reach, worldView.Config.IsoLevel, targets);
            // Locked land (GL42) is left alone: the tool digs right up to the border.
            DropLocked();
        }

        // The chisel reaches the one voxel on the grid the player looks into (GL92): the one just past the
        // hit point along the view, so a sharp wall picks the voxel behind it. Its targets are its solid
        // corners, for the cursor and so a hit needs ground to work on.
        private void AimChisel(WorldHit hit)
        {
            World world = worldView.World;
            Transform head = player.Head != null ? player.Head : transform;
            Vector3 along = worldView.transform.InverseTransformDirection(head.forward).normalized;
            Vector3Int voxel = world.Grid.WorldToVoxel(hit.Point + along * (world.Grid.VoxelSize * 0.05f));
            float iso = worldView.Config.IsoLevel;
            if (!ChiselStrike.CanCarve(world, voxel, iso))
            {
                voxel = ToolStrike.AimedVoxel(world, hit);
                if (!ChiselStrike.CanCarve(world, voxel, iso))
                {
                    return;
                }
            }
            Reach = VoxelReach.Around(voxel, 1, false);
            HasReach = true;
            ToolStrike.FindTargets(world, Reach, iso, targets);
            DropLocked();
        }

        // The hand and the hand axe in the sphere modes (GL106, GL154, GL155): only the voxel under the dot, the
        // one just past the hit point along the view, and of its corners only the ground sample nearest the hit
        // point is what a hit lowers or takes; a sphere, or even the voxel's 8 corners, dents several voxels at once.
        private void AimSample(WorldHit hit)
        {
            AimVoxel(hit);
            aimedCorners.Clear();
            aimedCorners.AddRange(targets);
            if (targets.Count <= 1)
            {
                return;
            }
            // Solid samples first, so every hit makes headway on the surface it's aimed at.
            World world = worldView.World;
            float iso = worldView.Config.IsoLevel;
            float voxel = world.Grid.VoxelSize;
            Vector3Int nearest = targets[0];
            float nearestScore = float.MaxValue;
            foreach (Vector3Int sample in targets)
            {
                bool solid = (world.GetDensity(sample) ?? 0f) >= iso;
                float score = ((Vector3)sample * voxel - ImpactCentre).sqrMagnitude + (solid ? 0f : 1e6f);
                if (score < nearestScore)
                {
                    nearestScore = score;
                    nearest = sample;
                }
            }
            targets.Clear();
            targets.Add(nearest);
        }

        private void AimVoxel(WorldHit hit)
        {
            World world = worldView.World;
            Transform head = player.Head != null ? player.Head : transform;
            Vector3 along = worldView.transform.InverseTransformDirection(head.forward).normalized;
            Vector3Int voxel = world.Grid.WorldToVoxel(hit.Point + along * (world.Grid.VoxelSize * 0.05f));
            if (!CornersWithGround(world, voxel))
            {
                voxel = ToolStrike.AimedVoxel(world, hit);
                if (!CornersWithGround(world, voxel))
                {
                    return;
                }
            }
            ImpactCentre = hit.Point;
            Reach = VoxelReach.Around(voxel, 1, false);
            HasReach = true;
            DropLocked();
        }

        // Fills the targets with a voxel's corners that hold any ground; false when none do.
        private bool CornersWithGround(World world, Vector3Int voxel)
        {
            targets.Clear();
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3Int sample = voxel + new Vector3Int(corner & 1, (corner >> 1) & 1, (corner >> 2) & 1);
                float? density = world.GetDensity(sample);
                if (density.HasValue && density.Value > 0f)
                {
                    targets.Add(sample);
                }
            }
            return targets.Count > 0;
        }

        // The collecting test's sphere (GL96): every sample with ground inside a sphere round the hit point,
        // the hand's smaller than a tool's. Reach is the box of voxels round it, for the cursor.
        private void AimSphere(ToolDefinition tool, WorldHit hit)
        {
            offKindHit = IsOffKind(tool, hit);
            if (TakesAimedSample(tool))
            {
                AimSample(hit);
                return;
            }
            World world = worldView.World;
            float radius = tool == hand ? collecting.HandRadius : collecting.ToolRadius * tool.ReachScale;
            ImpactCentre = hit.Point;
            ImpactRadius = radius;
            ReachIsSphere = true;
            Vector3Int min = world.Grid.WorldToVoxel(hit.Point - Vector3.one * radius);
            Vector3Int max = world.Grid.WorldToVoxel(hit.Point + Vector3.one * radius);
            Reach = new VoxelReach(new VoxelBox(min, max), false);
            HasReach = true;
            SphereStrike.FindTargets(world, hit.Point, radius, targets);
            DropLocked();
        }

        // The hand (GL106, GL154) and tools like the hand axe (GL155) take only the sample under the dot.
        private bool TakesAimedSample(ToolDefinition tool)
        {
            return tool == hand ? collecting.HandTakesAimedVoxel : tool.AimedOnly || offKindHit;
        }

        // True when the ground under the dot isn't what the tool is made for (GL242): a shovel on stone, a pick on dirt.
        // Like a voxel hit (GL39), it then works only the sample under the dot, at ToolOffAmount, never the whole sphere.
        private bool IsOffKind(ToolDefinition tool, WorldHit hit)
        {
            if (tool == hand || tool.WideOn == ReachOn.Anything)
            {
                return false;
            }
            VoxelMaterial ground = ToolStrike.AimedMaterial(
                worldView.World, ToolStrike.AimedVoxel(worldView.World, hit), worldView.Config.IsoLevel, worldView.Config.Materials);
            return ground != null && !tool.ReachesWideOn(ground);
        }

        // Once the last use's cooldown is over (GL270), on a press or while held.
        private bool ShouldHit(ToolDefinition tool)
        {
            if (useAction == null || targets.Count == 0)
            {
                return false;
            }
            InputAction action = useAction.action;
            if (action.IsPressed() && Time.time >= nextHitTime)
            {
                nextHitTime = Time.time + CooldownFor(tool);
                return true;
            }
            return false;
        }

        /// <summary>
        /// Seconds between uses of a tool now (GL270): a second, bare hands a quarter quicker, and everything a quarter
        /// quicker again at dawn.
        /// </summary>
        public float CooldownFor(ToolDefinition tool)
        {
            return ToolCooldown.SecondsFor(tool == hand, Hour, consumables != null ? consumables.CooldownShare : 1f);
        }

        /// <summary>True at dawn, when tools are quicker (the early bird's bonus, GL270).</summary>
        public bool EarlyBird => ToolCooldown.IsDawn(Hour);

        /// <summary>Hour the early bird's bonus ends.</summary>
        public float EarlyBirdEnds => ToolCooldown.DawnTo;

        /// <summary>Asked before every swing (GL555): a hint while digging is not allowed (the tutorial's work hours), or null.</summary>
        public System.Func<string> Lockout { get; set; }

        private string lockHint;
        private float lockHintUntil;

        /// <summary>How far through the wait after the last use, 0 just used to 1 ready.</summary>
        public float Readiness
        {
            get
            {
                float wait = CooldownFor(Current);
                return wait <= 0f ? 1f : Mathf.Clamp01(1f - (nextHitTime - Time.time) / wait);
            }
        }

        // The hour of the day on the world's clock; noon without one.
        private float Hour
        {
            get
            {
                if (dayNight == null && worldView != null)
                {
                    dayNight = worldView.GetComponent<DayNightCycle>();
                }
                // GL851: the clock's hour, not the sky's: a frozen sky (Graphics settings) must not stop the early bird's bonus.
                return dayNight != null ? dayNight.ClockHour : 12f;
            }
        }

        private void Hit(ToolDefinition tool)
        {
            collected.Clear();
            minedFrom.Clear();
            // What the hit is aimed at, before it changes anything: what it gathers goes to that stack (GL120).
            aimedTarget = AimedMaterial(worldView.World, worldView.Config.Materials);
            HitMaterial = aimedTarget;
            toolTips.Used(tool, aimedTarget, tool == hand);
            if (tool.Chisels)
            {
                // A chisel carves the aimed voxel out (GL87, GL92); the Flat Rock may form (GL88).
                ChiselResult chiselled = ChiselStrike.Hit(
                    worldView.World, Reach, worldView.Config.Materials, collected, worldView.Config.IsoLevel, minedFrom,
                    CanWork);
                Chiselled?.Invoke(Reach, chiselled);
                Struck?.Invoke(new StrikeResult(targets.Count, chiselled.Carved, chiselled.Carved));
            }
            else if (collecting.UsesSphere)
            {
                HitArea(tool);
            }
            else
            {
                StrikeResult result = ToolStrike.Hit(
                    worldView.World, targets, tool, worldView.Config.Materials, Damage, collected, worldView.Config.IsoLevel, minedFrom, breakInStages);
                Struck?.Invoke(result);
            }
            WearTool(tool);
            for (int i = 0; i < collected.Count; i++)
            {
                Composition contents = ContentsOf(minedFrom[i]);
                RaiseMined(minedFrom[i].Material, minedFrom[i].Sample, contents);
                if (collecting.SortByTarget)
                {
                    gathering.Add(aimedTarget ?? minedFrom[i].Material, minedFrom[i].Material, 1f, contents);
                    continue;
                }
                var stack = new ItemStack(collected[i], 1, contents);
                // Ore the player can't tell yet comes out as "? ore" (GL54).
                Collected?.Invoke(knowledge != null ? knowledge.Disguise(stack, minedFrom[i].Material) : stack);
            }
            HandOverGathered();
            if (aimedTarget != null && aimedTarget.Kind == MaterialKind.Plant && HasReach)
            {
                Chopped?.Invoke(Reach.Box);
            }
        }

        // A sample mined (whole, or a whole one's worth taken gradually): experience and the journal.
        private void RaiseMined(VoxelMaterial material, Vector3Int sample, Composition contents)
        {
            Mined?.Invoke(material);
            Unearthed?.Invoke(material, worldView.transform.TransformPoint(worldView.World.Grid.SampleToWorld(sample)), contents);
        }

        // What a hit gathered toward a target goes to the player as a stack of that material, part of an item
        // included (GL169), with the mix it gathered as its contents and its share of the target as its quality
        // (GL118, GL120).
        private void HandOverGathered()
        {
            gathered.Clear();
            gathering.TakeAll(worldView.Config.Materials, gathered);
            foreach (GatheredStack made in gathered)
            {
                var stack = new ItemStack(made.Item, made.Count, made.Contents, 0, made.Quality, made.Part);
                Collected?.Invoke(knowledge != null ? knowledge.Disguise(stack, made.Target) : stack);
            }
        }

        // A gradual hit's share of one sample (GL120): to the aimed-at stack, and a whole sample's worth of a
        // material counts as mined (experience, journal) as it builds up.
        private void Gather(Vector3Int sample, VoxelMaterial material, float amount)
        {
            if (material == null)
            {
                return;
            }
            if (measuring)
            {
                pendingGathers.Add(new PendingGather(sample, material, amount));
                return;
            }
            Composition contents = ContentsOf(new MinedSample(sample, material));
            gathering.Add(aimedTarget ?? material, material, amount, contents);
            minedOwed.TryGetValue(material, out float total);
            total += amount;
            while (total >= 1f - 1e-4f)
            {
                total -= 1f;
                RaiseMined(material, sample, contents);
            }
            minedOwed[material] = total;
        }

        // A gradual hit gathers what the mesh in the world lost (GL288), not how far it lowered each sample: deep inside a
        // trunk a sample can fall a long way while the surface hardly moves. The samples' takes are held, the solid
        // round them measured before and after by the tetrahedra (RegionVolume), and each take scaled so they add up to
        // the volume that went, keeping the mix. What a hit lowers without moving the surface comes away later.
        private void BeginMeasuring(World world, float iso)
        {
            measuredSamples.Clear();
            measuredSamples.AddRange(targets);
            measuredSamples.AddRange(aimedCorners);
            solidBefore = regionVolume.SolidAround(world, measuredSamples, iso);
            pendingGathers.Clear();
            measuring = true;
        }

        private void HandOverMeasured(World world, float iso)
        {
            measuring = false;
            float removed = Mathf.Max(0f, solidBefore - regionVolume.SolidAround(world, measuredSamples, iso));
            float lowered = 0f;
            foreach (PendingGather take in pendingGathers)
            {
                lowered += take.Amount;
            }
            float scale = lowered > 1e-6f ? removed / lowered : 0f;
            foreach (PendingGather take in pendingGathers)
            {
                Gather(take.Sample, take.Material, take.Amount * scale);
            }
            pendingGathers.Clear();
        }

        private readonly struct PendingGather
        {
            public readonly Vector3Int Sample;
            public readonly VoxelMaterial Material;
            public readonly float Amount;

            public PendingGather(Vector3Int sample, VoxelMaterial material, float amount)
            {
                Sample = sample;
                Material = material;
                Amount = amount;
            }
        }

        // A hit in the sphere modes (GL96, GL106, GL107, GL109, GL112). The bare hand picks up a loose stone
        // under the dot whole if there is one; otherwise the samples reached give up the hit's amount
        // (gradual) or come away whole. A tool takes the full amount from the kind of ground it's made for,
        // little from the rest, and less again from materials other than the one under the dot. Any sliver
        // left hanging comes away too.
        private void HitArea(ToolDefinition tool)
        {
            World world = worldView.World;
            MaterialRegistry materials = worldView.Config.Materials;
            float iso = worldView.Config.IsoLevel;
            bool hand = tool == this.hand;
            if (hand && collecting.HandTakesAimedVoxel)
            {
                int picked = HandPickup.TakeStone(world, aimedCorners, ImpactCentre, materials, collected, iso, minedFrom);
                if (picked > 0)
                {
                    ToolStrike.ClearSliversAround(world, targets, materials, Damage, collected, iso, minedFrom, material => CanTake(tool, material));
                    Struck?.Invoke(new StrikeResult(targets.Count, picked, picked));
                    return;
                }
            }
            int done;
            if (collecting.Mode == CollectMode.SphereGradual)
            {
                VoxelMaterial aimed = AimedMaterial(world, materials);
                if (AmountFor(tool, hand, aimed, aimed) <= 0f)
                {
                    // The hit can't take what it's aimed at (hands on rock, a hand axe on maple): what it does take goes
                    // to its own stacks, and the player is told why (GL152).
                    aimedTarget = null;
                    TellWhyNot(tool, aimed);
                }
                if (collecting.SortByTarget)
                {
                    BeginMeasuring(world, iso);
                }
                done = collecting.SortByTarget
                    ? SphereStrike.LowerInto(world, targets, material => AmountFor(tool, hand, material, aimed), materials, Gather)
                    : SphereStrike.Lower(world, targets, material => AmountFor(tool, hand, material, aimed), materials, owed, collected, minedFrom);
                if (collecting.SortByTarget && TakesAimedSample(tool) && done > 0)
                {
                    MixInFromVoxel(tool, hand, aimed, materials);
                }
                if (collecting.SortByTarget)
                {
                    HandOverMeasured(world, iso);
                }
            }
            else
            {
                // Nothing the tool can't work comes away (GL145, GL152).
                if (aimedTarget != null && !CanTake(tool, aimedTarget))
                {
                    TellWhyNot(tool, aimedTarget);
                    aimedTarget = null;
                }
                targets.RemoveAll(sample => world.GetMaterial(sample) is byte id && materials != null && !CanTake(tool, materials.Get(id)));
                done = SphereStrike.Take(world, targets, materials, collected, iso, minedFrom);
            }
            ToolStrike.ClearSliversAround(world, targets, materials, Damage, collected, iso, minedFrom, material => CanTake(tool, material));
            Struck?.Invoke(new StrikeResult(targets.Count, done, collected.Count));
        }

        // A hand or hand axe hit takes the one sample under the dot (GL154, GL155), so on its own it never mixes. The
        // voxel's other ground corners of another material the tool can take give up, between them, up to
        // AimedMixFactor of what the hit took, by how many of the voxel's other ground corners they are (GL172):
        // dirt dug next to grass comes up with grass in it, wood by leaves with leaves.
        private void MixInFromVoxel(ToolDefinition tool, bool hand, VoxelMaterial aimed, MaterialRegistry materials)
        {
            if (collecting.AimedMixFactor <= 0f || aimed == null || targets.Count == 0)
            {
                return;
            }
            World world = worldView.World;
            Vector3Int aimedSample = targets[0];
            mixTargets.Clear();
            int others = 0;
            foreach (Vector3Int corner in aimedCorners)
            {
                if (corner == aimedSample || !((world.GetDensity(corner) ?? 0f) > 0f))
                {
                    continue;
                }
                others++;
                byte? id = world.GetMaterial(corner);
                VoxelMaterial material = id.HasValue && materials != null ? materials.Get(id.Value) : null;
                if (material != null && material != aimed && CanTake(tool, material))
                {
                    mixTargets.Add(corner);
                }
            }
            if (mixTargets.Count == 0)
            {
                return;
            }
            // Each mixed-in corner gives the same: the share split over all the voxel's other ground corners.
            float each = AmountFor(tool, hand, aimed, aimed) * collecting.AimedMixFactor / others;
            SphereStrike.LowerInto(world, mixTargets, material => each, materials, Gather);
        }

        // True when the tool can work the material (GL145, GL152): its tier is enough and the player has any level it
        // takes. Bare hands also lift loose stone from a pile (GL133).
        private bool CanTake(ToolDefinition tool, VoxelMaterial material)
        {
            if (material == null)
            {
                return true;
            }
            if (!tool.CanWork(material) && !(tool == hand && material.PickedFromPiles))
            {
                return false;
            }
            return material.RequiredSkill == SkillType.None || skills == null || skills.Skills.Has(material.RequiredSkill, material.RequiredLevel);
        }

        // Says why a hit took nothing of what it was aimed at (GL152): the tool, or the level, isn't enough.
        private void TellWhyNot(ToolDefinition tool, VoxelMaterial material)
        {
            if (material == null)
            {
                return;
            }
            string reason = !tool.CanWork(material)
                ? (tool == hand
                    ? $"Bare hands can't take {material.DisplayName.ToLowerInvariant()}: bash a stone on a boulder for a hand axe"
                    : $"{material.DisplayName} needs a better tool")
                : $"{material.DisplayName} needs {material.RequiredSkill} {material.RequiredLevel}";
            Blocked?.Invoke(reason);
        }

        // How much a gradual hit takes from a sample of a material (GL107).
        private float AmountFor(ToolDefinition tool, bool hand, VoxelMaterial material, VoxelMaterial aimed)
        {
            if (!CanTake(tool, material))
            {
                // Beyond the tool or the player (GL145, GL152); hands lift loose stones whole instead (GL109).
                return 0f;
            }
            if (hand)
            {
                return collecting.HandAmount;
            }
            bool madeFor = tool.ReachesWideOn(material);
            float amount = (madeFor ? collecting.ToolAmount : collecting.ToolOffAmount) * tool.Efficiency;
            if (madeFor && material != null && material.IsSoft)
            {
                // Soft stuff of its kind (GL193): a hatchet takes little of the leaves round the wood.
                amount *= tool.SoftFactor;
            }
            return material == aimed ? amount : amount * collecting.OtherMaterialFactor;
        }

        // The material of the target nearest where the hit lands: what's under the dot.
        private VoxelMaterial AimedMaterial(World world, MaterialRegistry materials)
        {
            float voxel = world.Grid.VoxelSize;
            float nearest = float.MaxValue;
            VoxelMaterial aimed = null;
            foreach (Vector3Int sample in targets)
            {
                float distance = ((Vector3)sample * voxel - ImpactCentre).sqrMagnitude;
                byte? id = world.GetMaterial(sample);
                if (distance < nearest && id.HasValue && materials != null)
                {
                    nearest = distance;
                    aimed = materials.Get(id.Value);
                }
            }
            return aimed;
        }

        // Each swing wears the held tool (GL37); the hand never breaks.
        private void WearTool(ToolDefinition tool)
        {
            if (hotbar == null || tool.MaxHits <= 0 || hotbar.ToolStack.Item != tool)
            {
                return;
            }
            if (hotbar.WearSelected(tool.MaxHits))
            {
                ReportBroken(tool);
            }
        }

        /// <summary>Says for a few seconds that a tool broke (a bow worn out by its shots too, GL916).</summary>
        public void ReportBroken(ToolDefinition tool)
        {
            brokenName = tool.DisplayName;
            brokenUntil = Time.time + 3f;
        }

        // What a mined sample is made of: ore from the node it came from (GL32), else nothing.
        private Composition ContentsOf(MinedSample mined)
        {
            OreField ores = worldView.Ores;
            if (ores == null || mined.Material == null)
            {
                return null;
            }
            return ores.ContentsAt(mined.Material, worldView.World.Grid.SampleToWorld(mined.Sample));
        }

        int IGuiDrawer.GuiDepth => 0;

        void IGuiDrawer.DrawGui()
        {
            GameUi.Apply();
            if (Time.time < brokenUntil)
            {
                GUI.Label(new Rect(UiScale.Width * 0.5f - 150f, UiScale.Height * 0.5f + 48f, 300f, 28f), $"Your {brokenName.ToLowerInvariant()} broke!");
            }
            if (Time.time < lockHintUntil && lockHint != null)
            {
                GUI.Label(new Rect(UiScale.Width * 0.5f - 250f, UiScale.Height * 0.5f + 48f, 500f, 28f), lockHint);
            }
            ToolDefinition tool = Current;
            if (tool == null || !player.enabled || player.IsCursorFree)
            {
                return;
            }
            var centre = new Vector2(UiScale.Width * 0.5f, UiScale.Height * 0.5f);
            string wear = tool.MaxHits > 0 && hotbar != null && hotbar.ToolStack.Item == tool
                ? $" ({hotbar.ToolStack.MaxHits - hotbar.ToolStack.Wear}/{hotbar.ToolStack.MaxHits})"
                : "";
            GUI.Label(new Rect(centre.x + 12f, centre.y + 12f, 220f, 28f), tool.DisplayName + wear);
        }
    }
}
