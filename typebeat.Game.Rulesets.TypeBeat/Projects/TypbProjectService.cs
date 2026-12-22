// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;

namespace typebeat.Game.Rulesets.TypeBeat.Projects
{
    /// <summary>
    /// The project layer's front door: open a .typb, validate it, save it atomically with a backup.
    /// Pure orchestration over Loader/Validator/Saver; the editor UI will bind to this later.
    /// </summary>
    public class TypbProjectService
    {
        public TypbProject? Current { get; private set; }

        public void Open(string path) => Current = TypbProjectLoader.Open(path);

        public ProjectValidationReport Validate(bool allowExistingOnlineIds = false)
        {
            if (Current == null)
            {
                var empty = new ProjectValidationReport();
                empty.Add(ProjectIssueSeverity.Error, "project-empty", "No project is open.");
                return empty;
            }

            return SetMetadataValidator.Validate(Current.Difficulties, Current.EntryNames.ToArray(), allowExistingOnlineIds);
        }

        public void Save(string? destinationPath = null, bool allowExistingOnlineIds = false, bool createBackup = true)
        {
            if (Current == null)
                throw new InvalidOperationException("No project is open.");

            TypbProjectSaver.Save(Current, destinationPath ?? Current.SourcePath, Validate(allowExistingOnlineIds), createBackup);
        }
    }
}
