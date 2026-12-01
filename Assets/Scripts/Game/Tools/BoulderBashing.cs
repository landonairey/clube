using System;
using System.Collections.Generic;
using Clube.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Clube.Game
{
    /// <summary>
    /// Bashing what's in hand on a boulder (GL146, GL148): with a stone selected, Place (right click)
    /// aimed at a boulder or rock face knocks it into a hand axe, the first tool, for a little Crafting
    /// experience. From a Mining level on, holding Place with ore selected crushes it an item every 0.25 s (GL221): crushed ore
    /// holding half the stone it had (<see cref="Crushing"/>), and the crushed stone knocked off it. A
    /// boulder is stone too big to be a loose stone (<see cref="ToolStrike.IsSmallPiece"/>). Holding Place with
    /// any other mixed stack selected (clay with dirt and grass in it) uses the boulder as a worktop to pick the
    /// impurities out, an item's volume every 0.25 s (GL177, GL220, <see cref="Refining"/>); what
    /// comes out goes back as stacks of its own. While a bash is possible, Place does this instead of adding
    /// ground (<see cref="PlayerDigTool"/>).
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public class BoulderBashing : MonoBehaviour, IGuiDrawer
    {
        /// <summary>Raw ore and what crushing one item of it gives.</summary>
        [Serializable]
        public struct Crush
        {
            public ItemDefinition Raw;
            public ItemDefinition Crushed;
        }

        /// <summary>Something other than a stone knapped into a hand axe (GL877 bone, GL906 flint), and the axe's starting durability.</summary>
        [Serializable]
        public struct KnappedHandAxe
        {
            public ItemDefinition Raw;
            public ToolDefinition HandAxe;

            [Tooltip("The hand axe's starting durability, as a share: one for all, as the raw item has no grade (bone 0.7, between a poor and a good stone's).")]
            [Range(0.01f, 1f)]
            public float Durability;
        }

        [SerializeField]
        private WorldView worldView;

        [Tooltip("Bashes (right click).")]
        [SerializeField]
        private InputActionReference placeAction;

        [SerializeField]
        private Hotbar hotbar;

        [Tooltip("How far from the head a boulder can be bashed, in metres.")]
        [SerializeField, Min(0.5f)]
        private float reach = 3f;

        [Tooltip("What a boulder is made of: bashing works on these when the piece is too big to be loose.")]
        [SerializeField]
        private List<VoxelMaterial> boulderMaterials = new List<VoxelMaterial>();

        [Tooltip("The flat rock (GL454): crushing and refining work on it too, two batches a cycle.")]
        [SerializeField]
        private VoxelMaterial flatRock;

        [Tooltip("How many batches a cycle on the flat rock (GL454): the boulder does one.")]
        [SerializeField, Min(1)]
        private int flatRockBatches = 2;

        [Tooltip("The largest piece of boulder material that counts as a loose stone, not a boulder (GL149).")]
        [SerializeField, Range(1, 32)]
        private int loosePieceSize = 3;

        [Header("Hand axe (GL146)")]
        [Tooltip("What's knocked into a hand axe.")]
        [SerializeField]
        private ItemDefinition stone;

        [SerializeField]
        private ToolDefinition handAxe;

        [SerializeField, Min(0f)]
        private float handAxeExperience = 5f;

        [Tooltip("The hand axe's starting durability by the stone's grade (GL794), in order: Poor, Medium, Good, High Grade, Pure.")]
        [SerializeField]
        private float[] handAxeDurabilityByGrade = (float[])ToolDurability.DefaultByGrade.Clone();

        [Header("Other hand axes (GL877, GL906)")]
        [Tooltip("Other things knapped into a hand axe as a stone is: a bone (GL877), flint (GL906). They have no grade, so each row gives one durability.")]
        [SerializeField]
        private List<KnappedHandAxe> otherHandAxes = new List<KnappedHandAxe>();

        [Header("Crushing ore (GL148)")]
        [SerializeField]
        private List<Crush> crushes = new List<Crush>();

        [Tooltip("The crushed stone knocked off the ore, as a part item.")]
        [SerializeField]
        private ItemDefinition crushedStone;

        [SerializeField]
        private SkillType crushSkill = SkillType.Mining;

        [SerializeField, Range(0, SkillSet.MaxLevel)]
        private int crushLevel = 2;

        [SerializeField, Min(0f)]
        private float crushExperience = 0.1f;

        [Header("Refining (GL177) and crushing (GL221)")]
        [Tooltip("Seconds to refine or crush one item's volume (GL220, GL221): a refining pass picks out that much, a crush takes one item of ore. Holding Place keeps going.")]
        [SerializeField, Min(0.05f)]
        private float secondsPerVolume = 0.25f;

        [Tooltip("Seconds to crush one item of ore (GL898): long enough to see the held ore strike, vanish and reload.")]
        [SerializeField, Min(0.05f)]
        private float crushSeconds = 0.6f;

        [Tooltip("Items' worth of impurities each pass picks out (GL190), all of them once only a trace is left.")]
        [SerializeField, Min(0.05f)]
        private float refineVolume = 1f;

        [Tooltip("Prospecting experience every refining pass gives (GL697): dirt, clay, crushed ore, anything picked over.")]
        [SerializeField, Min(0f)]
        private float refineProspectingExperience = 0.1f;

        private PlayerController player;
        private PlayerInventory inventory;
        private PlayerSkills skills;
        private readonly List<Content> pickedOut = new List<Content>();
        private float refineProgress;
        private bool refining;
        private bool crushingHeld;
        private float panelProgress;

        /// <summary>True while Place is held on a boulder with ore selected (GL898): the held ore's strike follows <see cref="CrushPhase"/>.</summary>
        public bool IsCrushing => refining && crushingHeld;

        /// <summary>How far the current crush is, 0 to 1; the ore is crushed at 1 and the next cycle starts at 0 (GL898).</summary>
        public float CrushPhase => IsCrushing ? Mathf.Clamp01(refineProgress / crushSeconds) : 0f;

        /// <summary>Raised with what a bash did, or why it couldn't ("Made a hand axe", "Crushing ore needs Mining 2").</summary>
        public event Action<string> Message;

        /// <summary>A stone was knapped into a hand axe (GL381), for its sound.</summary>
        public event Action HandAxeMade;

        /// <summary>Raised on each crush of ore (GL459), with where on the boulder and what was crushed: for the sound, the swing and the fragments.</summary>
        public event Action<Vector3, VoxelMaterial> OreCrushed;

        /// <summary>The skill and level that let the player crush ore on a boulder (GL148), for the skills notebook (GL827).</summary>
        public (SkillType Skill, int Level) CrushRequirement => (crushSkill, crushLevel);

        /// <summary>Whether the player's skill lets them crush ore (GL148).</summary>
        public bool HasCrushSkill => skills == null || skills.Skills.Has(crushSkill, crushLevel);

        /// <summary>What to tell a player without the skill to crush.</summary>
        public string CrushSkillNeeded => $"Crushing ore needs {crushSkill} {crushLevel}";

        /// <summary>What a stone is knapped into, then every other hand axe row (GL146, GL877, GL906). The stone's row has no durability of its own: its grade gives it (<see cref="HandAxeDurabilityByGrade"/>).</summary>
        public IEnumerable<KnappedHandAxe> HandAxes
        {
            get
            {
                if (stone != null && handAxe != null)
                {
                    yield return new KnappedHandAxe { Raw = stone, HandAxe = handAxe };
                }
                foreach (KnappedHandAxe row in otherHandAxes)
                {
                    if (row.Raw != null && row.HandAxe != null)
                    {
                        yield return row;
                    }
                }
            }
        }

        /// <summary>Crafting experience each knapped hand axe gives.</summary>
        public float HandAxeExperience => handAxeExperience;

        /// <summary>A stone hand axe's starting durability by the stone's grade, Poor first (GL794).</summary>
        public IReadOnlyList<float> HandAxeDurabilityByGrade => handAxeDurabilityByGrade;

        /// <summary>What can be crushed and into what (GL148).</summary>
        public IReadOnlyList<Crush> Crushes => crushes;

        /// <summary>The item crushing knocks off the ore.</summary>
        public ItemDefinition CrushedStone => crushedStone;

        /// <summary>Prospecting experience each crushed item gives (GL388).</summary>
        public float CrushExperience => crushExperience;

        /// <summary>Seconds of holding it takes to crush one item (GL898).</summary>
        public float CrushSeconds => crushSeconds;

        /// <summary>A pass of picking over a stack while refining (GL493).</summary>
        public event Action RefinePassed;

        /// <summary>While true a stone is not knocked into a hand axe (the tutorial, GL581: it could not be sold).</summary>
        public bool HandAxeDisabled { get; set; }

        /// <summary>True when Place would bash this frame: a stone or crushable ore in hand, aimed at a boulder within reach.</summary>
        public bool CanBash => (HoldsSomethingToBash(out _, out _) || HoldsSomethingToRefine(out _)) && AimsAtBoulder();

        private bool knapOnRelease;

        /// <summary>The world boulders are found in.</summary>
        public WorldView World => worldView;

        private BoulderWorksites worksites;
        private WorksiteClaimer claimer;

        private void Awake()
        {
            player = GetComponent<PlayerController>();
            inventory = GetComponent<PlayerInventory>();
            skills = GetComponent<PlayerSkills>();
            // Claiming and the boulder's screen (prototype, items 8 and 9) come with bashing, so every scene's player has them.
            // (TryGetComponent: in the Editor GetComponent hands back a fake null that ?? takes for a component.)
            if (!TryGetComponent(out worksites))
            {
                worksites = gameObject.AddComponent<BoulderWorksites>();
            }
            if (!TryGetComponent(out claimer))
            {
                claimer = gameObject.AddComponent<WorksiteClaimer>();
            }
            claimer.Init(placeAction);
            if (!TryGetComponent(out BoulderPanel _))
            {
                gameObject.AddComponent<BoulderPanel>();
            }
        }

        private void OnEnable()
        {
            GuiHost.Add(this);
            placeAction?.action.Enable();
        }

        private void Update()
        {
            if (!player.enabled || player.IsCursorFree || worldView == null || !worldView.IsReady || placeAction == null)
            {
                refining = false;
                refineProgress = 0f;
                return;
            }
            // The right click that claims a stump or boulder does nothing else, even while still held (prototype, item 8; GL943).
            if (claimer.CanClaim || claimer.ClaimedThisPress)
            {
                refining = false;
                refineProgress = 0f;
                knapOnRelease = false;
                return;
            }
            bool pressed = placeAction.action.WasPressedThisFrame();
            if (pressed && HoldsSomethingToBash(out _, out Crush crush) && AimsAtBoulder())
            {
                // A stone becomes a hand axe at once; ore is crushed while Place is held (GL221).
                if (crush.Raw == null)
                {
                    Bash();
                    return;
                }
                if (!HasCrushSkill)
                {
                    Message?.Invoke(CrushSkillNeeded);
                    return;
                }
            }
            // A mixed stone: a tap that ends before the first refine pass makes the hand axe (GL767).
            if (pressed && AimsAtBoulder() && HoldsMixedStone(out _))
            {
                knapOnRelease = true;
            }
            if (knapOnRelease && placeAction.action.WasReleasedThisFrame())
            {
                knapOnRelease = false;
                if (AimsAtBoulder() && HoldsMixedStone(out int stoneSlot))
                {
                    KnapStone(stoneSlot);
                }
                return;
            }
            UpdateHold();
        }

        // Holding Place on a boulder works the selected stack an item's volume at a time (GL220, GL221): ore is crushed,
        // a mixed stack picked over (GL177).
        private void UpdateHold()
        {
            int slot = -1;
            bool crushing = placeAction.action.IsPressed() && HoldsSomethingToBash(out slot, out Crush crush) && crush.Raw != null
                && HasCrushSkill;
            refining = crushing || (placeAction.action.IsPressed() && HoldsSomethingToRefine(out slot));
            crushingHeld = crushing;
            if (!refining || !AimsAtBoulder())
            {
                refining = false;
                refineProgress = 0f;
                return;
            }
            refineProgress += Time.deltaTime;
            if (refineProgress >= (crushing ? crushSeconds : secondsPerVolume))
            {
                knapOnRelease = false;
                refineProgress = 0f;
                // The flat rock works twice the batch of a boulder (GL454).
                int batches = AimsAtFlatRock() ? flatRockBatches : 1;
                for (int batch = 0; batch < batches; batch++)
                {
                    if (crushing ? !Bash() : !RefinePass(slot))
                    {
                        break;
                    }
                }
            }
        }

        // The player's Prospecting level: below ExactLevel qualities read as grade words (GL562).
        private int ProspectingLevel => skills != null ? skills.Skills.Level(SkillType.Prospecting) : 0;

        // One pass, false when there was nothing to refine or nothing is left: the stack keeps its slot, smaller and purer; what came out goes back as stacks of its own materials.
        private bool RefinePass(int slot) => RefinePass(inventory.Inventory, slot, null);

        // The same on a slot of any inventory (the boulder screen's input slot, backlog 2026-11-24b item 7): what comes out goes
        // into <paramref name="outputs"/>, a stack of its own per material, or to the player's items without them.
        private bool RefinePass(Inventory items, int slot, Inventory outputs)
        {
            MaterialRegistry materials = worldView.Config.Materials;
            ItemStack held = items[slot];
            if (held.IsEmpty || !Refining.CanRefine(held, materials))
            {
                return false;
            }
            pickedOut.Clear();
            RefinePassed?.Invoke();
            ItemStack refined = Refining.Pass(held, materials, refineVolume, pickedOut, UnityEngine.Random.value, UnityEngine.Random.value, out bool failed);
            // Only a pass that picks something out trains Prospecting, and nothing else (batch 2, item 3).
            bool prospecting = held.Item.PurityAs != null;
            if (!failed && pickedOut.Count > 0)
            {
                skills?.Skills.Award(SkillType.Prospecting, refineProspectingExperience);
            }
            if (failed)
            {
                // The purer the stack, the more passes find nothing to pick out (GL386).
                Message?.Invoke($"Found nothing to pick out of the {held.Item.DisplayName.ToLowerInvariant()} ({ProspectReading.QualityAt(held.Quality, ProspectingLevel)})");
                return true;
            }
            items.Replace(slot, refined);
            foreach (Content picked in pickedOut)
            {
                // The stone in crushed ore comes out as Crushed stone (GL881).
                VoxelMaterial pickedAs = Refining.PickedAs(picked.Material, prospecting, materials);
                ItemDefinition drop = pickedAs != null ? pickedAs.FinalDrop : null;
                if (drop == null)
                {
                    continue;
                }
                // Ore picked out of crushed ore is crushed already (GL440): silver out of crushed chalcopyrite is crushed silver ore.
                if (prospecting)
                {
                    drop = CrushedFormOf(drop);
                }
                int whole = (int)(picked.Fraction + 1e-4f);
                Composition contents = Composition.From(new Content(pickedAs, 1f));
                float part = Mathf.Max(0f, picked.Fraction - whole);
                if (outputs != null && outputs.Add(drop, whole, contents, 0, 1f, part) == 0)
                {
                    continue;
                }
                inventory.GiveOrDrop(drop, whole, contents, 0, 1f, part);
                inventory.Notify(drop, picked.Fraction);
            }
            Message?.Invoke(refined.IsEmpty
                ? $"Nothing of the {held.Item.DisplayName.ToLowerInvariant()} was left"
                : $"Picked over the {held.Item.DisplayName.ToLowerInvariant()}: {ProspectReading.QualityAt(refined.Quality, ProspectingLevel)} now");
            return !refined.IsEmpty;
        }

        // The crushed item for a raw ore, from the crush table; the item itself when it has none (stone).
        private ItemDefinition CrushedFormOf(ItemDefinition raw)
        {
            foreach (Crush entry in crushes)
            {
                if (entry.Raw == raw && entry.Crushed != null)
                {
                    return entry.Crushed;
                }
            }
            return raw;
        }

        // A mixed stack in the worked hand that isn't bashed instead: gathered clay, dirt, wood with what came with it.
        private bool HoldsSomethingToRefine(out int slot)
        {
            slot = WorkSlot();
            return IsRefinable(slot);
        }

        // A mixed stack in this slot that isn't bashed instead.
        private bool IsRefinable(int slot)
        {
            if (slot < 0 || inventory == null || inventory.Inventory == null || worldView == null || !worldView.IsReady)
            {
                return false;
            }
            return !IsBashable(slot, out _) && Refining.CanRefine(inventory.Inventory[slot], worldView.Config.Materials);
        }

        // The slot a boulder works (GL908): the right hand's active slot, or the left hand's when the right holds nothing to
        // bash or refine and the left does (two-handed inventories, GL907). A material equipped in either hand is refined.
        private int WorkSlot()
        {
            if (hotbar == null)
            {
                return -1;
            }
            int right = hotbar.SelectedSlot;
            int left = hotbar.LeftSlot;
            if (left < 0 || left == right || IsWorkable(right) || !IsWorkable(left))
            {
                return right;
            }
            return left;
        }

        private bool IsWorkable(int slot)
        {
            return IsBashable(slot, out _) || IsRefinable(slot);
        }

        private void OnDisable()
        {
            GuiHost.Remove(this);
        }

        int IGuiDrawer.GuiDepth => 0;

        void IGuiDrawer.DrawGui()
        {
            GameUi.Apply();
            int worked = WorkSlot();
            if (!refining || inventory == null || worked < 0)
            {
                return;
            }
            ItemStack stack = inventory.Inventory[worked];
            if (stack.IsEmpty)
            {
                return;
            }
            // Above the crosshair (GL244): under it are the tool hint and the pickup notices, which wrote over this.
            float cycle = crushingHeld ? crushSeconds : secondsPerVolume;
            DrawWorkBar(new Vector2(UiScale.Width * 0.5f, UiScale.Height * 0.5f - 52f), crushingHeld ? "Crushing" : "Refining", stack, refineProgress / cycle);
        }

        // The white bar and its line of text over it ("Refining dirt (poor)"), centred on a point: at the crosshair for
        // the right-click path, at the cursor for the boulder screen's held Refine button (GL897).
        private void DrawWorkBar(Vector2 center, string doing, ItemStack stack, float fraction)
        {
            var bar = new Rect(center.x - 90f, center.y, 180f, 10f);
            GUI.Label(new Rect(bar.x - 30f, bar.y - 22f, bar.width + 60f, 28f), $"{doing} {stack.Item.DisplayName.ToLowerInvariant()} ({ProspectReading.QualityAt(stack.Quality, ProspectingLevel)})");
            GUI.Box(bar, GUIContent.none);
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(fraction), bar.height), Texture2D.whiteTexture);
        }

        /// <summary>
        /// Holding Refine on the boulder screen (GL897): call once a frame while it is held. It keeps the right-click path's
        /// timing, a pass every <c>secondsPerVolume</c>. False once the input slot has nothing left to refine.
        /// </summary>
        public bool HoldRefineIn(Inventory input, int slot, Inventory outputs)
        {
            if (slot < 0 || slot >= input.SlotCount || !CanRefine(input[slot]))
            {
                panelProgress = 0f;
                return false;
            }
            panelProgress += Time.deltaTime;
            if (panelProgress < secondsPerVolume)
            {
                return true;
            }
            panelProgress = 0f;
            return RefinePass(input, slot, outputs);
        }

        /// <summary>
        /// Holding Crush on the boulder screen (GL940): call once a frame while it is held. An item of ore every
        /// <c>crushSeconds</c>, by the rules of crushing in hand, both products into <paramref name="outputs"/>. False once
        /// the input slot has nothing to crush or the player lacks the skill.
        /// </summary>
        public bool HoldCrushIn(Inventory input, int slot, Inventory outputs, Vector3 at)
        {
            if (slot < 0 || slot >= input.SlotCount || !TryGetCrush(input[slot], out Crush crush))
            {
                panelProgress = 0f;
                return false;
            }
            if (!HasCrushSkill)
            {
                panelProgress = 0f;
                Message?.Invoke(CrushSkillNeeded);
                return false;
            }
            panelProgress += Time.deltaTime;
            if (panelProgress < crushSeconds)
            {
                return true;
            }
            panelProgress = 0f;
            return CrushOne(input, slot, crush, outputs, at);
        }

        /// <summary>The held Refine or Crush button was let go (GL897): the next hold starts its bar from empty.</summary>
        public void ReleaseHold()
        {
            panelProgress = 0f;
        }

        /// <summary>The held button's bar and text (GL897, GL940), the right-click path's own, centred on a point.</summary>
        public void DrawHoldBar(Vector2 center, ItemStack stack, bool crushWork)
        {
            if (!stack.IsEmpty)
            {
                DrawWorkBar(center, crushWork ? "Crushing" : "Refining", stack, panelProgress / (crushWork ? crushSeconds : secondsPerVolume));
            }
        }

        /// <summary>Bashes what's selected on the boulder aimed at: a stone becomes a hand axe, ore is crushed. False when nothing happened.</summary>
        public bool Bash()
        {
            if (!HoldsSomethingToBash(out int slot, out Crush crush) || !AimsAtBoulder())
            {
                return false;
            }
            Inventory items = inventory.Inventory;
            if (HandAxeFor(items[slot].Item) != null)
            {
                return KnapStone(slot);
            }
            Vector3? at = null;
            if (TryGetAimedBoulder(out Vector3Int boulder))
            {
                at = worldView.transform.TransformPoint(worldView.World.Grid.SampleToWorld(boulder));
            }
            return CrushOne(items, slot, crush, null, at);
        }

        // Crushes one item of ore in a slot of any inventory, or the part of one that's left (GL194): its minerals stay,
        // half the rock comes off as crushed stone (GL148). The one path for crushing in hand and on the boulder screen
        // (GL940). Both products go into <paramref name="outputs"/> when given, else to the player's items; <paramref
        // name="at"/> is where on the boulder it happened, for the sound and fragments.
        private bool CrushOne(Inventory items, int slot, Crush crush, Inventory outputs, Vector3? at)
        {
            if (!HasCrushSkill)
            {
                Message?.Invoke(CrushSkillNeeded);
                return false;
            }
            ItemStack held = items[slot];
            float amount = held.Count >= 1 ? 1f : held.Part;
            Composition crushed = Crushing.Crush(held.Contents, out float knockedOff);
            MaterialRegistry materials = worldView.Config.Materials;
            float quality = crushed != null && materials != null ? materials.Quality(crushed, crush.Raw) : held.Quality;
            // What's knocked off goes: the crushed ore is the rest of the item, so its mineral stays what it was (GL377;
            // keeping a whole item made copper out of nothing).
            float left = amount * (1f - knockedOff);
            int whole = (int)Mathf.Floor(left + 1e-4f);
            if (held.Count >= 1)
            {
                items.RemoveAt(slot, 1);
            }
            else
            {
                items.TakeAll(slot);
            }
            Give(outputs, crush.Crushed, whole, crushed, quality, Mathf.Max(0f, left - whole), left);
            if (crushedStone != null && knockedOff > 0f)
            {
                // Crushed stone is a material of its own now (GL571), so its stack reads as grades and drops as ground.
                VoxelMaterial gravel = materials != null ? materials.Find("Crushed stone") : null;
                Composition gravelContents = gravel != null ? Composition.From(new Content(gravel, 1f)) : null;
                Give(outputs, crushedStone, 0, gravelContents, 1f, knockedOff * amount, knockedOff * amount);
            }
            // Crushing needs Mining (crushSkill) but trains Prospecting (GL388).
            skills?.Skills.Award(SkillType.Prospecting, crushExperience);
            // The ore's own material, for the colour of the fragments and the grade named in the message.
            VoxelMaterial ore = null;
            if (held.Contents != null && materials != null)
            {
                foreach (Content part in held.Contents.Parts)
                {
                    if (materials.IsSourceOf(part.Material, crush.Raw))
                    {
                        ore = part.Material;
                    }
                }
            }
            // A grade name, not the exact share, until Prospecting reads exactly (GL485), as PlayerProspecting.Taste does.
            int level = ProspectingLevel;
            float share = crushed != null && ore != null ? crushed.FractionOf(ore) : quality;
            string grade = level >= ProspectReading.ExactLevel ? QualityText.Percent(share) : ProspectReading.Name(ProspectReading.GradeOf(share));
            Message?.Invoke($"Crushed into {crush.Crushed.DisplayName.ToLowerInvariant()} ({grade})");
            if (at.HasValue)
            {
                OreCrushed?.Invoke(at.Value, ore);
            }
            return true;
        }

        // A product of crushing: into the screen's outputs, or to the player's items (what doesn't fit drops), with a
        // pickup notice of <paramref name="amount"/> items.
        private void Give(Inventory outputs, ItemDefinition item, int count, Composition contents, float quality, float part, float amount)
        {
            if (outputs != null && outputs.Add(item, count, contents, 0, quality, part) == 0)
            {
                return;
            }
            inventory.GiveOrDrop(item, count, contents, 0, quality, part);
            inventory.Notify(item, amount);
        }

        // One stone off the stack becomes a hand axe, mixed or clean; its durability comes from the stone's grade (GL794).
        private bool KnapStone(int slot) => KnapStone(inventory.Inventory, slot, null);

        // The same from a slot of any inventory, the hand axe going into <paramref name="outputs"/> when given (item 7).
        private bool KnapStone(Inventory items, int slot, Inventory outputs)
        {
            ItemStack held = items[slot];
            ToolDefinition axe = HandAxeFor(held.Item, out float durability);
            if (held.Item == stone)
            {
                MaterialRegistry materials = worldView != null && worldView.Config != null ? worldView.Config.Materials : null;
                float purity = held.Quality;
                if (purity >= 0.995f && purity <= 1.005f && held.Contents != null && materials != null)
                {
                    purity = materials.Quality(held.Contents, held.Item);
                }
                durability = ToolDurability.FromGrade(purity, handAxeDurabilityByGrade);
            }
            string raw = held.Item.DisplayName.ToLowerInvariant();
            items.RemoveAt(slot, 1);
            if (outputs == null || outputs.Add(axe, 1, null, 0, durability) > 0)
            {
                inventory.GiveOrDrop(axe, 1, null, 0, durability);
            }
            skills?.Skills.Award(SkillType.Crafting, handAxeExperience);
            Message?.Invoke($"Knocked the {raw} into a {axe.DisplayName.ToLowerInvariant()}");
            HandAxeMade?.Invoke();
            return true;
        }

        // The hand axe an item is knapped into: a stone's, or a row's (GL877 bone, GL906 flint); null for anything else.
        private ToolDefinition HandAxeFor(ItemDefinition item)
        {
            return HandAxeFor(item, out _);
        }

        // The same with the axe's starting durability for a row's item (a stone's comes from its grade, worked out by the caller).
        private ToolDefinition HandAxeFor(ItemDefinition item, out float durability)
        {
            durability = 1f;
            if (item == null)
            {
                return null;
            }
            if (item == stone)
            {
                return handAxe;
            }
            foreach (KnappedHandAxe row in otherHandAxes)
            {
                if (row.Raw == item && row.HandAxe != null)
                {
                    durability = row.Durability > 0f ? row.Durability : 1f;
                    return row.HandAxe;
                }
            }
            return null;
        }

        // A stone with a mix in it, held: a tap knaps it into a hand axe, holding picks it over instead (GL767).
        private bool HoldsMixedStone(out int slot)
        {
            slot = WorkSlot();
            if (handAxe == null || HandAxeDisabled || slot < 0 || inventory == null || inventory.Inventory == null || !IsRefinable(slot))
            {
                return false;
            }
            ItemStack stack = inventory.Inventory[slot];
            return stack.Item == stone && stack.Count > 0;
        }

        // A stone, or ore with a crushed form, in the worked hand. A stone with a mix in it is picked over instead (GL487); a clean one is knapped into a hand axe.
        private bool HoldsSomethingToBash(out int slot, out Crush crush)
        {
            slot = WorkSlot();
            return IsBashable(slot, out crush);
        }

        // The same for one slot.
        private bool IsBashable(int slot, out Crush crush)
        {
            crush = default;
            if (slot < 0 || inventory == null || inventory.Inventory == null)
            {
                return false;
            }
            ItemStack stack = inventory.Inventory[slot];
            ItemDefinition item = stack.Item;
            if (item == null)
            {
                return false;
            }
            if (item != stone && HandAxeFor(item) != null && !HandAxeDisabled)
            {
                return stack.Count > 0;
            }
            if (item == stone && handAxe != null && !HandAxeDisabled && !(worldView != null && worldView.IsReady && Refining.CanRefine(stack, worldView.Config.Materials)))
            {
                return stack.Count > 0;
            }
            // Raw ore stays something to crush when less than an item of it is left (GL194): the part is crushed,
            // rather than the boulder picking the ore over instead.
            return TryGetCrush(stack, out crush);
        }

        // The crush row for a stack's item.
        private bool TryGetCrush(ItemStack stack, out Crush crush)
        {
            foreach (Crush entry in crushes)
            {
                if (!stack.IsEmpty && entry.Raw == stack.Item && entry.Crushed != null)
                {
                    crush = entry;
                    return true;
                }
            }
            crush = default;
            return false;
        }

        // The crosshair on boulder material, within reach, in a piece too big to be a loose stone.
        private bool AimsAtBoulder()
        {
            return TryGetAimedBoulder(out _);
        }

        // Boulder material, a claimed boulder's marks (prototype, item 8), or the flat rock (GL454).
        private bool IsWorkSurface(VoxelMaterial material)
        {
            return material != null && (boulderMaterials.Contains(material) || IsClaimMark(material) || material == flatRock);
        }

        // A claimed boulder's cracks or worked top: only ever on a boulder, so never a loose stone.
        private bool IsClaimMark(VoxelMaterial material)
        {
            return material != null && (material.DisplayName == BoulderWorksites.CrackName || material.DisplayName == BoulderWorksites.WorkedName);
        }

        /// <summary>Whether a material id is boulder rock, its claim marks included, for finding a boulder's piece (not the flat rock).</summary>
        public bool IsBoulderRock(byte id)
        {
            VoxelMaterial material = worldView != null && worldView.IsReady ? worldView.Config.Materials.Get(id) : null;
            return material != null && (boulderMaterials.Contains(material) || IsClaimMark(material));
        }

        /// <summary>Whether a stack can be refined here (the boulder's screen, item 9): a mixed stack, a stone with a mix in it too.</summary>
        public bool CanRefine(ItemStack stack)
        {
            return !stack.IsEmpty && worldView != null && worldView.IsReady && Refining.CanRefine(stack, worldView.Config.Materials);
        }

        /// <summary>Whether a stack can be crushed here (the boulder's screen, GL940): raw ore, whatever the player's skill.</summary>
        public bool CanCrush(ItemStack stack)
        {
            return worldView != null && worldView.IsReady && TryGetCrush(stack, out _);
        }

        /// <summary>Whether a stack can be knapped into a hand axe here (the boulder's screen, item 9): a stone, mixed or clean.</summary>
        public bool CanKnap(ItemStack stack)
        {
            return !stack.IsEmpty && stack.Count > 0 && HandAxeFor(stack.Item) != null && !HandAxeDisabled;
        }

        /// <summary>
        /// One refining pass on the boulder screen's input slot (backlog 2026-11-24b item 7): the mix stays in it, purer, and
        /// what is picked out goes into <paramref name="outputs"/>. False when nothing happened or nothing is left.
        /// </summary>
        public bool RefineIn(Inventory input, int slot, Inventory outputs)
        {
            return slot >= 0 && slot < input.SlotCount && CanRefine(input[slot]) && RefinePass(input, slot, outputs);
        }

        /// <summary>Knaps one stone of the boulder screen's input slot into a hand axe in <paramref name="outputs"/> (item 7). False when it can't.</summary>
        public bool KnapIn(Inventory input, int slot, Inventory outputs)
        {
            return slot >= 0 && slot < input.SlotCount && CanKnap(input[slot]) && KnapStone(input, slot, outputs);
        }

        /// <summary>A stack's quality as the player can read it (a grade word below exact Prospecting).</summary>
        public string QualityOf(ItemStack stack)
        {
            return ProspectReading.QualityAt(stack.Quality, ProspectingLevel);
        }

        // The crosshair on the flat rock (GL454), where crushing and refining go two batches a cycle.
        private bool AimsAtFlatRock()
        {
            if (flatRock == null || !TryGetAimedBoulder(out Vector3Int sample))
            {
                return false;
            }
            byte? id = worldView.World.GetMaterial(sample);
            return id.HasValue && worldView.Config.Materials.Get(id.Value) == flatRock;
        }

        /// <summary>
        /// The boulder sample under the crosshair within reach (boulder material in a piece too big to be a loose stone), for
        /// the interact outline (GL368); false when the crosshair isn't on one.
        /// </summary>
        public bool TryGetAimedBoulder(out Vector3Int boulder)
        {
            // A boulder is claimed before it can be worked (prototype, item 8); the flat rock needs no claim.
            return TryGetAimedRock(out boulder, out bool isFlatRock) && (isFlatRock || worksites == null || worksites.IsClaimed(boulder));
        }

        /// <summary>
        /// The boulder or flat rock sample under the crosshair within reach, claimed or not; <paramref name="isFlatRock"/>
        /// says which.
        /// </summary>
        public bool TryGetAimedRock(out Vector3Int boulder, out bool isFlatRock)
        {
            isFlatRock = false;
            if (aimFrame == Time.frameCount)
            {
                boulder = aimSample;
                isFlatRock = aimFlat;
                return aimFound;
            }
            aimFrame = Time.frameCount;
            aimFound = FindAimedRock(out aimSample);
            boulder = aimSample;
            if (aimFound)
            {
                byte? id = worldView.World.GetMaterial(aimSample);
                aimFlat = flatRock != null && id.HasValue && worldView.Config.Materials.Get(id.Value) == flatRock;
            }
            else
            {
                aimFlat = false;
            }
            isFlatRock = aimFlat;
            return aimFound;
        }

        // The aim, worked out once a frame: several components ask each frame.
        private int aimFrame = -1;
        private bool aimFound;
        private bool aimFlat;
        private Vector3Int aimSample;

        private bool FindAimedRock(out Vector3Int boulder)
        {
            boulder = default;
            if (worldView == null || !worldView.IsReady)
            {
                return false;
            }
            Transform head = player.Head != null ? player.Head : transform;
            if (!worldView.Raycast(new Ray(head.position, head.forward), out WorldHit hit)
                || (worldView.transform.TransformPoint(hit.Point) - head.position).sqrMagnitude > reach * reach)
            {
                return false;
            }
            World world = worldView.World;
            MaterialRegistry materials = worldView.Config.Materials;
            float iso = worldView.Config.IsoLevel;
            Vector3Int voxel = world.Grid.ChunkFirstSample(hit.Chunk) + hit.Voxel;
            // The hit voxel's solid corners: the nearest of boulder material decides.
            float nearest = float.MaxValue;
            Vector3Int? found = null;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3Int sample = voxel + new Vector3Int(corner & 1, (corner >> 1) & 1, (corner >> 2) & 1);
                float? density = world.GetDensity(sample);
                byte? id = world.GetMaterial(sample);
                if (!density.HasValue || density.Value < iso || !id.HasValue || materials == null || !IsWorkSurface(materials.Get(id.Value)))
                {
                    continue;
                }
                float distance = (world.Grid.SampleToWorld(sample) - hit.Point).sqrMagnitude;
                if (distance < nearest)
                {
                    nearest = distance;
                    found = sample;
                }
            }
            if (!found.HasValue || (!IsClaimMark(materials.Get(world.GetMaterial(found.Value).Value))
                && ToolStrike.IsSmallPiece(world, found.Value, world.GetMaterial(found.Value).Value, loosePieceSize, iso)))
            {
                return false;
            }
            boulder = found.Value;
            return true;
        }
    }
}
