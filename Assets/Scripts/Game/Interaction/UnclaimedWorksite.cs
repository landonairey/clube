using System;

namespace Clube.Game
{
    /// <summary>
    /// A stump or boulder nobody has claimed yet (prototype, backlog 2026-11-24 item 8), with no use on E.
    /// <see cref="WorksiteClaimer"/> claims it on a right click, whatever is in hand (GL943). Its prompt says so (GL942),
    /// drawn as a notice, without the E key; tools still work on it as on any ground.
    /// </summary>
    public sealed class UnclaimedWorksite : INoticeOnly, IGroundInteractable
    {
        /// <summary>The look prompt (GL942), the same for a stump and a boulder.</summary>
        public const string ClaimPrompt = "Right Click to Claim Station";

        private readonly Action claim;

        public UnclaimedWorksite(string name, Action claim)
        {
            Name = name;
            this.claim = claim;
        }

        /// <summary>What it is, lower case ("stump", "boulder").</summary>
        public string Name { get; }

        /// <summary>The look prompt, shown by <see cref="PlayerInteractor"/> as a notice (no E key).</summary>
        public string Prompt => ClaimPrompt;

        /// <summary>Claims it: the stump or boulder changes in the terrain and can be used from now on.</summary>
        public void Claim()
        {
            claim?.Invoke();
        }

        public void Interact(PlayerInteractor by)
        {
        }
    }
}
