// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;

namespace typebeat.Game.Rulesets.TypeBeat.Projects
{
    /// <summary>One raw archive entry, kept verbatim so unknown files survive a save.</summary>
    public record TypbEntry(string Name, byte[] Data);

    /// <summary>
    /// A .typb project as the project layer sees it: every archive entry verbatim, plus a parsed
    /// view of each difficulty's metadata. Nothing here re-encodes anything; editing happens later.
    /// </summary>
    public class TypbProject
    {
        public string SourcePath { get; init; } = string.Empty;

        public IReadOnlyList<TypbEntry> Entries { get; init; } = Array.Empty<TypbEntry>();

        public IReadOnlyList<ProjectDifficulty> Difficulties { get; init; } = Array.Empty<ProjectDifficulty>();

        public IEnumerable<string> EntryNames => Entries.Select(e => e.Name);
    }
}
