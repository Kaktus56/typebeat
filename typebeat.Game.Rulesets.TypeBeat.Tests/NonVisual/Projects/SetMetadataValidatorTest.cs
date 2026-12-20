// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using typebeat.Game.Rulesets.TypeBeat.Projects;

namespace typebeat.Game.Rulesets.TypeBeat.Tests.NonVisual.Projects
{
    [TestFixture]
    public class SetMetadataValidatorTest
    {
        private static ProjectDifficulty difficulty(string name, string source = "src", string audio = "song.mp3",
                                                    int setId = -1, int mapId = 0, bool omitSource = false)
        {
            var metadata = new Dictionary<string, string>
            {
                ["Artist"] = "A",
                ["ArtistUnicode"] = "A",
                ["Title"] = "T",
                ["TitleUnicode"] = "T",
                ["Creator"] = "C",
                ["Source"] = source,
                ["Tags"] = "",
                ["Language"] = "russian",
                ["Version"] = name, // per-difficulty field: allowed to differ
                ["BeatmapID"] = mapId.ToString(),
                ["BeatmapSetID"] = setId.ToString()
            };
            if (omitSource) metadata.Remove("Source");

            return new ProjectDifficulty { Filename = name, AudioFilename = audio, Metadata = metadata };
        }

        private static readonly string[] archive = { "song.mp3", "a.osu", "b.osu" };

        [Test]
        public void IdenticalSetPasses()
            => Assert.That(SetMetadataValidator.Validate(new[] { difficulty("a.osu"), difficulty("b.osu") }, archive).HasErrors, Is.False);

        [Test]
        public void SourceMismatchBlocks()
        {
            var report = SetMetadataValidator.Validate(new[] { difficulty("a.osu"), difficulty("b.osu", source: "other") }, archive);
            Assert.That(report.HasErrors, Is.True);
            Assert.That(report.Issues.Any(i => i.Code == "metadata-mismatch"), Is.True);
        }

        [Test]
        public void MissingVersusEmptySourceBlocks()
        {
            var report = SetMetadataValidator.Validate(new[] { difficulty("a.osu", source: ""), difficulty("b.osu", omitSource: true) }, archive);
            Assert.That(report.Issues.Any(i => i.Code == "metadata-mismatch"), Is.False); // both normalize to empty
            report = SetMetadataValidator.Validate(new[] { difficulty("a.osu"), difficulty("b.osu", omitSource: true) }, archive);
            Assert.That(report.Issues.Any(i => i.Code == "metadata-mismatch"), Is.True); // "src" vs missing
        }

        [Test]
        public void AudioMissingBlocks()
            => Assert.That(SetMetadataValidator.Validate(new[] { difficulty("a.osu") }, new[] { "other.mp3" }).Issues.Any(i => i.Code == "audio-missing"), Is.True);

        [Test]
        public void AudioMismatchBlocks()
            => Assert.That(SetMetadataValidator.Validate(new[] { difficulty("a.osu"), difficulty("b.osu", audio: "other.mp3") }, archive).Issues.Any(i => i.Code == "audio-mismatch"), Is.True);

        [Test]
        public void NewSetIdsEnforcedAndOverridable()
        {
            var report = SetMetadataValidator.Validate(new[] { difficulty("a.osu", setId: 5, mapId: 7) }, archive);
            Assert.That(report.Issues.Count(i => i.Code == "online-id"), Is.EqualTo(2));
            Assert.That(SetMetadataValidator.Validate(new[] { difficulty("a.osu", setId: 5, mapId: 7) }, archive, allowExistingOnlineIds: true).HasErrors, Is.False);
        }

        [Test]
        public void EmptyProjectBlocks()
            => Assert.That(SetMetadataValidator.Validate(new ProjectDifficulty[0], archive).HasErrors, Is.True);
    }
}
