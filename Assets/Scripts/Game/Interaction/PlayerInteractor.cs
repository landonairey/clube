using Clube.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Clube.Game
{
    /// <summary>
    /// The player's interaction (GL9, first pass of I3): finds the <see cref="IInteractable"/>
    /// under the crosshair within reach, shows its prompt ("E  Use furnace"), and uses it on
    /// Interact. While something is targeted, the player's tools leave the ground behind it
    /// alone (<see cref="PlayerToolUser"/>).
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public class PlayerInteractor : MonoBehaviour, IGuiDrawer
    {
        [Tooltip("Uses what's targeted (E).")]
        [SerializeField]
        private InputActionReference interactAction;

        [Tooltip("How far from the head things can be used, in metres.")]
        [SerializeField, Min(0f)]
        private float reach = 3f;

        private readonly RaycastHit[] hits = new RaycastHit[8];
        private PlayerController player;
        private StumpWorktops stumps;
        private BoulderWorksites boulders;
        private PlayerParcels parcels;
        private GUIStyle promptStyle;
        private ToolHint hint;

        /// <summary>What's under the crosshair and within reach this frame, or null.</summary>
        public IInteractable Target { get; private set; }

        /// <summary>
        /// True when the target is built into the ground (a furnace or campfire, a <see cref="TerrainStructure"/>,
        /// GL141), or a boulder or unclaimed stump (<see cref="IGroundInteractable"/>): tools still work on it, since mining its body
        /// is how it's broken.
        /// </summary>
        public bool TargetIsGround => Target is IGroundInteractable
            || (Target is Component component && component.GetComponentInParent<TerrainStructure>() != null);

        public float Reach => reach;

        private BushScatter bushes;
        private WorldView bushesWorld;

        private void Awake()
        {
            player = GetComponent<PlayerController>();
            stumps = GetComponent<StumpWorktops>();
            parcels = GetComponent<PlayerParcels>();
        }

        private void OnEnable()
        {
            GuiHost.Add(this);
            interactAction?.action.Enable();
        }

        private void OnDisable()
        {
            GuiHost.Remove(this);
            Target = null;
        }

        private void Update()
        {
            Target = null;
            // On the frame a screen closed, its E mustn't reopen what's still under the crosshair.
            if (!player.enabled || player.IsCursorFree || player.MenuClosedThisFrame)
            {
                return;
            }

            Transform head = player.Head != null ? player.Head : transform;
            // The player's own capsule isn't something to use; skip it.
            int count = Physics.RaycastNonAlloc(head.position, head.forward, hits, reach, ~0, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.collider.transform.IsChildOf(transform) || hit.distance >= nearest)
                {
                    continue;
                }
                nearest = hit.distance;
                Target = hit.collider.GetComponentInParent<IInteractable>();
                // An animal is no ground: land's prompts ("You don't own this land") aren't for it, so it can be struck anywhere (GL686).
                if (Target == null && hit.collider.GetComponentInParent<IToolTarget>() == null && !BushInFront(hit, head))
                {
                    // The ground samples of a campfire or furnace are the station too (GL391).
                    TerrainStructure structure = TerrainStructure.FindAt(hit.collider.GetComponentInParent<WorldView>(), hit.point);
                    Target = structure != null ? structure.GetComponent<IInteractable>() : null;
                    // A boulder: claimed, its screen; not yet, the claim notice (prototype, items 8 and 9).
                    boulders ??= GetComponent<BoulderWorksites>();
                    Target ??= stumps?.Find(hit) ?? (boulders != null ? boulders.Find() : null) ?? parcels?.Find(hit);
                }
            }

            if (Target != null && TakesInteractKey(Target) && interactAction != null && interactAction.action.WasPressedThisFrame())
            {
                if (!IsNotice(Target))
                {
                    Target.Interact(this);
                }
                else if (Target is IAnswersWhenClosed shut)
                {
                    if (hint == null)
                    {
                        hint = FindAnyObjectByType<ToolHint>();
                    }
                    if (hint != null)
                    {
                        hint.Show(shut.ClosedAnswer);
                    }
                }
            }
        }

        // A bush stands in front of the ground hit (bushes have no collider, GL236): the ground's prompts (a stump, land
        // to buy, "You don't own this land") are for what's behind it, so Attack picks the bush instead (GL281).
        private bool BushInFront(RaycastHit hit, Transform head)
        {
            WorldView world = hit.collider.GetComponentInParent<WorldView>();
            if (world == null)
            {
                return false;
            }
            if (bushes == null || bushesWorld != world)
            {
                bushesWorld = world;
                bushes = world.GetComponent<BushScatter>();
            }
            return bushes != null && bushes.Raycast(new Ray(head.position, head.forward), hit.distance, out _, out _);
        }

        // A notice (GL179), or something that can't be used just now (GL404: a shop that's shut): no key, and E does nothing.
        public static bool IsNotice(IInteractable target)
        {
            return target is INoticeOnly || (target is IClosableInteractable closable && !closable.IsAvailable);
        }

        /// <summary>True when E is for this target (usable, or answering while shut, GL889), not for the inventory.</summary>
        public static bool TakesInteractKey(IInteractable target)
        {
            return !IsNotice(target) || target is IAnswersWhenClosed;
        }

        int IGuiDrawer.GuiDepth => 0;

        void IGuiDrawer.DrawGui()
        {
            GameUi.Apply();
            if (Target == null || !player.enabled || player.IsCursorFree)
            {
                return;
            }
            // An unclaimed stump or boulder has no prompt (backlog 2026-11-24b item 1).
            if (string.IsNullOrEmpty(Target.Prompt))
            {
                return;
            }
            promptStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = GameUi.Font(16) };
            // A notice (GL179) is shown without the key: pressing it does nothing.
            string prompt = IsNotice(Target) ? Target.Prompt : $"E  {Target.Prompt}";
            GameUi.OutlinedLabel(new Rect(0f, UiScale.Height * 0.5f + 24f, UiScale.Width, 28f), prompt, promptStyle);
        }
    }
}
