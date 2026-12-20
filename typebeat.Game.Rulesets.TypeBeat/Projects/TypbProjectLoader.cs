// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace typebeat.Game.Rulesets.TypeBeat.Projects
{
    /// <summary>
    /// Reads a .typb (ZIP) into memory, preserving every entry byte-for-byte.
    /// Only [General]/[Metadata] of each .osu are parsed; [Lyrics] is left untouched for the native codec.
    /// </summary>
    public static class TypbProjectLoader
    {
        public static TypbProject Open(string path)
        {
            using var zip = ZipFile.OpenRead(path);
            var entries = new List<TypbEntry>();

            foreach (var entry in zip.Entries)
            {
                if (string.IsNullOrEmpty(entry.Name)) // directory entry
                    continue;

                using var stream = entry.Open();
                using var ms = new MemoryStream();
                stream.CopyTo(ms);
                entries.Add(new TypbEntry(entry.FullName, ms.ToArray()));
            }

            var difficulties = entries
                               .Where(e => e.Name.EndsWith(".osu", StringComparison.OrdinalIgnoreCase))
                               .Select(e => parseDifficulty(e.Name, e.Data))
                               .ToList();

            return new TypbProject { SourcePath = path, Entries = entries, Difficulties = difficulties };
        }

        private static ProjectDifficulty parseDifficulty(string name, byte[] data)
        {
            var metadata = new Dictionary<string, string>();
            string audio = string.Empty;
            string section = string.Empty;

            foreach (string raw in Encoding.UTF8.GetString(data).Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (line.Length == 0)
                    continue;

                if (line[0] == '[')
                {
                    section = line;
                    continue;
                }

                int colon = line.IndexOf(':');
                if (colon <= 0)
                    continue;

                string key = line[..colon].Trim();
                string value = line[(colon + 1)..].Trim();

                if (section == "[Metadata]")
                    metadata[key] = value;
                else if (section == "[General]" && key == "AudioFilename")
                    audio = value;
                // [Lyrics] JSON lines start with '{', so they never reach the key/value parse.
            }

            return new ProjectDifficulty { Filename = name, Metadata = metadata, AudioFilename = audio };
        }
    }
}
