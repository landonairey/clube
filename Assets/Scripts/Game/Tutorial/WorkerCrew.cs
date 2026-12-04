using System.Collections.Generic;
using Clube.Core;
using UnityEngine;

namespace Clube.Game
{
    /// <summary>
    /// Other Mining Corp hands at the tutorial's open pit (GL531, GL548, GL549, GL551, GL552, GL556, GL900). Each owns a
    /// sixth of the pit (<see cref="TutorialTerrain.Pit"/>, or the quarry's on the bounded map, GL989) (a wedge from its middle out past the rim) and works it like the player
    /// does: it walks down the terraces to a spot beside the next piece of its wedge, turns to it and swings the company
    /// pick, each landing a real strike (<see cref="SphereStrike"/> targets through <see cref="ToolStrike.Hit"/> with the same
    /// sounds and debris as the player's hit), then moves on. Pieces come top first, rim before floor
    /// (<see cref="TerracedPit.StrikePoints"/>); a wedge dug to its level goes on to the next, with no limit, so the pit is
    /// driven ever deeper. They dig only in
    /// work hours; at <see cref="CompanyWork.QuotaHour"/> they walk to the crew lead, hand in, and go to their bunks in the
    /// warehouse's dorm hall, and wake in the morning to walk back. Everything is map space (under the map transform).
    /// </summary>
    public class WorkerCrew : MonoBehaviour
    {
        // Approach: the walk from the yard to the post by way of the lane in front of the face (GL580).
        private enum Phase { ToSpot, Work, ToLead, HandIn, ToBed, Sleep, ToWork, Approach }

        private const float WakeHour = CompanyWork.WorkStartHour - 1f;
        private const float WalkSpeed = 1.8f;
        // Metres the workers keep from the player as they walk (GL740).
        private const float PlayerClearance = 1.1f;
        // GL900: the strike's ball (kept wholly inside the pit's finished shape), the grid of pieces, how far from a piece a
        // worker stands, how far a post may move before the worker walks there, and pieces looked at a frame for one still there.
        private const float StrikeRadius = 0.45f;
        private const float PieceSpacing = 0.8f;
        private const float StandOff = 1.1f;
        private const float WalkOver = 0.6f;
        private const int SkipChecksPerFrame = 40;
        private const int SwingsPerSpot = 9;
        private const float HandInSeconds = 2.5f;
        private const float TurnSpeed = 240f;
        private const float GroundCastUp = 0.6f;
        private const float GroundCastDown = 30f;
        private const float StepUpSpeed = 3f;
        private const float Gravity = 20f;
        private const float MaxFall = 25f;
        // GL586: a digger with no strike landing on rock for this long re-plans.
        private const float StallSeconds = 8f;

        private sealed class Worker
        {
            public int Index;
            public FigureRig Figure;
            public AudioSource Audio;
            public StrikeDamage Damage = new StrikeDamage();
            public Phase Phase;
            // GL900: the wedge (radians), the level it is being dug to, its pieces in order and the one being struck.
            public float FromAngle;
            public float ToAngle;
            public int Level;
            public readonly List<Vector3> Pieces = new List<Vector3>();
            public int PieceAt;
            public int Swings;
            public float LastBeat;
            public float Wait;
            public Vector3 Queue;
            public Vector3[] Route;
            public int RouteAt;
            public float Fall;
            public StallTimer Stall;
        }

        private Worker[] workers;
        private Transform map;
        // GL989: the pit the crew digs, in map space (the Tutorial map's, or the quarry's cut into the land).
        private TerracedPit pit;
        private WorldView world;
        private DayNightCycle dayNight;
        private float lookupAt;
        private PlayerToolUser tools;
        private ToolDefinition pick;
        private HitDebris debris;
        private PlayerToolSounds sounds;

        private readonly List<Vector3Int> targets = new List<Vector3Int>();
        private readonly List<ItemDefinition> collected = new List<ItemDefinition>();
        private readonly List<MinedSample> minedFrom = new List<MinedSample>();

