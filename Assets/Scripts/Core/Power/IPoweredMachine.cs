namespace Clube.Core
{
    /// <summary>
    /// A machine run by a power network (GL982; the grind wheel, GL983, is the first): told when power reaches it or stops.
    /// </summary>
    public interface IPoweredMachine
    {
        /// <summary>Called when power starts (true) or stops (false) reaching it, and once when it joins a network.</summary>
        void SetPowered(bool powered);
    }
}
