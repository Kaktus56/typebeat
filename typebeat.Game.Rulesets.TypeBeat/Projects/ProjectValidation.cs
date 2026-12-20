// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

// (шапка-копирайт)

using System.Collections.Generic;
using System.Linq;

namespace typebeat.Game.Rulesets.TypeBeat.Projects
{
    public enum ProjectIssueSeverity
    {
        Warning,
        Error
    }

    /// <summary>A single validation finding. <see cref="Code"/> is a stable machine-readable id.</summary>
    public record ProjectIssue(ProjectIssueSeverity Severity, string Code, string Message, string? Filename = null);

    /// <summary>
    /// Aggregated validation result. The saver must refuse to write when <see cref="HasErrors"/> is true (SPEC 4.7).
    /// </summary>
    public class ProjectValidationReport
    {
        private readonly List<ProjectIssue> issues = new List<ProjectIssue>();

        public IReadOnlyList<ProjectIssue> Issues => issues;

        public bool HasErrors => issues.Any(i => i.Severity == ProjectIssueSeverity.Error);

        public void Add(ProjectIssueSeverity severity, string code, string message, string? filename = null)
            => issues.Add(new ProjectIssue(severity, code, message, filename));
    }
}