        /// <summary>Total strikes the crew has landed that reached ground: for checking in tests and the Editor.</summary>
        public int Strikes { get; private set; }

        /// <summary>Deepest pit level any worker is digging its wedge to (each is a bench deeper): for checking.</summary>
        public int DeepestLevel
        {
            get
            {
                int deepest = 0;
                if (workers != null)
                {
                    foreach (Worker w in workers)
                    {
                        deepest = Mathf.Max(deepest, w.Level);
                    }
                }
                return deepest;
            }
        }

        /// <summary>Puts the workers at the foot of the north wall and starts their day.</summary>
        /// <param name="pit">The pit they dig, in map space (GL989).</param>
        /// <param name="startLevel">The level it is already dug to; each worker starts on the next.</param>
        /// <param name="tools">The player's tools, whose strike settings, sounds and debris the workers borrow; may be null.</param>
        /// <param name="pickDefinition">The company pick the workers swing; may be null (they then dig with nothing and are silent).</param>
        public static WorkerCrew Build(Transform map, Material material, WorldView world, TerracedPit pit, int startLevel, PlayerToolUser tools = null, ToolDefinition pickDefinition = null)
        {
            var crew = new GameObject("Mining crew");
            crew.transform.SetParent(map, false);
            var result = crew.AddComponent<WorkerCrew>();
            result.map = map;
            result.pit = pit;
            result.world = world;
            result.tools = tools;
            result.pick = pickDefinition;
            if (tools != null)
            {
                result.debris = tools.GetComponent<HitDebris>();
                result.sounds = tools.GetComponent<PlayerToolSounds>();
            }
            int count = CompanyWarehouse.WorkerBedCount;
            float wedge = Mathf.PI * 2f / count;
            result.workers = new Worker[count];
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("Worker " + (i + 1));
                go.transform.SetParent(crew.transform, false);
                var figure = go.AddComponent<FigureRig>();
                figure.Build(FigurePreset.Worker, material, 600 + i * 7);
                var audio = go.AddComponent<AudioSource>();
                audio.playOnAwake = false;
                audio.spatialBlend = 1f;
                audio.minDistance = 3f;
                audio.maxDistance = 45f;
                audio.rolloffMode = AudioRolloffMode.Linear;
                var w = new Worker
                {
                    Index = i,
                    Figure = figure,
                    Audio = audio,
                    FromAngle = i * wedge,
                    ToAngle = (i + 1) * wedge,
                    Level = startLevel + 1,
                    Queue = CompanyWarehouse.LeadSpot + new Vector3((i - (count - 1) * 0.5f) * 0.8f, 0f, 1.6f),
                };
                w.LastBeat = 0f;
                result.workers[i] = w;
                // GL577: the day starts in bed; they get up and walk to work on the usual schedule.
                w.Phase = Phase.Sleep;
                go.transform.localPosition = CompanyWarehouse.WorkerBedSpot(i) - Vector3.up * 0.55f;
                go.transform.localRotation = Quaternion.identity;
                figure.Pose = FigureAction.Lie;
                figure.LieAlong(true, map.TransformPoint(CompanyWarehouse.WorkerBedSpot(i)), map.TransformDirection(CompanyWarehouse.WorkerBedHeading(i)));
            }
            return result;
        }

        // GL900: just outside the pit's rim at the middle of the worker's wedge: the way in and out, down the terraces
        // (straight walks from the yard would cut across the pit's untouched ground).
        private Vector3 LaneOf(Worker w)
        {
            float angle = (w.FromAngle + w.ToAngle) * 0.5f;
            float r = Mathf.Min(pit.Rim(w.Level) + 1f, pit.MaxRim + 0.5f);
            return new Vector3(pit.Centre.x + Mathf.Cos(angle) * r, pit.Top, pit.Centre.y + Mathf.Sin(angle) * r);
        }

