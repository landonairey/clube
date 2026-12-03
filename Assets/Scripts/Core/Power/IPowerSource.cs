namespace Clube.Core
{
    /// <summary>
    /// Something that drives a power network while it turns (GL982, DV2): the water wheel now, a working animal later.
    /// A part with this beside a <see cref="PowerRole.Source"/> part starts the power that shafts carry to machines.
    /// </summary>
    public interface IPowerSource
    {
        /// <summary>True while it turns and gives power.</summary>
        bool IsTurning { get; }
    }
}
