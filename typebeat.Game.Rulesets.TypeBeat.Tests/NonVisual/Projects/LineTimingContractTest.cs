// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using typebeat.Game.Beatmaps;
using typebeat.Game.Rulesets.TypeBeat.Beatmaps;
using typebeat.Game.Rulesets.TypeBeat.Edit;
using typebeat.Game.Rulesets.TypeBeat.Objects;
using typebeat.Game.Screens.Edit;

namespace typebeat.Game.Rulesets.TypeBeat.Tests.NonVisual.Projects
{
    /// <summary>
    /// Pins the contract the manual start/end fields rely on (UI_MODEL): start moves the shared
    /// boundary, end writes the SUNG end. An interior line's typeable window does not follow it —
    /// which is exactly why editing "end" moves no yellow marker. Upstream changing this must fail here.
    /// </summary>
    [TestFixture]
    public class LineTimingContractTest
    {
        [SetUp]
        public void SetUp() => LyricBeatmapDecoder.Register();

        [Test]
        public void StartFieldMovesTheSharedBoundary()
        {
            var map = createBeatmap();
            Assert.That(LineTimingText.TryParse("00:03.400", out double start), Is.True);

            TypeBeatEditorOperations.SetLineStart(map, lineAt(map, 1), start);

            Assert.That(lineAt(map, 0).Line.EndTime, Is.EqualTo(3400));
            Assert.That(lineAt(map, 1).Line.StartTime, Is.EqualTo(3400));
        }

        [Test]
        public void EndFieldOnAnInteriorLineLeavesTheWindowAlone()
        {
            var map = createBeatmap();
            TypeBeatEditorOperations.SetSingEnd(map, lineAt(map, 1), 5000);

            Assert.That(lineAt(map, 1).Line.SingEndTime, Is.EqualTo(5000));
            Assert.That(lineAt(map, 1).Line.EndTime, Is.EqualTo(6000), "the next line's start is the window, not the sung end");
        }

        [Test]
        public void EndFieldOnTheLastLineDragsTheDerivedWindow()
        {
            var map = createBeatmap();
            TypeBeatEditorOperations.SetSingEnd(map, lineAt(map, 2), 6200);

            Assert.That(lineAt(map, 2).Line.SingEndTime, Is.EqualTo(6200));
            Assert.That(lineAt(map, 2).Line.EndTime, Is.EqualTo(7200), "the 1000 ms tail rides along");
        }

        [Test]
        public void BothFieldsStayReloadStable()
        {
            var map = createBeatmap();
            TypeBeatEditorOperations.SetLineStart(map, lineAt(map, 1), 3400);
            TypeBeatEditorOperations.SetSingEnd(map, lineAt(map, 2), 6200);

            var expected = TypeBeatEditorOperations.OrderedLines(map);
            var actual = decode(encode(map)).HitObjects.OfType<TypeBeatHitObject>().OrderBy(o => o.LineIndex).ToList();

            Assert.That(actual.Count, Is.EqualTo(expected.Count));
            for (int i = 0; i < expected.Count; i++)
            {
                Assert.That(actual[i].Line.StartTime, Is.EqualTo(expected[i].Line.StartTime).Within(1e-6), $"line {i} start");
                Assert.That(actual[i].Line.EndTime, Is.EqualTo(expected[i].Line.EndTime).Within(1e-6), $"line {i} end");
                Assert.That(actual[i].Line.SingEndTime, Is.EqualTo(expected[i].Line.SingEndTime).Within(1e-6), $"line {i} singEnd");
            }
        }

        private static TypeBeatHitObject lineAt(EditorBeatmap map, int index)
            => TypeBeatEditorOperations.OrderedLines(map)[index];

        private static EditorBeatmap createBeatmap()
        {
            var beatmap = new Beatmap();
            beatmap.BeatmapInfo.Ruleset = new TypeBeatRuleset().RulesetInfo;
            beatmap.Metadata.Artist = "Op";
            beatmap.Metadata.Title = "Test";
            beatmap.Metadata.AudioFile = "audio.mp3";
            addLine(beatmap, 0, "alpha beta", 1000, 3000, 2800, (1000, 1800), (1900, 2800));
            addLine(beatmap, 1, "gamma delta", 3000, 6000, 5500, (3000, 4200), (4300, 5500));
            addLine(beatmap, 2, "omega", 6000, 8000, 7000, (6000, 7000));
            return new EditorBeatmap(beatmap);
        }

        private static void addLine(Beatmap beatmap, int index, string text, double start, double end, double singEnd, params (double s, double e)[] words)
        {
            string[] tokens = text.Split(' ');
            beatmap.HitObjects.Add(new TypeBeatHitObject
            {
                StartTime = start,
                LineIndex = index,
                Line = new LyricLine
                {
                    RawText = text,
                    StartTime = start,
                    EndTime = end,
                    SingEndTime = singEnd,
                    Units = words.Select((w, i) => new TimedUnit
                    {
                        Text = tokens[i],
                        StartTime = w.s,
                        EndTime = w.e,
                        Source = TimingSource.Explicit,
                    }).ToArray(),
                },
                Granularity = TimingGranularity.Word,
            });
        }

        private static string encode(EditorBeatmap map)
        {
            var sb = new StringBuilder();
            using (var sw = new StringWriter(sb))
                TypeBeatBeatmapEncoder.Encode(map, sw);
            return sb.ToString();
        }

        private static Beatmap decode(string text)
        {
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes(text));
            using var reader = new typebeat.Game.IO.LineBufferedReader(stream);
            return typebeat.Game.Beatmaps.Formats.Decoder.GetDecoder<Beatmap>(reader).Decode(reader);
        }
    }
}
