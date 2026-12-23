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
    /// Pasting words into a VOID makes a line of their own at the caret: the gap between two blocks
    /// is empty space, not the tail of the block before it. Inside a block, or with no room, the
    /// paste is refused and nothing moves.
    /// </summary>
    [TestFixture]
    public class VoidPasteTest
    {
        [SetUp]
        public void SetUp() => LyricBeatmapDecoder.Register();

        [Test]
        public void WordsPastedIntoAVoidBecomeALineOfTheirOwn()
        {
            var map = createBeatmap(); // void (3000, 5000) between the two lines
            Assert.That(TypeBeatEditorOperations.PasteWordsAsNewLine(map, 3500, payload()), Is.Not.Null);

            var lines = TypeBeatEditorOperations.OrderedLines(map);
            Assert.That(lines, Has.Count.EqualTo(3));
            Assert.That(lines.Select(o => o.Line.RawText), Is.EqualTo(new[] { "alpha beta", "cop ied", "next" }));
            Assert.That(lines[1].Line.StartTime, Is.EqualTo(3500));
            Assert.That(lines[1].Line.Units.Select(u => (u.StartTime, u.EndTime)),
                Is.EqualTo(new[] { (3500d, 3900d), (3900d, 4400d) }));
            Assert.That(lines[1].Line.SingEndTime, Is.EqualTo(4400));
            Assert.That(lines[0].Line.EndTime, Is.EqualTo(3500), "the predecessor's window closes on the new line");
            Assert.That(lines[1].Line.EndTime, Is.EqualTo(5000), "and the new line runs to the next one's start");
            Assert.That(lines[2].Line.StartTime, Is.EqualTo(5000), "nothing after the void moved");
            Assert.That(lines.Select(o => o.LineIndex), Is.EqualTo(new[] { 0, 1, 2 }));
            assertReloadStable(map);
        }

        [Test]
        public void APasteInsideABlockIsNotThisOperation()
        {
            var map = createBeatmap();
            string before = encode(map);
            Assert.That(TypeBeatEditorOperations.PasteWordsAsNewLine(map, 2000, payload()), Is.Null);
            Assert.That(encode(map), Is.EqualTo(before));
        }

        [Test]
        public void AGapTooShortForTheRunRefuses()
        {
            var map = createBeatmap();
            string before = encode(map);
            Assert.That(TypeBeatEditorOperations.PasteWordsAsNewLine(map, 4995, payload()), Is.Null, "5 ms of gap, two words");
            Assert.That(encode(map), Is.EqualTo(before));
        }

        [Test]
        public void ACaretTooCloseToTheNextLineRefuses()
        {
            var map = createBeatmap();
            string before = encode(map);
            Assert.That(TypeBeatEditorOperations.PasteWordsAsNewLine(map, 4980, payload()), Is.Null, "AddLine collides with the next start");
            Assert.That(encode(map), Is.EqualTo(before));
        }

        private static LyricTimingClipboard.UnitTimingsPayload payload() => new LyricTimingClipboard.UnitTimingsPayload
        {
            Units =
            {
                new LyricTimingClipboard.UnitSpan { Start = 0, End = 400, Chars = 3, Text = "cop" },
                new LyricTimingClipboard.UnitSpan { Start = 400, End = 900, Chars = 3, Text = "ied" },
            },
        };

        private static EditorBeatmap createBeatmap()
        {
            var beatmap = new Beatmap();
            beatmap.BeatmapInfo.Ruleset = new TypeBeatRuleset().RulesetInfo;
            beatmap.Metadata.Artist = "Op";
            beatmap.Metadata.Title = "Test";
            beatmap.Metadata.AudioFile = "audio.mp3";
            addLine(beatmap, 0, "alpha beta", 1000, 5000, 3000, (1000, 2000), (2000, 3000));
            addLine(beatmap, 1, "next", 5000, 8000, 7000, (5000, 7000));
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

        private static TypeBeatHitObject lineAt(EditorBeatmap map, int index)
            => TypeBeatEditorOperations.OrderedLines(map)[index];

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
