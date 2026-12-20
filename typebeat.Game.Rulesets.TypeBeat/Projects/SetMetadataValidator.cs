// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;


namespace typebeat.Game.Rulesets.TypeBeat.Projects
{
    /// <summary>
    /// Pre-save validation of shared set metadata (SPEC 4.7).
    /// Pure logic: no I/O, no osu!framework types — trivially unit-testable.
    /// </summary>
    public static class SetMetadataValidator
    {
        /// <summary>Fields that must be verbatim-identical across every difficulty of the set.</summary>
        public static readonly string[] SharedMetadataKeys =
        {
            "Artist", "ArtistUnicode", "Title", "TitleUnicode", "Creator", "Source", "Tags", "Language"
        };

        /// <param name="difficulties">All .osu entries of the project.</param>
        /// <param name="archiveFilenames">Every filename present in the .typb archive.</param>
        /// <param name="allowExistingOnlineIds">Manual override for republishing an existing set (SPEC 4.7).</param>
        public static ProjectValidationReport Validate(
            IReadOnlyList<ProjectDifficulty> difficulties,
            IReadOnlyCollection<string> archiveFilenames,
            bool allowExistingOnlineIds = false)
        {
            var report = new ProjectValidationReport();

            if (difficulties.Count == 0)
            {
                report.Add(ProjectIssueSeverity.Error, "project-empty", "Project contains no difficulties.");
                return report;
            }

            var reference = difficulties[0];

            // Shared metadata: verbatim equality. A missing key is treated as an empty value,
            // because "Source absent" vs "Source:" is exactly the real-world failure (FORMAT_NOTES §2).
            foreach (string key in SharedMetadataKeys)
            {
                string expected = valueOf(reference, key);

                foreach (var difficulty in difficulties.Skip(1))
                {
                    if (!string.Equals(expected, valueOf(difficulty, key), StringComparison.Ordinal))
                    {
                        report.Add(ProjectIssueSeverity.Error, "metadata-mismatch",
                            $"{key} differs between \"{reference.Filename}\" and \"{difficulty.Filename}\".", difficulty.Filename);
                    }
                }
            }

            // Audio: one consistent reference, and the file must exist inside the archive.
            foreach (var difficulty in difficulties)
            {
                if (!string.Equals(difficulty.AudioFilename, reference.AudioFilename, StringComparison.Ordinal))
                    report.Add(ProjectIssueSeverity.Error, "audio-mismatch", $"AudioFilename differs from \"{reference.Filename}\".", difficulty.Filename);
            }

            if (reference.AudioFilename.Length == 0 || !archiveFilenames.Contains(reference.AudioFilename, StringComparer.Ordinal))
                report.Add(ProjectIssueSeverity.Error, "audio-missing", $"AudioFilename \"{reference.AudioFilename}\" is not present in the archive.");

            // Fresh, unpublished set: BeatmapSetID -1 / BeatmapID 0, unless explicitly overridden.
            if (!allowExistingOnlineIds)
            {
                foreach (var difficulty in difficulties)
                {
                    if (intOf(difficulty, "BeatmapSetID") != -1)
                        report.Add(ProjectIssueSeverity.Error, "online-id", "BeatmapSetID must be -1 for a new set.", difficulty.Filename);

                    if (intOf(difficulty, "BeatmapID") != 0)
                        report.Add(ProjectIssueSeverity.Error, "online-id", "BeatmapID must be 0 for a new set.", difficulty.Filename);
                }
            }

            return report;
        }

        private static string valueOf(ProjectDifficulty difficulty, string key)
            => difficulty.Metadata.TryGetValue(key, out string? value) ? value : string.Empty;

        private static int? intOf(ProjectDifficulty difficulty, string key)
            => difficulty.Metadata.TryGetValue(key, out string? value)
               && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int result)
                ? result
                : null;
    }
}
