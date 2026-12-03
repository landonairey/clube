using System;
using System.Collections.Generic;
using System.Text;

namespace Clube.Core
{
    /// <summary>
    /// The player's key choices (GL978) as plain data: one entry per rebindable binding, each with an id, the key it has
    /// by default and the key it has now (as control paths, e.g. "&lt;Keyboard&gt;/e" or "&lt;Mouse&gt;/leftButton").
    /// Giving an entry a key another entry already has swaps the two, so no key ever does two things. Knows nothing of
    /// the input system: the game reads the bindings from its input asset, applies the current keys to it, and keeps
    /// <see cref="SaveText"/> with the settings.
    /// </summary>
    public sealed class ControlBindings
    {
        private readonly List<Entry> entries = new List<Entry>();

        /// <summary>One rebindable binding.</summary>
        public sealed class Entry
        {
            public string Id { get; }
            public string DefaultPath { get; }
            public string Path { get; internal set; }

            public bool IsDefault => string.Equals(Path, DefaultPath, StringComparison.OrdinalIgnoreCase);

            internal Entry(string id, string defaultPath)
            {
                Id = id;
                DefaultPath = defaultPath;
                Path = defaultPath;
            }
        }

        public IReadOnlyList<Entry> Entries => entries;

        /// <summary>Adds a binding at its default key. An id already added is ignored.</summary>
        public void Add(string id, string defaultPath)
        {
            if (string.IsNullOrEmpty(id) || Find(id) != null)
            {
                return;
            }
            entries.Add(new Entry(id, defaultPath ?? string.Empty));
        }

        public Entry Find(string id)
        {
            foreach (Entry entry in entries)
            {
                if (entry.Id == id)
                {
                    return entry;
                }
            }
            return null;
        }

        /// <summary>
        /// Gives an entry a new key. If another entry has that key it takes this entry's old one (a swap). Returns the ids
        /// whose keys changed (empty when nothing did).
        /// </summary>
        public List<string> Assign(string id, string path)
        {
            var changed = new List<string>();
            Entry entry = Find(id);
            if (entry == null || string.IsNullOrEmpty(path) || SamePath(entry.Path, path))
            {
                return changed;
            }
            Entry holder = null;
            foreach (Entry other in entries)
            {
                if (other != entry && SamePath(other.Path, path))
                {
                    holder = other;
                    break;
                }
            }
            if (holder != null)
            {
                holder.Path = entry.Path;
                changed.Add(holder.Id);
            }
            entry.Path = path;
            changed.Add(entry.Id);
            return changed;
        }

        /// <summary>Puts every entry back on its default key.</summary>
        public void ResetToDefaults()
        {
            foreach (Entry entry in entries)
            {
                entry.Path = entry.DefaultPath;
            }
        }

        /// <summary>The changed keys as text, one "id=path" per line; empty when every key is the default.</summary>
        public string SaveText()
        {
            var text = new StringBuilder();
            foreach (Entry entry in entries)
            {
                if (!entry.IsDefault)
                {
                    text.Append(entry.Id).Append('=').Append(entry.Path).Append('\n');
                }
            }
            return text.ToString();
        }

        /// <summary>
        /// Starts from the defaults and applies <see cref="SaveText"/>'s lines. Ids no longer bound and a key that two
        /// entries would end up sharing (a binding added since) are left at their defaults.
        /// </summary>
        public void LoadText(string text)
        {
            ResetToDefaults();
            if (string.IsNullOrEmpty(text))
            {
                return;
            }
            foreach (string line in text.Split('\n'))
            {
                int equals = line.IndexOf('=');
                if (equals <= 0)
                {
                    continue;
                }
                Entry entry = Find(line.Substring(0, equals).Trim());
                if (entry != null)
                {
                    entry.Path = line.Substring(equals + 1).Trim();
                }
            }
            // A saved key that collides with another entry's (a binding added since, or a hand-edited file): the changed one
            // of the two goes back to its default (the later one when both changed).
            for (int i = 0; i < entries.Count; i++)
            {
                for (int j = 0; j < i; j++)
                {
                    if (!SamePath(entries[i].Path, entries[j].Path))
                    {
                        continue;
                    }
                    if (!entries[i].IsDefault)
                    {
                        entries[i].Path = entries[i].DefaultPath;
                        break;
                    }
                    if (!entries[j].IsDefault)
                    {
                        entries[j].Path = entries[j].DefaultPath;
                    }
                }
            }
        }

        private static bool SamePath(string a, string b)
        {
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }
    }
}
