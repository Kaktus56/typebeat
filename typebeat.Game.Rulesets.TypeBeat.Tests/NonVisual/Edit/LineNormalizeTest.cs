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
    /// "Normalize" fits a line to its words through the two existing levers, so it must inherit
    /// their clamps, keep word spans, cost one undo, and stay reload-stable.
    /// </summary>
    [TestFixture]
    public class LineNormalizeTest
    {
        [SetUp]
        public void SetUp() => LyricBeatmapDecoder.Register();

        [Test]
        public void TrimsTheLeadInARemovedFirstWordLeft()
        {
            var map = createBeatmap();
            TypeBeatEditorOperations.RemoveWord(map, lineAt(map, 0), 0); // "beta" survives at 1900, line still starts 1000
            Assert.That(lineAt(map, 0).Line.StartTime, Is.EqualTo(1000));

            Assert.That(TypeBeatEditorOperations.NormalizeLine(map, lineAt(map, 0)), Is.True);
            Assert.That(lineAt(map, 0).Line.StartTime, Is.EqualTo(1900));
            Assert.That(lineAt(map, 0).Line.EndTime, Is.EqualTo(3000), "the next line's start is untouched");
            Assert.That(lineAt(map, 1).Line.StartTime, Is.EqualTo(3000));
            assertReloadStable(map);
        }

        [Test]
        public void TrimsATrailingVocalOverhangAndKeepsWordSpans()
        {
            var map = createTrailingVocalBeatmap(); // line 1: end_ms 5800, last word ends 5500
            var spans = lineAt(map, 1).Line.Units.Select(u => (u.Text, u.StartTime, u.EndTime)).ToArray();

            Assert.That(TypeBeatEditorOperations.NormalizeLine(map, lineAt(map, 1)), Is.True);
            Assert.That(lineAt(map, 1).Line.SingEndTime, Is.EqualTo(5500));
            Assert.That(lineAt(map, 1).Line.EndTime, Is.EqualTo(6000), "an interior line keeps its window");
            Assert.That(lineAt(map, 1).Line.Units.Select(u => (u.Text, u.StartTime, u.EndTime)), Is.EqualTo(spans));
            assertReloadStable(map);
        }

        [Test]
        public void OnTheLastLineTheWindowFollowsWithItsTail()
        {
            var map = createLastLineOverhangBeatmap(); // singEnd 7500, last word 7000, window 8000 => tail 500
            Assert.That(TypeBeatEditorOperations.NormalizeLine(map, lineAt(map, 2)), Is.True);
            Assert.That(lineAt(map, 2).Line.SingEndTime, Is.EqualTo(7000));
            Assert.That(lineAt(map, 2).Line.EndTime, Is.EqualTo(7500), "the 500 ms tail rides along");
            assertReloadStable(map);
        }

        [Test]
        public void IsOneUndoStep()
        {
            var map = createTrailingVocalBeatmap();
            int changes = 0;
            map.TransactionEnded += () => changes++;
            TypeBeatEditorOperations.NormalizeLine(map, lineAt(map, 1));
            Assert.That(changes, Is.EqualTo(1));
        }

        [Test]
        public void IsIdempotent()
        {
            var map = createTrailingVocalBeatmap();
            TypeBeatEditorOperations.NormalizeLine(map, lineAt(map, 1));
            string first = encode(map);
            Assert.That(TypeBeatEditorOperations.NormalizeLine(map, lineAt(map, 1)), Is.False);
            Assert.That(encode(map), Is.EqualTo(first));
        }

        [Test]
        public void ALreadyFittedLineIsUntouched()
        {
            var map = createBeatmap(); // line 1 starts at its first word and ends at its last
            string before = encode(map);
            Assert.That(TypeBeatEditorOperations.NormalizeLine(map, lineAt(map, 1)), Is.False);
            Assert.That(encode(map), Is.EqualTo(before));
        }

        [Test]
        public void ALineOutsideTheMapIsRefused()
        {
            var map = createBeatmap();
            var stranger = createBeatmap();
            Assert.That(TypeBeatEditorOperations.NormalizeLine(map, lineAt(stranger, 0)), Is.False);
        }

        [Test]
        public void NormalizeLinesFitsAWholeSelectionAsOneUndo()
        {
            var map = createTrailingVocalBeatmap();
            TypeBeatEditorOperations.RemoveWord(map, lineAt(map, 0), 0); // line 0 keeps a lead-in

            int changes = 0;
            map.TransactionEnded += () => changes++;

            Assert.That(TypeBeatEditorOperations.NormalizeLines(map, new[] { lineAt(map, 0), lineAt(map, 1) }), Is.EqualTo(2));
            Assert.That(changes, Is.EqualTo(1), "one undo step for the batch");
            Assert.That(lineAt(map, 0).Line.StartTime, Is.EqualTo(1900));
            Assert.That(lineAt(map, 1).Line.SingEndTime, Is.EqualTo(5500));
            Assert.That(lineAt(map, 2).Line.StartTime, Is.EqualTo(6000), "no neighbour is shifted");
            assertReloadStable(map);
        }

        [Test]
        public void NormalizeLinesCountsOnlyWhatChanged()
        {
            var map = createTrailingVocalBeatmap(); // line 0 already fits, line 1 carries the overhang
            Assert.That(TypeBeatEditorOperations.NormalizeLines(map, new[] { lineAt(map, 0), lineAt(map, 1) }), Is.EqualTo(1));
        }

        [Test]
        public void NormalizeLinesOnAFittedSelectionCostsNoUndo()
        {
            var map = createBeatmap();
            string before = encode(map);

            int changes = 0;
            map.TransactionEnded += () => changes++;

            Assert.That(TypeBeatEditorOperations.NormalizeLines(map, TypeBeatEditorOperations.OrderedLines(map)), Is.EqualTo(0));
            Assert.That(changes, Is.EqualTo(0), "nothing to do must not cost an undo press");
            Assert.That(encode(map), Is.EqualTo(before));
        }

        [Test]
        public void NormalizeLinesOnAnEmptySelectionIsANoOp()
        {
            var map = createBeatmap();
            string before = encode(map);
            Assert.That(TypeBeatEditorOperations.NormalizeLines(map, System.Array.Empty<TypeBeatHitObject>()), Is.EqualTo(0));
            Assert.That(encode(map), Is.EqualTo(before));
        }

        [Test]
        public void NormalizeLinesIsIdempotent()
        {
            var map = createTrailingVocalBeatmap();
            TypeBeatEditorOperations.RemoveWord(map, lineAt(map, 0), 0);

            Assert.That(TypeBeatEditorOperations.NormalizeLines(map, TypeBeatEditorOperations.OrderedLines(map)), Is.EqualTo(2));
            string first = encode(map);

            Assert.That(TypeBeatEditorOperations.NormalizeLines(map, TypeBeatEditorOperations.OrderedLines(map)), Is.EqualTo(0));
            Assert.That(encode(map), Is.EqualTo(first));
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

        private static EditorBeatmap createTrailingVocalBeatmap()
        {
            var beatmap = new Beatmap();
            beatmap.BeatmapInfo.Ruleset = new TypeBeatRuleset().RulesetInfo;
            beatmap.Metadata.Artist = "Op";
            beatmap.Metadata.Title = "Test";
            beatmap.Metadata.AudioFile = "audio.mp3";
            addLine(beatmap, 0, "alpha beta", 1000, 3000, 2800, (1000, 1800), (1900, 2800));
            addLine(beatmap, 1, "gamma delta", 3000, 6000, 5800, (3000, 4200), (4300, 5500));
            addLine(beatmap, 2, "omega", 6000, 8000, 7000, (6000, 7000));
            return new EditorBeatmap(beatmap);
        }

        private static EditorBeatmap createLastLineOverhangBeatmap()
        {
            var beatmap = new Beatmap();
            beatmap.BeatmapInfo.Ruleset = new TypeBeatRuleset().RulesetInfo;
            beatmap.Metadata.Artist = "Op";
            beatmap.Metadata.Title = "Test";
            beatmap.Metadata.AudioFile = "audio.mp3";
            addLine(beatmap, 0, "alpha beta", 1000, 3000, 2800, (1000, 1800), (1900, 2800));
            addLine(beatmap, 1, "gamma delta", 3000, 6000, 5500, (3000, 4200), (4300, 5500));
            addLine(beatmap, 2, "omega", 6000, 8000, 7500, (6000, 7000));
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
                Assert.That(actual[i].Line.StartTime, Is.EqualTo(expected[i].Line.StartTime).Within(1e-6), $"line {i} start");
                Assert.That(actual[i].Line.EndTime, Is.EqualTo(expected[i].Line.EndTime).Within(1e-6), $"line {i} end");
                Assert.That(actual[i].Line.SingEndTime, Is.EqualTo(expected[i].Line.SingEndTime).Within(1e-6), $"line {i} singEnd");
            }
        }
    }
}
