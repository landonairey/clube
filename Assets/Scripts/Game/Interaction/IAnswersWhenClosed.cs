namespace Clube.Game
{
    /// <summary>
    /// An <see cref="IClosableInteractable"/> that still answers the Interact key while it can't be used (GL889: a shut
    /// shop says its hours). The key is then taken, so it doesn't open the inventory.
    /// </summary>
    public interface IAnswersWhenClosed : IClosableInteractable
    {
        /// <summary>What it says to the key while it isn't available.</summary>
        string ClosedAnswer { get; }
    }
}
