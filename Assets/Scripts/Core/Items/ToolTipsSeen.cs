namespace Clube.Core
{
    /// <summary>Which wrong-tool tips have been shown (GL895): each shows once a game, kept in the save as a number.</summary>
    public sealed class ToolTipsSeen
    {
        private int seen;

        /// <summary>True the first time a tip is asked for, and marks it shown; false after, and for none.</summary>
        public bool Take(ToolTip tip)
        {
            int bit = 1 << (int)tip;
            if (tip == ToolTip.None || (seen & bit) != 0)
            {
                return false;
            }
            seen |= bit;
            return true;
        }

        /// <summary>The shown tips as text, for the save.</summary>
        public string Save()
        {
            return seen.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>Adds the tips a save says were shown; text that isn't a number adds none.</summary>
        public void Restore(string saved)
        {
            if (int.TryParse(saved, out int bits))
            {
                seen |= bits;
            }
        }
    }
}
