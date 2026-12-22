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
    /// Ripple delete closes the slot a line occupied (its block plus its trailing void) and pulls
    /// every later block earlier by it; lift leaves the followers where they were. The predecessor
    /// is untouched by a ripple, the last line's ripple is its lift, and the whole batch is one undo.
    /// Fixture: [1000..3000], [3000..6000], [6000..9000], [9000..11000].
    /// </summary>
    [TestFixture]
    public class LineRippleDeleteTest
    {
        [SetUp]
        public void SetUp() => LyricBeatmapDecoder.Register();

        [Test]
        public void RipplePullsEveryFollowerEarlierByTheSlot()
        {
            var map = createBeatmap();
            Assert.That(TypeBeatEditorOperations.RippleDeleteLines(map, new[] { lineAt(map, 1) }), Is.EqualTo(1));

            Assert.That(TypeBeatEditorOperations.OrderedLines(map), Has.Count.EqualTo(3));
            Assert.That(lineAt(map, 1).Line.StartTime, Is.EqualTo(3000));
            Assert.That(lineAt(map, 1).Line.SingEndTime, Is.EqualTo(4000));
            Assert.That(lineAt(map, 1).Line.EndTime, Is.EqualTo(6000));
            Assert.That(lineAt(map, 1).StartTime, Is.EqualTo(3000), "the hit object mirror follows");
            Assert.That(lineAt(map, 2).Line.StartTime, Is.EqualTo(6000));
        }

        [Test]
        public void RippleLeavesThePredecessorAndItsVoidAlone()
        {
            var map = createBeatmap();
            var widths = TypeBeatEditorOperations.OrderedLines(map).Skip(2)
                              .SelectMany(o => o.Line.Units).Select(u => u.EndTime - u.StartTime).ToArray();

            TypeBeatEditorOperations.RippleDeleteLines(map, new[] { lineAt(map, 1) });

            Assert.That(lineAt(map, 0).Line.StartTime, Is.EqualTo(1000));
            Assert.That(lineAt(map, 0).Line.SingEndTime, Is.EqualTo(2800));
            Assert.That(lineAt(map, 0).Line.EndTime, Is.EqualTo(3000), "the void before the removed line stays");
            Assert.That(TypeBeatEditorOperations.OrderedLines(map).Skip(1)
                        .SelectMany(o => o.Line.Units).Select(u => u.EndTime - u.StartTime), Is.EqualTo(widths));
        }

        [Test]
        public void SeveralRemovalsAccumulateTheirSlots()
        {
            var map = createBeatmap();
            Assert.That(TypeBeatEditorOperations.RippleDeleteLines(map, new[] { lineAt(map, 1), lineAt(map, 2) }), Is.EqualTo(2));

            Assert.That(TypeBeatEditorOperations.OrderedLines(map), Has.Count.EqualTo(2));
            Assert.That(lineAt(map, 1).Line.StartTime, Is.EqualTo(3000), "9000 - 3000 - 3000");
            Assert.That(lineAt(map, 1).Line.SingEndTime, Is.EqualTo(4000));
        }

        [Test]
        public void TheLastLinesRippleIsItsLift()
        {
            var map = createBeatmap();
            Assert.That(TypeBeatEditorOperations.RippleDeleteLines(map, new[] { lineAt(map, 3) }), Is.EqualTo(1));

            // The survivor becomes last: its inherited window caps at singEnd + tail (7000 + 3000).
            Assert.That(lineAt(map, 2).Line.EndTime, Is.EqualTo(10000));
            assertReloadStable(map);
        }

        [Test]
        public void TheFirstLinesRippleKeepsTheLeadingSilence()
        {
            var map = createBeatmap();
            TypeBeatEditorOperations.RippleDeleteLines(map, new[] { lineAt(map, 0) });
            Assert.That(lineAt(map, 0).Line.StartTime, Is.EqualTo(1000), "the map still starts where the removed line did");
            assertReloadStable(map);
        }

        [Test]
        public void RippleIsOneUndoStep()
        {
            var map = createBeatmap();
            int changes = 0;
            map.TransactionEnded += () => changes++;
            TypeBeatEditorOperations.RippleDeleteLines(map, new[] { lineAt(map, 1), lineAt(map, 2) });
            Assert.That(changes, Is.EqualTo(1));
        }

        [Test]
        public void RippleIsReloadStable()
        {
            var map = createBeatmap();
            TypeBeatEditorOperations.RippleDeleteLines(map, new[] { lineAt(map, 1) });
            assertReloadStable(map);
        }

        [Test]
        public void NothingToRemoveCostsNoUndo()
        {
            var map = createBeatmap();
            string before = encode(map);
            int changes = 0;
            map.TransactionEnded += () => changes++;

            Assert.That(TypeBeatEditorOperations.RippleDeleteLines(map, System.Array.Empty<TypeBeatHitObject>()), Is.EqualTo(0));
            Assert.That(TypeBeatEditorOperations.RippleDeleteLines(map, new[] { lineAt(createBeatmap(), 0) }), Is.EqualTo(0));
            Assert.That(changes, Is.EqualTo(0));
            Assert.That(encode(map), Is.EqualTo(before));
        }

        [Test]
        public void LiftLeavesTheFollowersWhereTheyWere()
        {
            var map = createBeatmap();
            TypeBeatEditorOperations.DeleteLines(map, new[] { lineAt(map, 1) });

            Assert.That(lineAt(map, 1).Line.StartTime, Is.EqualTo(6000), "lift moves nothing");
            Assert.That(lineAt(map, 0).Line.EndTime, Is.EqualTo(6000), "the predecessor inherits the freed window");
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
            addLine(beatmap, 2, "omega", 6000, 9000, 7000, (6000, 7000));
            addLine(beatmap, 3, "tail piece", 9000, 11000, 10000, (9000, 9500), (9600, 10000));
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
