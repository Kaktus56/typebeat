// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using NUnit.Framework;
using typebeat.Game.Rulesets.TypeBeat.Projects;

namespace typebeat.Game.Rulesets.TypeBeat.Tests.NonVisual.Projects
{
    [TestFixture]
    public class TypbProjectRoundTripTest
    {
        private string dir = null!;
        private string original = null!;

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "typb-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            original = Path.Combine(dir, "set.typb");

            using var zip = ZipFile.Open(original, ZipArchiveMode.Create);
            add(zip, "a.osu", osu("a"));
            add(zip, "b.osu", osu("b"));
            add(zip, "song.mp3", new byte[] { 1, 2, 3, 4 });
            add(zip, "lyrics.txt", "hello world");
            add(zip, "timing.json", "{\"version\":2}");
        }

        [TearDown]
        public void TearDown() => Directory.Delete(dir, true);

        private static void add(ZipArchive zip, string name, string content) => add(zip, name, Encoding.UTF8.GetBytes(content));

        private static void add(ZipArchive zip, string name, byte[] data)
        {
            var e = zip.CreateEntry(name);
            using var s = e.Open();
            s.Write(data, 0, data.Length);
        }

        private static string osu(string version) =>
            "[General]\nAudioFilename: song.mp3\n[Metadata]\nTitle:T\nArtist:A\nCreator:C\nSource:\nTags:\nVersion:" + version + "\nBeatmapID:0\nBeatmapSetID:-1\n";

        [Test]
        public void RoundTripPreservesEveryEntry()
        {
            var project = TypbProjectLoader.Open(original);
            string copy = Path.Combine(dir, "copy.typb");
            TypbProjectSaver.Save(project, copy, new ProjectValidationReport());

            var reopened = TypbProjectLoader.Open(copy);
            Assert.That(reopened.EntryNames, Is.EqualTo(project.EntryNames));
            foreach (var e in project.Entries)
                Assert.That(reopened.Entries.Single(x => x.Name == e.Name).Data, Is.EqualTo(e.Data));
        }

        [Test]
        public void LoaderParsesMetadataAndAudio()
        {
            var project = TypbProjectLoader.Open(original);
            Assert.That(project.Difficulties.Count, Is.EqualTo(2));
            Assert.That(project.Difficulties[0].AudioFilename, Is.EqualTo("song.mp3"));
            Assert.That(project.Difficulties[0].Metadata["Title"], Is.EqualTo("T"));
        }

        [Test]
        public void SaveCreatesBackup()
        {
            var project = TypbProjectLoader.Open(original);
            TypbProjectSaver.Save(project, original, new ProjectValidationReport());
            Assert.That(Directory.GetFiles(dir, "*.bak").Length, Is.EqualTo(1));
        }

        [Test]
        public void SaveRefusesOnValidationErrors()
        {
            var project = TypbProjectLoader.Open(original);
            var report = new ProjectValidationReport();
            report.Add(ProjectIssueSeverity.Error, "test", "forced");
            byte[] before = File.ReadAllBytes(original);

            Assert.Throws<InvalidOperationException>(() => TypbProjectSaver.Save(project, original, report));
            Assert.That(File.ReadAllBytes(original), Is.EqualTo(before));
        }
    }
}