        private void StartApproach(Worker w)
        {
            SkipDug(w, int.MaxValue);
            StartRoute(w, LaneOf(w), PostOf(w));
            w.Phase = Phase.Approach;
        }

        // A point of the map space in the world's own space (its terrain data's): the same in the Tutorial scene, the quarry pit's offset on the bounded map (GL734).
        private Vector3 ToData(Vector3 mapPoint)
        {
            return world.transform.InverseTransformPoint(map.TransformPoint(mapPoint));
        }

        // GL900: the piece of its wedge the worker is on, working out the level's pieces when it starts one.
        private Vector3 PieceOf(Worker w)
        {
            if (w.Pieces.Count == 0)
            {
                pit.StrikePoints(w.Level, w.FromAngle, w.ToAngle, PieceSpacing, StrikeRadius, w.Pieces);
                w.PieceAt = 0;
            }
            return w.Pieces.Count > 0 ? w.Pieces[Mathf.Min(w.PieceAt, w.Pieces.Count - 1)] : LaneOf(w);
        }

        // Where a worker stands to strike its piece: a step towards the pit's middle (out from it at the middle), on the
        // ground of the level already dug; the ground cast puts the feet on what is really there.
        private Vector3 PostOf(Worker w)
        {
            Vector3 piece = PieceOf(w);
            var flat = new Vector2(piece.x, piece.z);
            Vector2 outward = flat - pit.Centre;
            float r = outward.magnitude;
            Vector2 dir = r > 1e-3f ? outward / r : Vector2.right;
            Vector2 stand = r > StandOff + 0.3f ? flat - dir * StandOff : flat + dir * StandOff;
            return new Vector3(stand.x, pit.GroundAt(stand, w.Level - 1), stand.y);
        }

        // True while the piece's ball still holds ground to strike.
        private bool PieceSolid(Vector3 piece)
        {
            if (world == null || world.World == null)
            {
                return true;
            }
            SphereStrike.FindTargets(world.World, ToData(piece), StrikeRadius, targets);
            return targets.Count > 0;
        }

        private void Update()
        {
            if (workers == null)
            {
                return;
            }
            if (dayNight == null && Time.time > lookupAt)
            {
                lookupAt = Time.time + 2f;
                dayNight = FindAnyObjectByType<DayNightCycle>();
            }
            float hour = dayNight != null ? dayNight.ClockHour : 12f;
            bool outAndAbout = hour >= WakeHour && hour < CompanyWork.QuotaHour;
            bool digging = CompanyWork.IsWorkHour(hour);
            float dt = Time.deltaTime;
            for (int i = 0; i < workers.Length; i++)
            {
                // GL586: one worker's exception must not stop the others (an exception in a loop like this skips every
                // later worker, every frame, for good): log it, and rebuild that worker's work state.
                try
                {
                    Tick(workers[i], outAndAbout, digging, dt);
                    Ground(workers[i], dt);
                }
                catch (System.Exception e)
                {
                    UnityEngine.Debug.LogException(e, this);
                    ResetWork(workers[i]);
                }
            }
        }

        // GL586: a worker's whole work state, rebuilt from nothing: used each morning and after an error. Keeps how deep the
        // worker has dug (that is the world's progress); everything about where it is and what it was doing starts over.
        private void ResetWork(Worker w)
        {
            w.Pieces.Clear();
            w.Swings = 0;
            w.Fall = 0f;
            w.Wait = 0f;
            w.Route = null;
            w.RouteAt = 0;
            w.Damage = new StrikeDamage();
            w.Stall.Reset();
            w.LastBeat = w.Figure.MineBeat;
            Vector3 p = w.Figure.transform.localPosition;
            if (float.IsNaN(p.x + p.y + p.z) || float.IsInfinity(p.x + p.y + p.z))
            {
                w.Figure.transform.localPosition = LaneOf(w);
            }
            if (w.Phase != Phase.Sleep)
            {
                StartApproach(w);
            }
        }

