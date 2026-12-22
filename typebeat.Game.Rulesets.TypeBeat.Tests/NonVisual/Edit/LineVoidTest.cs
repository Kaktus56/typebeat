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
    /// A void is the silence between two line BLOCKS, and closing it moves only what follows:
    /// rigidly, by exactly its width, with the boundary invariant and the reload derivation intact.
    /// Fixture voids: [2800, 3000] after line 0, [5500, 6000] after line 1.
    /// </summary>
    [TestFixture]
    public class LineVoidTest
    {
        [SetUp]
        public void SetUp() => LyricBeatmapDecoder.Register();

        [Test]
        public void AVoidIsFoundBetweenBlocks()
        {
            var map = createBeatmap();
            Assert.That(TypeBeatEditorOperations.LineVoidAt(map, 2900), Is.EqualTo(new LineVoid(0, 2800, 3000)));
            Assert.That(TypeBeatEditorOperations.LineVoidAt(map, 5700), Is.EqualTo(new LineVoid(1, 5500, 6000)));
        }

        [Test]
        public void InsideABlockThereIsNoVoid()
        {
            var map = createBeatmap();
            Assert.That(TypeBeatEditorOperations.LineVoidAt(map, 1500), Is.Null);
            Assert.That(TypeBeatEditorOperations.LineVoidAt(map, 3500), Is.Null);
        }

        [Test]
        public void PastTheLastLineThereIsNoVoid()
            => Assert.That(TypeBeatEditorOperations.LineVoidAt(createBeatmap(), 9000), Is.Null);

        [Test]
        public void ClosingAVoidMovesOnlyWhatFollows()
        {
            var map = createBeatmap();
            Assert.That(TypeBeatEditorOperations.CloseLineVoidAt(map, 2900), Is.True);

            Assert.That(lineAt(map, 0).Line.StartTime, Is.EqualTo(1000));
            Assert.That(lineAt(map, 0).Line.SingEndTime, Is.EqualTo(2800));
            Assert.That(lineAt(map, 0).Line.EndTime, Is.EqualTo(2800), "the window ends where the vocals do");
            Assert.That(lineAt(map, 1).Line.StartTime, Is.EqualTo(2800));
            Assert.That(lineAt(map, 1).Line.SingEndTime, Is.EqualTo(5300));
            Assert.That(lineAt(map, 2).Line.StartTime, Is.EqualTo(5800));
            Assert.That(lineAt(map, 1).StartTime, Is.EqualTo(2800), "the hit object mirror follows");
        }

        [Test]
        public void ClosingAVoidKeepsEveryWordSpan()
        {
            var map = createBeatmap();
            var widths = TypeBeatEditorOperations.OrderedLines(map)
                              .SelectMany(o => o.Line.Units).Select(u => u.EndTime - u.StartTime).ToArray();

            TypeBeatEditorOperations.CloseLineVoidAt(map, 2900);

            Assert.That(TypeBeatEditorOperations.OrderedLines(map)
                        .SelectMany(o => o.Line.Units).Select(u => u.EndTime - u.StartTime), Is.EqualTo(widths));
            Assert.That(lineAt(map, 1).Line.Units[0].StartTime, Is.EqualTo(2800));
            Assert.That(lineAt(map, 1).Line.Units[0].EndTime, Is.EqualTo(4000));
        }

        [Test]
        public void ClosingTheSecondVoidLeavesTheFirstAlone()
        {
            var map = createBeatmap();
            TypeBeatEditorOperations.CloseLineVoidAt(map, 5700);

            Assert.That(lineAt(map, 0).Line.EndTime, Is.EqualTo(3000));
            Assert.That(lineAt(map, 1).Line.StartTime, Is.EqualTo(3000));
            Assert.That(lineAt(map, 1).Line.EndTime, Is.EqualTo(5500));
            Assert.That(lineAt(map, 2).Line.StartTime, Is.EqualTo(5500));
            Assert.That(TypeBeatEditorOperations.LineVoidAt(map, 2900), Is.Not.Null, "the earlier void survives");
        }

        [Test]
        public void ClosingAVoidIsOneUndoStep()
        {
            var map = createBeatmap();
            int changes = 0;
            map.TransactionEnded += () => changes++;
            TypeBeatEditorOperations.CloseLineVoidAt(map, 2900);
            Assert.That(changes, Is.EqualTo(1));
        }

        [Test]
        public void ClosingAVoidIsIdempotent()
        {
            var map = createBeatmap();
            TypeBeatEditorOperations.CloseLineVoidAt(map, 2900);
            string first = encode(map);
            Assert.That(TypeBeatEditorOperations.CloseLineVoidAt(map, 2900), Is.False, "the caret is inside a block now");
            Assert.That(encode(map), Is.EqualTo(first));
        }

        [Test]
        public void ClosingAVoidIsReloadStable()
        {
            var map = createBeatmap();
            TypeBeatEditorOperations.CloseLineVoidAt(map, 2900);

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
    }
}
