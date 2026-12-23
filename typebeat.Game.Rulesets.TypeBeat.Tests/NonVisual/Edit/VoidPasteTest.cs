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
    /// Pasting words into a VOID makes a line of their own at the caret: between two blocks, before
    /// the first, or after the last one's sung end (its derived tail is judging grace, not content).
    /// The run lands at its own size when the void holds it and is scaled to fill it when it does
    /// not. Inside a block this operation declines (Outcome OutsideLine) and the caller falls
    /// through to the ordinary word paste.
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
            var added = TypeBeatEditorOperations.PasteWordsAsNewLine(map, 3500, payload(), out var result);
            Assert.That(added, Is.Not.Null);
            Assert.That(result.Landed, Is.True);

            var lines = TypeBeatEditorOperations.OrderedLines(map);
            Assert.That(lines, Has.Count.EqualTo(3));
            Assert.That(lines.Select(o => o.Line.RawText), Is.EqualTo(new[] { "alpha beta", "cop ied", "next" }));
            Assert.That(lines[1].Line.StartTime, Is.EqualTo(3500));
            Assert.That(lines[1].Line.Units.Select(u => (u.StartTime, u.EndTime)),
                Is.EqualTo(new[] { (3500d, 3900d), (3900d, 4400d) }), "the copied size, room to spare");
            Assert.That(lines[1].Line.SingEndTime, Is.EqualTo(4400));
            Assert.That(lines[0].Line.EndTime, Is.EqualTo(3500), "the predecessor's window closes on the new line");
            Assert.That(lines[1].Line.EndTime, Is.EqualTo(5000), "and the new line runs to the next one's start");
            Assert.That(lines[2].Line.StartTime, Is.EqualTo(5000), "nothing after the void moved");
            Assert.That(lines.Select(o => o.LineIndex), Is.EqualTo(new[] { 0, 1, 2 }));
            assertReloadStable(map);
        }

        [Test]
        public void WordsPastedAfterTheLastBlocksSungEndBecomeANewLastLine()
        {
            var map = createBeatmap(); // last line [5000..8000] sung to 7000; caret at 9000 is past its sung end
            Assert.That(TypeBeatEditorOperations.PasteWordsAsNewLine(map, 9000, payload(), out var result), Is.Not.Null);
            Assert.That(result.Landed, Is.True);

            var lines = TypeBeatEditorOperations.OrderedLines(map);
            Assert.That(lines, Has.Count.EqualTo(3));
            Assert.That(lines[2].Line.StartTime, Is.EqualTo(9000));
            Assert.That(lines[2].Line.Units.Select(u => (u.StartTime, u.EndTime)),
                Is.EqualTo(new[] { (9000d, 9400d), (9400d, 9900d) }));
            Assert.That(lines[1].Line.EndTime, Is.EqualTo(9000), "the old last line's window closes on the new one");
            assertReloadStable(map);
        }

        [Test]
        public void APastePastTheLastBlockScalesToTheRoomTheTrackLeaves()
        {
            var map = createBeatmap();
            TypeBeatEditorOperations.SetTrackLengthSource(map, () => 9500); // room 500 for a 900-long run
            Assert.That(TypeBeatEditorOperations.PasteWordsAsNewLine(map, 9000, payload(), out _), Is.Not.Null);

            var units = TypeBeatEditorOperations.OrderedLines(map)[^1].Line.Units;
            Assert.That(units[0].EndTime - units[0].StartTime, Is.EqualTo(400 * 500.0 / 900).Within(1e-6), "scaled in proportion");
            Assert.That(units[^1].EndTime, Is.EqualTo(9500).Within(1e-6), "and fills exactly the room there is");
        }

        [Test]
        public void APasteBeforeTheFirstBlockKeepsTheCopiedSizeWhenRoomAllows()
        {
            var map = createBeatmap();
            Assert.That(TypeBeatEditorOperations.PasteWordsAsNewLine(map, 0, payload(), out _), Is.Not.Null);

            var lines = TypeBeatEditorOperations.OrderedLines(map);
            Assert.That(lines[0].Line.Units.Select(u => (u.StartTime, u.EndTime)),
                Is.EqualTo(new[] { (0d, 400d), (400d, 900d) }), "original size, not stretched to the next block");
            Assert.That(lines[0].Line.SingEndTime, Is.EqualTo(900));
            Assert.That(lines[1].Line.StartTime, Is.EqualTo(1000), "the first block never moved");
            assertReloadStable(map);
        }

        [Test]
        public void ACaretInsideABlockIsNotAVoid()
        {
            var map = createBeatmap();
            string before = encode(map);
            Assert.That(TypeBeatEditorOperations.PasteWordsAsNewLine(map, 2000, payload(), out var result), Is.Null);
            Assert.That(result.Outcome, Is.EqualTo(WordPasteOutcome.OutsideLine), "the caller falls through to the word paste");
            Assert.That(encode(map), Is.EqualTo(before));
        }

        [Test]
        public void AGapTooShortForTheRunRefuses()
        {
            var map = createBeatmap();
            string before = encode(map);
            Assert.That(TypeBeatEditorOperations.PasteWordsAsNewLine(map, 4995, payload(), out var result), Is.Null, "5 ms of gap, two words");
            Assert.That(result.Outcome, Is.EqualTo(WordPasteOutcome.InsertNoRoom));
            Assert.That(encode(map), Is.EqualTo(before));
        }

        [Test]
        public void ACaretTooCloseToTheNextLineRefuses()
        {
            var map = createBeatmap();
            string before = encode(map);
            Assert.That(TypeBeatEditorOperations.PasteWordsAsNewLine(map, 4980, payload(), out var result), Is.Null, "AddLine collides with the next start");
            Assert.That(result.Outcome, Is.EqualTo(WordPasteOutcome.InsertNoRoom));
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

        /// <summary>Line 0 [1000..5000] sung to 3000 (void 3000..5000), line 1 [5000..8000] sung to 7000.</summary>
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