        // GL582: workers stand on the live terrain, whatever the player digs: a cast down against the chunk colliders every frame.
        // They drop (with gravity) when the ground under them is dug away, and step up onto rising ground. Where no collider is loaded
        // (far from the player) they keep their height. A NavMesh over voxels the player edits all day would be rebuilt around every dig
        // and the colliders only exist near the player, so this is the cheap, robust choice for now.
        private static readonly RaycastHit[] GroundHits = new RaycastHit[8];

        private void Ground(Worker w, float dt)
        {
            if (w.Phase == Phase.Sleep)
            {
                w.Fall = 0f;
                return;
            }
            Transform t = w.Figure.transform;
            Vector3 local = t.localPosition;
            Vector3 origin = map.TransformPoint(local + Vector3.up * GroundCastUp);
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, GroundHits, GroundCastUp + GroundCastDown, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            float groundY = 0f;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = GroundHits[i];
                if (hit.distance < best && hit.collider.GetComponent<ChunkCollider>() != null)
                {
                    best = hit.distance;
                    groundY = map.InverseTransformPoint(hit.point).y;
                }
            }
            if (best == float.MaxValue)
            {
                w.Fall = 0f;
                return;
            }
            if (groundY >= local.y)
            {
                local.y = Mathf.Min(groundY, local.y + StepUpSpeed * dt);
                w.Fall = 0f;
            }
            else
            {
                w.Fall = Mathf.Min(w.Fall + Gravity * dt, MaxFall);
                local.y = Mathf.Max(groundY, local.y - w.Fall * dt);
            }
            t.localPosition = local;
        }

        private void Tick(Worker w, bool upAndAbout, bool digging, float dt)
        {
            Transform t = w.Figure.transform;
            if (upAndAbout)
            {
                if (w.Phase == Phase.Sleep)
                {
                    w.Figure.LieAlong(false, Vector3.zero, Vector3.forward);
                    ResetWork(w);
                    StartRoute(w, CompanyWarehouse.WorkerBedSide(w.Index), CompanyWarehouse.DoorInside, CompanyWarehouse.DoorOutside);
                    w.Phase = Phase.ToWork;
                }
                else if (w.Phase == Phase.ToLead || w.Phase == Phase.HandIn || w.Phase == Phase.ToBed)
                {
                    StartApproach(w);
                }
            }
            else if (w.Phase == Phase.Work || w.Phase == Phase.ToSpot || w.Phase == Phase.ToWork || w.Phase == Phase.Approach)
            {
                // Out by the lane, not through the rock, then across the yard to the lead.
                StartRoute(w, LaneOf(w), w.Queue);
                w.Phase = Phase.ToLead;
            }

            switch (w.Phase)
            {
                case Phase.ToWork:
                    if (WalkRoute(w, t, dt))
                    {
                        StartApproach(w);
                    }
                    break;
                case Phase.Approach:
                    if (WalkRoute(w, t, dt))
                    {
                        w.Phase = Phase.Work;
                        w.Swings = 0;
                        w.LastBeat = w.Figure.MineBeat;
                        w.Stall.Reset();
                    }
                    break;
                case Phase.ToSpot:
                    if (WalkTo(w, t, PostOf(w), dt))
                    {
                        w.Phase = Phase.Work;
                        w.Swings = 0;
                        w.LastBeat = w.Figure.MineBeat;
                        w.Stall.Reset();
                    }
                    break;
                case Phase.Work:
                    Dig(w, t, digging, dt);
                    break;
                case Phase.ToLead:
                    if (WalkRoute(w, t, dt))
                    {
                        w.Phase = Phase.HandIn;
                        w.Wait = HandInSeconds;
                        w.Figure.Pose = FigureAction.Stand;
                        FaceTowards(t, CompanyWarehouse.LeadSpot);
                    }
                    break;
                case Phase.HandIn:
                    w.Wait -= dt;
                    if (w.Wait <= 0f)
                    {
                        StartRoute(w, CompanyWarehouse.DoorOutside, CompanyWarehouse.DoorInside, CompanyWarehouse.WorkerBedSide(w.Index),
                            CompanyWarehouse.WorkerBedSpot(w.Index) - Vector3.up * 0.55f);
                        w.Phase = Phase.ToBed;
                    }
                    break;
                case Phase.ToBed:
                    if (WalkRoute(w, t, dt))
                    {
                        w.Phase = Phase.Sleep;
                        t.localRotation = Quaternion.identity;
                        w.Figure.Pose = FigureAction.Lie;
                        w.Figure.LieAlong(true, map.TransformPoint(CompanyWarehouse.WorkerBedSpot(w.Index)), map.TransformDirection(CompanyWarehouse.WorkerBedHeading(w.Index)));
                    }
                    break;
            }
        }

        // At a spot: face the piece, swing; the pick lands once a beat, and once the piece is cleared (or after a few
        // landings), on to the next.
        private void Dig(Worker w, Transform t, bool digging, float dt)
        {
            if (!digging)
            {
                w.Figure.Pose = FigureAction.Stand;
                return;
            }
            w.Figure.Pose = FigureAction.Mine;
            if (w.Stall.Tick(dt, StallSeconds))
            {
                Replan(w);
                return;
            }
            Vector3 face = PieceOf(w) - t.localPosition;
            face.y = 0f;
            if (face.sqrMagnitude > 1e-4f)
            {
                t.localRotation = Quaternion.RotateTowards(t.localRotation, Quaternion.LookRotation(face), TurnSpeed * dt);
            }
            float beat = w.Figure.MineBeat;
            bool landed = (w.LastBeat < FigureRig.MineImpact && beat >= FigureRig.MineImpact);
            w.LastBeat = beat;
            if (!landed)
            {
                return;
            }
            bool cleared = !Strike(w);
            w.Swings++;
            if (cleared || w.Swings >= SwingsPerSpot)
            {
                NextSpot(w);
            }
        }

        // One swing's strike: the piece's ball, through the player's strike code. False when nothing was left there to strike.
        private bool Strike(Worker w)
        {
            if (world == null || world.World == null)
            {
                return false;
            }
            World data = world.World;
            Vector3 centre = PieceOf(w);
            // GL734: the map space may be the quarry pit's, away from the world's own origin.
            Vector3 inWorld = ToData(centre);
            SphereStrike.FindTargets(data, inWorld, StrikeRadius, targets);
            if (targets.Count == 0)
            {
                return false;
            }
            w.Stall.Reset();
            Strikes++;
            MaterialRegistry materials = world.Config.Materials;
            float iso = world.Config.IsoLevel;
            VoxelMaterial hit = ToolStrike.AimedMaterial(data, data.Grid.WorldToVoxel(inWorld), iso, materials);
            collected.Clear();
            minedFrom.Clear();
            StrikeResult result = pick != null
                ? ToolStrike.Hit(data, targets, pick, materials, w.Damage, collected, iso, minedFrom)
                : new StrikeResult(targets.Count, 0, 0);
            Vector3 at = map.TransformPoint(centre);
            if (sounds != null)
            {
                sounds.StrikeSound(pick, hit, result, w.Audio);
            }
            if (debris != null)
            {
                Vector3 back = w.Figure.transform.localPosition - centre;
                back.y = 0f;
                Vector3 outward = (map.TransformDirection(back.sqrMagnitude > 1e-4f ? back.normalized : Vector3.back) + Vector3.up * 0.3f).normalized;
                debris.StrikeAt(result, hit, materials, at, outward);
            }
            return true;
        }

        // On to the next piece still holding ground; the worker walks only when its post moves far enough to matter.
        private void NextSpot(Worker w)
        {
            Vector3 was = PostOf(w);
            w.PieceAt++;
            w.Swings = 0;
            SkipDug(w, SkipChecksPerFrame);
            Vector3 post = PostOf(w);
            if (new Vector2(post.x - was.x, post.z - was.z).magnitude > WalkOver)
            {
                w.Figure.Pose = FigureAction.Walk;
                w.Phase = Phase.ToSpot;
            }
        }

        // Passes over pieces already dug out (by the player, a neighbour or the start's carving), at most this many looks;
        // a wedge with none left goes on to its next level (once a call). Unloaded ground counts as still there, so a level
        // is never skipped through ground that simply isn't loaded.
        private void SkipDug(Worker w, int looks)
        {
            bool levelled = false;
            for (int i = 0; i < looks; i++)
            {
                PieceOf(w);
                if (w.PieceAt >= w.Pieces.Count)
                {
                    if (levelled)
                    {
                        return;
                    }
                    w.Level++;
                    w.Pieces.Clear();
                    levelled = true;
                    continue;
                }
                Vector3 piece = w.Pieces[w.PieceAt];
                if (world == null || world.World == null
                    || !world.World.TryGetOwner(world.World.Grid.WorldToNearestSample(ToData(piece)), out _, out _) || PieceSolid(piece))
                {
                    return;
                }
                w.PieceAt++;
            }
        }

        // GL586: eight seconds of digging with nothing struck (a piece out of reach after a drop, or ground the pick can't
        // break) -> leave that piece, and walk back in by the lane to the next. Never stays silently stuck.
        private void Replan(Worker w)
        {
            w.PieceAt++;
            w.Swings = 0;
            w.Fall = 0f;
            w.Figure.Pose = FigureAction.Walk;
            StartApproach(w);
        }


        private static void StartRoute(Worker w, params Vector3[] points)
        {
            w.Route = points;
            w.RouteAt = 0;
        }

        // Walks the route a leg at a time; true on arrival at its last point.
        private bool WalkRoute(Worker w, Transform t, float dt)
        {
            if (w.Route == null || w.RouteAt >= w.Route.Length)
            {
                return true;
            }
            if (WalkTo(w, t, w.Route[w.RouteAt], dt))
            {
                w.RouteAt++;
            }
            return w.RouteAt >= w.Route.Length;
        }

        private bool WalkTo(Worker w, Transform t, Vector3 target, float dt)
        {
            Vector3 at = t.localPosition;
            Vector3 flat = target - at;
            flat.y = 0f;
            float dist = flat.magnitude;
            w.Figure.Pose = FigureAction.Walk;
            // GL740: the workers go round the player; a point the player stands on counts as reached from beside them.
            Vector2 you = PlayerOnMap();
            var goal = new Vector2(target.x, target.z);
            bool taken = WalkAround.IsBlocked(goal, you, PlayerClearance);
            if (dist < 0.1f || (taken && dist < PlayerClearance * 2f))
            {
                if (!taken)
                {
                    t.localPosition = target;
                }
                return true;
            }
            Vector2 step = WalkAround.Step(new Vector2(at.x, at.z), goal, you, PlayerClearance, WalkSpeed * dt);
            Vector3 moved = new Vector3(step.x - at.x, 0f, step.y - at.z);
            t.localRotation = Quaternion.LookRotation(moved.sqrMagnitude > 1e-6f ? moved.normalized : flat / dist);
            t.localPosition = new Vector3(step.x, Mathf.Lerp(at.y, target.y, Mathf.Min(1f, WalkSpeed * dt / dist)), step.y);
            return false;
        }

        // Where the player stands in map space (x, z); far away when there is no player to go round.
        private Vector2 PlayerOnMap()
        {
            if (tools == null)
            {
                return new Vector2(1e6f, 1e6f);
            }
            Vector3 local = map.InverseTransformPoint(tools.transform.position);
            return new Vector2(local.x, local.z);
        }

        private static void FaceTowards(Transform t, Vector3 point)
        {
            Vector3 d = point - t.localPosition;
            d.y = 0f;
            if (d.sqrMagnitude > 0.0001f)
            {
                t.localRotation = Quaternion.LookRotation(d);
            }
        }
    }
}
