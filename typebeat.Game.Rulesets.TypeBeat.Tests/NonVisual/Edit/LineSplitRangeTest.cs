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

namespace typebeat.Game.Rulesets.TypeBeat.Tests.NonVisual.Edit
{
    /// <summary>
    /// The group split and the last-word deletion policy. Fixture line 0:
    /// alpha [1000,2000], beta [2000,3000], gamma [3000,4000], delta [4000,5000], epsilon [5000,6000],
    /// line [1000..7000] sung to 6000; then [7000..9000], [9000..11000], [11000..13000].
    /// </summary>
    [TestFixture]
    public class LineSplitRangeTest
    {
        [SetUp]
        public void SetUp() => LyricBeatmapDecoder.Register();

        [Test]
        public void AContiguousRunBecomesThreeBlocks()
        {
            var map = createBeatmap();
            Assert.That(TypeBeatEditorOperations.SplitLineRange(map, lineAt(map, 0), 1, 3), Is.EqualTo(2));

            var lines = TypeBeatEditorOperations.OrderedLines(map);
            Assert.That(lines, Has.Count.EqualTo(6));
            Assert.That(lines.Select(o => o.Line.RawText),
                Is.EqualTo(new[] { "alpha", "beta gamma delta", "epsilon", "zeta", "eta", "theta" }));
            Assert.That(lines.Select(o => o.Line.StartTime), Is.EqualTo(new[] { 1000d, 2000, 5000, 7000, 9000, 11000 }));
            Assert.That(lines.Select(o => o.LineIndex), Is.EqualTo(new[] { 0, 1, 2, 3, 4, 5 }));
            for (int i = 0; i < lines.Count - 1; i++)
                Assert.That(lines[i].Line.EndTime, Is.EqualTo(lines[i + 1].Line.StartTime), $"boundary {i}");
            assertReloadStable(map);
        }

        [Test]
        public void ARunAtTheHeadBecomesTwoBlocks()
        {
            var map = createBeatmap();
            Assert.That(TypeBeatEditorOperations.SplitLineRange(map, lineAt(map, 0), 0, 2), Is.EqualTo(1));
            var lines = TypeBeatEditorOperations.OrderedLines(map);
            Assert.That(lines[0].Line.RawText, Is.EqualTo("alpha beta gamma"));
            Assert.That(lines[1].Line.RawText, Is.EqualTo("delta epsilon"));
            Assert.That(lines[1].Line.StartTime, Is.EqualTo(4000));
            assertReloadStable(map);
        }

        [Test]
        public void ARunAtTheTailBecomesTwoBlocks()
        {
            var map = createBeatmap();
            Assert.That(TypeBeatEditorOperations.SplitLineRange(map, lineAt(map, 0), 2, 4), Is.EqualTo(1));
            var lines = TypeBeatEditorOperations.OrderedLines(map);
            Assert.That(lines[0].Line.RawText, Is.EqualTo("alpha beta"));
            Assert.That(lines[1].Line.RawText, Is.EqualTo("gamma delta epsilon"));
            Assert.That(lines[1].Line.StartTime, Is.EqualTo(3000));
            assertReloadStable(map);
        }

        [Test]
        public void EveryWordKeepsItsSpanAndText()
        {
            var map = createBeatmap();
            var before = lineAt(map, 0).Line.Units.Select(u => (u.Text, u.StartTime, u.EndTime)).ToArray();
            TypeBeatEditorOperations.SplitLineRange(map, lineAt(map, 0), 1, 3);
            Assert.That(TypeBeatEditorOperations.OrderedLines(map).Take(3)
                        .SelectMany(o => o.Line.Units).Select(u => (u.Text, u.StartTime, u.EndTime)),
                Is.EqualTo(before));
        }

        [Test]
        public void IsOneUndoStep()
        {
            var map = createBeatmap();
            int changes = 0;
            map.TransactionEnded += () => changes++;
            TypeBeatEditorOperations.SplitLineRange(map, lineAt(map, 0), 1, 3);
            Assert.That(changes, Is.EqualTo(1));
        }

        [TestCase(0, 4)] // the whole line
        [TestCase(2, 2)] // a single word
        [TestCase(-1, 2)]
        [TestCase(1, 5)]
        public void DegenerateRangesDoNothing(int first, int last)
        {
            var map = createBeatmap();
            string before = encode(map);
            int changes = 0;
            map.TransactionEnded += () => changes++;
            Assert.That(TypeBeatEditorOperations.SplitLineRange(map, lineAt(map, 0), first, last), Is.EqualTo(0));
            Assert.That(changes, Is.EqualTo(0));
            Assert.That(encode(map), Is.EqualTo(before));
        }

