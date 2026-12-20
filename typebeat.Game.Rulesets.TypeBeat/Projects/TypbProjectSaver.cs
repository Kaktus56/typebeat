// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.IO;
using System.IO.Compression;

namespace typebeat.Game.Rulesets.TypeBeat.Projects
{
    /// <summary>
    /// Writes a project back to a .typb atomically, with a timestamped backup, and refuses to
    /// write when validation reports errors (SPEC 4.1 / 4.7). Entries are written verbatim.
    /// </summary>
    public static class TypbProjectSaver
    {
        public static void Save(TypbProject project, string destinationPath, ProjectValidationReport report, bool createBackup = true)
        {
            if (report.HasErrors)
                throw new InvalidOperationException("Project validation failed; save refused.");

            string temp = destinationPath + ".tmp";

            using (var fs = File.Create(temp))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                foreach (var entry in project.Entries)
                {
                    var ze = zip.CreateEntry(entry.Name, CompressionLevel.Optimal);
                    using var es = ze.Open();
                    es.Write(entry.Data, 0, entry.Data.Length);
                }
            }

            if (File.Exists(destinationPath))
            {
                // ReplaceFile is atomic on the same volume and can drop the old file into a backup.
                string? backup = createBackup
                    ? destinationPath + "." + DateTime.UtcNow.ToString("yyyyMMddHHmmss") + ".bak"
                    : null;
                File.Replace(temp, destinationPath, backup);
            }
            else
                File.Move(temp, destinationPath);
        }
    }
}
