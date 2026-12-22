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
    /// Ripple word removal closes the slot a word occupied and pulls the rest of the LINE in;
    /// lift leaves it as a gap. The line's own bounds never move, and the last word's ripple is
    /// its lift. Fixture line 0: alpha [1000,2000], beta [2100,3000], gamma [3100,4500].
    /// </summary>
    [TestFixture]
    public class LineRippleWordsTest
    {
        [SetUp]
        public void SetUp() => LyricBeatmapDecoder.Register();

        [Test]
        public void RipplePullsTheRestOfTheLineIn()
        {
            var map = createBeatmap();
            Assert.That(TypeBeatEditorOperations.RippleRemoveWords(map, lineAt(map, 0), new[] { 0 }), Is.EqualTo(1));

            var line = lineAt(map, 0).Line;
            Assert.That(line.RawText, Is.EqualTo("beta gamma"));
            Assert.That((line.Units[0].StartTime, line.Units[0].EndTime), Is.EqualTo((1000d, 1900d)));
            Assert.That((line.Units[1].StartTime, line.Units[1].EndTime), Is.EqualTo((2000d, 3400d)));
            Assert.That(line.SingEndTime, Is.EqualTo(3400), "the sung end follows the new last word");
            Assert.That(line.StartTime, Is.EqualTo(1000), "the line's own bounds never move");
            Assert.That(line.EndTime, Is.EqualTo(5000));
            Assert.That(lineAt(map, 1).Line.StartTime, Is.EqualTo(5000), "the next line is untouched");
            assertReloadStable(map);
        }

        [Test]
        public void LiftLeavesTheWordsWhereTheyWere()
        {
            var map = createBeatmap();
            TypeBeatEditorOperations.RemoveWords(map, lineAt(map, 0), new[] { 0 });

            var line = lineAt(map, 0).Line;
            Assert.That((line.Units[0].StartTime, line.Units[0].EndTime), Is.EqualTo((2100d, 3000d)));
            Assert.That(line.SingEndTime, Is.EqualTo(4500));
        }

        [Test]
        public void TheLastWordsRippleIsItsLift()
        {
            var rippled = createBeatmap();
            var lifted = createBeatmap();
            TypeBeatEditorOperations.RippleRemoveWords(rippled, lineAt(rippled, 0), new[] { 2 });
            TypeBeatEditorOperations.RemoveWords(lifted, lineAt(lifted, 0), new[] { 2 });
            Assert.That(encode(rippled), Is.EqualTo(encode(lifted)));
        }

        [Test]
        public void SeveralRemovalsAccumulateTheirSlots()
        {
            var map = createBeatmap();
            Assert.That(TypeBeatEditorOperations.RippleRemoveWords(map, lineAt(map, 0), new[] { 0, 1 }), Is.EqualTo(2));

            var line = lineAt(map, 0).Line;
            Assert.That(line.RawText, Is.EqualTo("gamma"));
            Assert.That((line.Units[0].StartTime, line.Units[0].EndTime), Is.EqualTo((1000d, 2400d)));
            Assert.That(line.SingEndTime, Is.EqualTo(2400));
            assertReloadStable(map);
        }

        [Test]
        public void CarriesTheSubWordTimingOfTheWordsItPulls()
        {
            var map = createBeatmap();
            var line = lineAt(map, 0);
            var units = line.Line.Units.ToArray();
            units[2] = new TimedUnit
            {
                Text = units[2].Text,
                StartTime = units[2].StartTime,
                EndTime = units[2].EndTime,
                Source = TimingSource.Explicit,
                Confidence = 1,
                SyllableBoundaries = new[] { 3600d, 4100d },
            };
            line.Line = new LyricLine
            {
                RawText = line.Line.RawText,
                StartTime = line.Line.StartTime,
                EndTime = line.Line.EndTime,
                SingEndTime = line.Line.SingEndTime,
                Units = units,
            };
            foreach (var o in TypeBeatEditorOperations.OrderedLines(map))
                o.Granularity = TimingGranularity.Syllable;

            TypeBeatEditorOperations.RippleRemoveWords(map, line, new[] { 0 });

            var gamma = lineAt(map, 0).Line.Units[1];
            Assert.That((gamma.StartTime, gamma.EndTime), Is.EqualTo((2000d, 3400d)));
            Assert.That(gamma.SyllableBoundaries, Is.EqualTo(new[] { 2500d, 3000d }), "the dividers rode the shift");
            assertReloadStable(map);
        }

        [Test]
        public void IsOneUndoStep()
        {
            var map = createBeatmap();
            int changes = 0;
            map.TransactionEnded += () => changes++;
            TypeBeatEditorOperations.RippleRemoveWords(map, lineAt(map, 0), new[] { 0, 1 });
            Assert.That(changes, Is.EqualTo(1));
        }

        [Test]
        public void NothingToRemoveCostsNoUndo()
        {
            var map = createBeatmap();
            string before = encode(map);
            int changes = 0;
            map.TransactionEnded += () => changes++;

            Assert.That(TypeBeatEditorOperations.RippleRemoveWords(map, lineAt(map, 0), System.Array.Empty<int>()), Is.EqualTo(0));
            Assert.That(changes, Is.EqualTo(0));
            Assert.That(encode(map), Is.EqualTo(before));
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
            addLine(beatmap, 0, "alpha beta gamma", 1000, 5000, 4500, (1000, 2000), (2100, 3000), (3100, 4500));
            addLine(beatmap, 1, "omega", 5000, 8000, 7000, (5000, 7000));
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
