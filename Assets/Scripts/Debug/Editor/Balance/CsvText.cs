using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Clube.Debug.Editor
{
    /// <summary>
    /// Writes rows of text as CSV that Excel opens cleanly (GL922): every field quoted, quotes doubled,
    /// CRLF line ends, and a UTF-8 byte-order mark so names with accents and the en dash survive.
    /// </summary>
    public static class CsvText
    {
        /// <summary>The CSV text of <paramref name="rows"/>, the first usually the headers.</summary>
        public static string Write(IEnumerable<IReadOnlyList<string>> rows)
        {
            var text = new StringBuilder();
            foreach (IReadOnlyList<string> row in rows)
            {
                for (int i = 0; i < row.Count; i++)
                {
                    if (i > 0)
                    {
                        text.Append(',');
                    }
                    text.Append(Quote(row[i]));
                }
                text.Append("\r\n");
            }
            return text.ToString();
        }

        /// <summary>One field, quoted, with its own quotes doubled and line breaks flattened to spaces.</summary>
        public static string Quote(string field)
        {
            string flat = (field ?? "").Replace("\r", " ").Replace("\n", " ");
            return "\"" + flat.Replace("\"", "\"\"") + "\"";
        }

        /// <summary>A number with a dot for decimals whatever the machine's culture, so the CSV reads the same everywhere.</summary>
        public static string Number(float value, string format = "0.##")
        {
            return value.ToString(format, CultureInfo.InvariantCulture);
        }
    }
}
