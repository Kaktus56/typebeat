// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using typebeat.Game.Rulesets.TypeBeat.Projects;

namespace typebeat.Game.Rulesets.TypeBeat.Tests.NonVisual.Projects
{
    [TestFixture]
    public class TypbRealFileRoundTripTest
    {
        [Test]
        public void RealProjectRoundTripsWithoutLoss()
        {
            string? path = Environment.GetEnvironmentVariable("TYPB_SAMPLE");
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                Assert.Ignore("Set TYPB_SAMPLE to a local .typb to run this proof.");

            var service = new TypbProjectService();
            service.Open(path);

            string copy = Path.Combine(Path.GetTempPath(), "typb-real-" + Guid.NewGuid().ToString("N") + ".typb");
            try
            {
                service.Save(copy, createBackup: false);
                var reopened = TypbProjectLoader.Open(copy);

                Assert.That(reopened.EntryNames, Is.EqualTo(service.Current!.EntryNames));
                foreach (var e in service.Current.Entries)
                    Assert.That(reopened.Entries.Single(x => x.Name == e.Name).Data, Is.EqualTo(e.Data), e.Name);

                var report = service.Validate();
                TestContext.Out.WriteLine($"difficulties={service.Current.Difficulties.Count}, issues={report.Issues.Count}");
                foreach (var issue in report.Issues)
                    TestContext.Out.WriteLine(issue);
            }
            finally
            {
                File.Delete(copy);
            }
        }
    }
}