        [Test]
        public void ACutTooCloseToTheLineStartIsRefusedAtomically()
        {
            // Head cut at 1020 leaves 20 ms (< MIN_SPAN); the tail cut at 2000 would be legal.
            var map = createTightBeatmap(1000, 7000, (1000, 1020), (1020, 2000), (2000, 3000), (3000, 4000));
            string before = encode(map);
            Assert.That(TypeBeatEditorOperations.SplitLineRange(map, lineAt(map, 0), 1, 2), Is.EqualTo(0));
            Assert.That(encode(map), Is.EqualTo(before), "the legal tail cut must not land on its own");
        }

        [Test]
        public void ACutTooCloseToTheLineEndIsRefusedAtomically()
        {
            // Tail cut at 3010 leaves 10 ms to the line's end; the head cut at 2000 would be legal.
            var map = createTightBeatmap(1000, 3020, (1000, 2000), (2000, 3000), (3000, 3010), (3010, 3020));
            string before = encode(map);
            Assert.That(TypeBeatEditorOperations.SplitLineRange(map, lineAt(map, 0), 1, 2), Is.EqualTo(0));
            Assert.That(encode(map), Is.EqualTo(before), "the legal head cut must not land on its own");
        }

        [Test]
        public void DeletingTheLastWordRipplesTheLineAway()
        {
            var map = createBeatmap();
            var last = lineAt(map, 2); // "eta", a single word at 9000
            Assert.That(TypeBeatEditorOperations.RippleDeleteLines(map, new[] { last }), Is.EqualTo(1));
            var lines = TypeBeatEditorOperations.OrderedLines(map);
            Assert.That(lines, Has.Count.EqualTo(3));
            Assert.That(lines[2].Line.StartTime, Is.EqualTo(9000), "the follower took the freed slot");
            assertReloadStable(map);
        }

        [Test]
        public void CuttingTheLastWordLiftsTheLineAway()
        {
            var map = createBeatmap();
            TypeBeatEditorOperations.DeleteLines(map, new[] { lineAt(map, 2) });
            var lines = TypeBeatEditorOperations.OrderedLines(map);
            Assert.That(lines, Has.Count.EqualTo(3));
            Assert.That(lines[2].Line.StartTime, Is.EqualTo(11000), "lift moves nothing");
            Assert.That(lines[1].Line.EndTime, Is.EqualTo(11000), "the predecessor inherits the freed window");
            assertReloadStable(map);
        }

        [Test]
        public void AnEmptyMapStepIsRefused()
        {
            var map = createBeatmap();
            string before = encode(map);
            Assert.That(TypeBeatEditorOperations.SplitLineRange(map, lineAt(createBeatmap(), 0), 1, 3), Is.EqualTo(0));
            Assert.That(encode(map), Is.EqualTo(before));
        }

        private static EditorBeatmap createTightBeatmap(double start, double end, params (double s, double e)[] words)
        {
            var beatmap = new Beatmap();
            beatmap.BeatmapInfo.Ruleset = new TypeBeatRuleset().RulesetInfo;
            beatmap.Metadata.Artist = "Op";
            beatmap.Metadata.Title = "Tight";
            beatmap.Metadata.AudioFile = "audio.mp3";
            addLine(beatmap, 0, string.Join(' ', Enumerable.Range(0, words.Length).Select(i => $"w{i}")), start, end, words[^1].e, words);
            addLine(beatmap, 1, "next", end, end + 2000, end + 1000, (end, end + 1000));
            return new EditorBeatmap(beatmap);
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
            addLine(beatmap, 0, "alpha beta gamma delta epsilon", 1000, 7000, 6000,
                (1000, 2000), (2000, 3000), (3000, 4000), (4000, 5000), (5000, 6000));
            addLine(beatmap, 1, "zeta", 7000, 9000, 8000, (7000, 8000));
            addLine(beatmap, 2, "eta", 9000, 11000, 10000, (9000, 10000));
            addLine(beatmap, 3, "theta", 11000, 13000, 12000, (11000, 12000));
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

        private static void assertReloadStable(EditorBeatmap map)
        {
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes(encode(map)));
            using var reader = new typebeat.Game.IO.LineBufferedReader(stream);
            var decoded = typebeat.Game.Beatmaps.Formats.Decoder.GetDecoder<Beatmap>(reader).Decode(reader);

            var expected = TypeBeatEditorOperations.OrderedLines(map);
            var actual = decoded.HitObjects.OfType<TypeBeatHitObject>().OrderBy(o => o.LineIndex).ToList();

            Assert.That(actual.Count, Is.EqualTo(expected.Count));
            for (int i = 0; i < expected.Count; i++)
            {
                Assert.That(actual[i].Line.RawText, Is.EqualTo(expected[i].Line.RawText), $"line {i} text");
                Assert.That(actual[i].Line.StartTime, Is.EqualTo(expected[i].Line.StartTime).Within(1e-6), $"line {i} start");
                Assert.That(actual[i].Line.EndTime, Is.EqualTo(expected[i].Line.EndTime).Within(1e-6), $"line {i} end");
                Assert.That(actual[i].Line.SingEndTime, Is.EqualTo(expected[i].Line.SingEndTime).Within(1e-6), $"line {i} singEnd");
            }
        }
    }
}
