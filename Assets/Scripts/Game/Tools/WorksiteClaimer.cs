using UnityEngine;
using UnityEngine.InputSystem;

namespace Clube.Game
{
    /// <summary>
    /// Claims the stump or boulder under the crosshair on the first right click (prototype, backlog 2026-11-24 item 8):
    /// when <see cref="PlayerInteractor"/> targets an <see cref="UnclaimedWorksite"/>, Place claims it instead of doing
    /// anything else, whatever is in hand (GL943), and a notice says so. Until then the stump's station and the boulder's
    /// bashing are not offered.
    /// </summary>
    [RequireComponent(typeof(PlayerController))]
    public class WorksiteClaimer : MonoBehaviour, IGuiDrawer
    {
        private InputActionReference placeAction;
        private PlayerController player;
        private PlayerInteractor interactor;
        private int claimedFrame = -1;
        private bool claimPressHeld;
        private string notice;
        private float noticeUntil;

        /// <summary>
        /// True when Place would claim something this frame: an unclaimed stump or boulder is targeted, whatever is in hand
        /// (GL943: a tool, an item or nothing). Tools strike on the left click, so mining is not in the way.
        /// </summary>
        public bool CanClaim => interactor != null && interactor.enabled && interactor.Target is UnclaimedWorksite;

        /// <summary>
        /// True from the frame a claim was made until Place is let go, so the right click that claimed does nothing else:
        /// no ground placed, no item used, no refining while it is still held (GL943).
        /// </summary>
        public bool ClaimedThisPress => claimedFrame == Time.frameCount
            || (claimPressHeld && placeAction != null && placeAction.action.IsPressed());

        /// <summary>The Place (right click) action, given by <see cref="BoulderBashing"/>, which adds this component.</summary>
        public void Init(InputActionReference place)
        {
            placeAction = place;
            placeAction?.action.Enable();
        }

        private void Awake()
        {
            player = GetComponent<PlayerController>();
            interactor = GetComponent<PlayerInteractor>();
        }

        private void OnEnable()
        {
            GuiHost.Add(this);
        }

        private void OnDisable()
        {
            GuiHost.Remove(this);
        }

        private void Update()
        {
            if (claimPressHeld && (placeAction == null || !placeAction.action.IsPressed()))
            {
                claimPressHeld = false;
            }
            if (placeAction == null || !player.enabled || player.IsCursorFree || !placeAction.action.WasPressedThisFrame())
            {
                return;
            }
            if (CanClaim && interactor.Target is UnclaimedWorksite site)
            {
                site.Claim();
                claimedFrame = Time.frameCount;
                claimPressHeld = true;
                notice = $"You've claimed this {site.Name}: {KeyBindings.Key("Interact", "E")} to use it";
                noticeUntil = Time.time + 3f;
            }
        }

        int IGuiDrawer.GuiDepth => 0;

        void IGuiDrawer.DrawGui()
        {
            GameUi.Apply();
            if (notice == null || Time.time >= noticeUntil)
            {
                return;
            }
            var area = new Rect(UiScale.Width * 0.5f - 220f, 100f, 440f, 30f);
            InventoryGridGui.Panel(area);
            GUI.Label(area, notice, new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter });
        }
    }
}
