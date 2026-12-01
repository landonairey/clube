using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Clube.Debug.Editor
{
    /// <summary>
    /// <i>Clube → Export → Item table</i> (GL922): writes <c>Docs/balance/items.csv</c>, one row per item with its recipe,
    /// value, durability and tool stats, read from the live assets (<see cref="ItemTable"/>), so it can be opened in Excel
    /// and exported again after rebalancing.
    /// </summary>
    public static class ItemTableExport
    {
        /// <summary>Where the table goes, relative to the project folder.</summary>
        public const string RelativePath = "Docs/balance/items.csv";

        [MenuItem("Clube/Export/Item table")]
        public static void Export()
        {
            string path = Write();
            UnityEngine.Debug.Log($"Item table written to {path}");
            EditorUtility.RevealInFinder(path);
        }

        /// <summary>Writes the table and returns its full path.</summary>
        public static string Write()
        {
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", RelativePath));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var table = new ItemTable(ItemTableSources.Load());
            // UTF-8 with a byte-order mark: Excel reads the file as UTF-8 only when it starts with one.
            File.WriteAllText(path, CsvText.Write(table.Rows()), new UTF8Encoding(true));
            return path;
        }
    }
}
