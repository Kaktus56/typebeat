// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;

namespace typebeat.Game.Rulesets.TypeBeat.Projects
{
    /// <summary>
    /// One difficulty (.osu) as the project layer sees it.
    /// Metadata is kept as raw key/value pairs so unknown fields survive any save round-trip.
    /// </summary>
    public class ProjectDifficulty
    {
        public string Filename { get; init; } = string.Empty;

        /// <summary>Verbatim [Metadata] section entries.</summary>
        public IReadOnlyDictionary<string, string> Metadata { get; init; } = new Dictionary<string, string>();

        /// <summary>[General] AudioFilename — must match a real file inside the archive.</summary>
        public string AudioFilename { get; init; } = string.Empty;
    }
}
