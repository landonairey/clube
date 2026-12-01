namespace Clube.Debug.Editor
{
    /// <summary>
    /// The cells of the item table that describe one way of making an item (GL922, GL939): a station recipe or work on a
    /// boulder. An item made in several ways lists them in the same order in each of these columns.
    /// </summary>
    public struct ItemWay
    {
        public string Inputs;

        /// <summary>What the inputs are worth at the price list, per item made; "?" when one isn't bought.</summary>
        public string InputsValue;

        public string OutputCount;
        public string Station;
        public string Work;
        public string Unlock;
        public string Experience;
        public string QualityFactor;

        /// <summary>The durability a made tool starts with, when making it sets one (a share of full).</summary>
        public string StartingDurability;
    }
}
