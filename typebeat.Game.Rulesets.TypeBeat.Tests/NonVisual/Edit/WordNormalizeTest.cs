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
    /// Word normalize repairs gross outliers against the line's own pace and leaves plausible
    /// singing alone. A word's start never moves, its growth stops at the next word (or the line's
    /// end), and its authored syllables and rests set a floor the repair may not cross.
    /// </summary>
    [TestFixture]
    public class WordNormalizeTest
    {
        [SetUp]
        public void SetUp() => LyricBeatmapDecoder.Register();

        [Test]
        public void ALongBlockOnAShortWordShrinks()
        {
            var map = createBeatmap(); // alpha 1000/5ch, beta 1000/4ch, "a" 3000/1ch
            Assert.That(TypeBeatEditorOperations.NormalizeWords(map, lineAt(map, 0), new[] { 2 }), Is.EqualTo(1));

            var a = lineAt(map, 0).Line.Units[2];
            Assert.That(a.StartTime, Is.EqualTo(3000), "the onset is evidence and never moves");
            Assert.That(a.EndTime, Is.EqualTo(3000 + 2000.0 / 9).Within(1e-6));
            assertReloadStable(map);
        }

        [Test]
        public void ASqueezedLongWordGrows()
        {
            var map = createSqueezedBeatmap();
            Assert.That(TypeBeatEditorOperations.NormalizeWords(map, lineAt(map, 0), new[] { 1 }), Is.EqualTo(1));

            var word = lineAt(map, 0).Line.Units[1];
            Assert.That(word.StartTime, Is.EqualTo(1100));
            Assert.That(word.EndTime, Is.EqualTo(2400), "13 characters at the neighbour's 100 ms/char");
            assertReloadStable(map);
        }

        [Test]
        public void GrowthStopsAtTheLineEnd()
        {
            var map = createWalledBeatmap(); // "b" squeezed, 50 ms of tail before the line's end
            Assert.That(TypeBeatEditorOperations.NormalizeWords(map, lineAt(map, 0), new[] { 1 }), Is.EqualTo(1));
            Assert.That(lineAt(map, 0).Line.Units[1].EndTime, Is.EqualTo(2050), "clamped by the ops, not pushed past");
            Assert.That(lineAt(map, 1).Line.StartTime, Is.EqualTo(2050), "the next line never moves");
        }

        [Test]
        public void PlausibleWordsAreLeftAlone()
        {
            // Both words at 200 ms/char, so neither is an outlier against the other.
            var map = createPlausibleBeatmap();
            string before = encode(map);

            int changes = 0;
            map.TransactionEnded += () => changes++;

            Assert.That(TypeBeatEditorOperations.NormalizeWords(map, lineAt(map, 0), new[] { 0, 1 }), Is.EqualTo(0));
            Assert.That(changes, Is.EqualTo(0), "nothing to repair costs no undo press");
            Assert.That(encode(map), Is.EqualTo(before));
        }

        [Test]
        public void SubdivisionsSetAFloor()
        {
            var map = createSubdividedBeatmap(); // "ab" with four dividers, 10 ms wide
            Assert.That(TypeBeatEditorOperations.NormalizeWords(map, lineAt(map, 0), new[] { 1 }), Is.EqualTo(1));

            var word = lineAt(map, 0).Line.Units[1];
            Assert.That(word.EndTime - word.StartTime, Is.GreaterThanOrEqualTo(5 * TypeBeatEditorOperations.MIN_SYLLABLE_MS));
            Assert.That(word.SyllableBoundaries, Has.Count.EqualTo(4), "the dividers survive the repair");
        }

        [Test]
        public void AnAuthoredRestSetsAFloor()
        {
            var map = createRestBeatmap();
            Assert.That(TypeBeatEditorOperations.NormalizeWords(map, lineAt(map, 0), new[] { 0 }), Is.EqualTo(1));

            var word = lineAt(map, 0).Line.Units[0];
            Assert.That(word.EndTime, Is.EqualTo(1620).Within(1e-6), "the last breath plus a character");
            Assert.That(word.Pauses, Has.Count.EqualTo(1), "the breath was not dropped");
        }

        [Test]
        public void AHeldWordIsSkipped()
        {
            var map = createBeatmap();
            var line = lineAt(map, 0);
            var units = line.Line.Units.ToArray();
            units[2] = units[2].WithObjects(units[2].Objects with { Holds = new[] { new WordHold(0, 3000, 5900) } });
            setUnits(line, units);

            Assert.That(TypeBeatEditorOperations.NormalizeWords(map, line, new[] { 2 }), Is.EqualTo(0), "a hold is duration evidence");
        }

        [Test]
        public void ALineGranularityMapIsRefused()
        {
            var map = createBeatmap();
            foreach (var o in TypeBeatEditorOperations.OrderedLines(map))
                o.Granularity = TimingGranularity.Line;

            Assert.That(TypeBeatEditorOperations.NormalizeWords(map, lineAt(map, 0), new[] { 2 }), Is.EqualTo(0));
        }

        [Test]
        public void IsOneUndoStep()
        {
            var map = createSqueezedBeatmap();
            int changes = 0;
            map.TransactionEnded += () => changes++;
            TypeBeatEditorOperations.NormalizeWords(map, lineAt(map, 0), new[] { 1 });
            Assert.That(changes, Is.EqualTo(1));
        }

        [Test]
        public void NothingSelectedIsANoOp()
        {
            var map = createBeatmap();
            string before = encode(map);
            Assert.That(TypeBeatEditorOperations.NormalizeWords(map, lineAt(map, 0), System.Array.Empty<int>()), Is.EqualTo(0));
            Assert.That(encode(map), Is.EqualTo(before));
        }

        [Test]
        public void DividersScaleWithTheWordOnAShrink()
        {
            var map = build("longword a", 1000, 8000, 7100, (1000, 7000), (7000, 7100));
            subdivideFirst(map, 2500, 4000, 5500);

            Assert.That(TypeBeatEditorOperations.NormalizeWords(map, lineAt(map, 0), new[] { 0 }), Is.EqualTo(1));
            var word = lineAt(map, 0).Line.Units[0];
            Assert.That((word.StartTime, word.EndTime), Is.EqualTo((1000d, 1800d)));
            Assert.That(word.SyllableBoundaries, Is.EqualTo(new[] { 1200d, 1400d, 1600d }).Within(1e-6),
                "the dividers kept their relative places, none dropped");
        }

        [Test]
        public void DividersScaleWithTheWordOnAGrow()
        {
            var map = build("a longword", 1000, 8000, 1200, (1000, 1100), (1100, 1200));
            var line = lineAt(map, 0);
            var units = line.Line.Units.ToArray();
            units[1] = new TimedUnit
            {
                Text = units[1].Text,
                StartTime = 1100,
                EndTime = 1200,
                Source = TimingSource.Explicit,
                Confidence = 1,
                SyllableBoundaries = new[] { 1125d, 1150, 1175 },
            };
            setUnits(line, units);
            foreach (var o in TypeBeatEditorOperations.OrderedLines(map))
                o.Granularity = TimingGranularity.Syllable;

            Assert.That(TypeBeatEditorOperations.NormalizeWords(map, line, new[] { 1 }), Is.EqualTo(1));
            var word = lineAt(map, 0).Line.Units[1];
            Assert.That((word.StartTime, word.EndTime), Is.EqualTo((1100d, 1900d)));
            Assert.That(word.SyllableBoundaries, Is.EqualTo(new[] { 1300d, 1500d, 1700d }).Within(1e-6),
                "spread over the new span, not bunched at its head");
        }

        [Test]
        public void RestsScaleWithTheWord()
        {
            var map = createRestBeatmap();
            Assert.That(TypeBeatEditorOperations.NormalizeWords(map, lineAt(map, 0), new[] { 0 }), Is.EqualTo(1));
            var word = lineAt(map, 0).Line.Units[0];
            Assert.That(word.Pauses, Has.Count.EqualTo(1));
            Assert.That(word.Pauses[0].StartTime, Is.EqualTo(1000 + 500 * 620.0 / 3000).Within(1e-6));
            Assert.That(word.Pauses[0].EndTime, Is.EqualTo(1124d).Within(1e-6));
        }

        [Test]
        public void UnevenDividersAreEvenedOutOnAShrink()
        {
            // Dividers at 1100/4000/6000 of [1000,8000]: a 100 ms head gap and two long ones.
            var map = build("abcdefgh a", 1000, 9000, 8100, (1000, 8000), (8000, 8100));
            subdivideFirst(map, 1100, 4000, 6000);

            Assert.That(TypeBeatEditorOperations.NormalizeWords(map, lineAt(map, 0), new[] { 0 }), Is.EqualTo(1));
            var word = lineAt(map, 0).Line.Units[0];
            Assert.That(word.EndTime, Is.EqualTo(1800d).Within(1e-6), "8 characters at the neighbour's 100 ms/char");
            Assert.That(word.SyllableBoundaries, Is.EqualTo(new[] { 1200d, 1400d, 1600d }).Within(1e-6),
                "four equal segments, not the old uneven places rescaled");
        }

        [Test]
        public void DividersBunchedAtTheHeadAreSpreadOverTheNewSpan()
        {
            var map = build("a abcdefgh", 1000, 9000, 1200, (1000, 1100), (1100, 1200));
            var line = lineAt(map, 0);
            var units = line.Line.Units.ToArray();
            units[1] = new TimedUnit
            {
                Text = units[1].Text,
                StartTime = 1100,
                EndTime = 1200,
                Source = TimingSource.Explicit,
                Confidence = 1,
                SyllableBoundaries = new[] { 1110d, 1120, 1130 },
            };
            setUnits(line, units);
            foreach (var o in TypeBeatEditorOperations.OrderedLines(map))
                o.Granularity = TimingGranularity.Syllable;

            Assert.That(TypeBeatEditorOperations.NormalizeWords(map, line, new[] { 1 }), Is.EqualTo(1));
            var word = lineAt(map, 0).Line.Units[1];
            Assert.That((word.StartTime, word.EndTime), Is.EqualTo((1100d, 1900d)));
            Assert.That(word.SyllableBoundaries, Is.EqualTo(new[] { 1300d, 1500d, 1700d }).Within(1e-6),
                "spread over the whole span, not left bunched at its head");
        }

        [Test]
        public void ADividerAnEdgeDragAteComesBackFromTheWordText()
        {
            // "kukushka" is three syllables to the syllabifier; the drag left one divider of two.
            var map = build("a kukushka", 1000, 5000, 1200, (1000, 1100), (1100, 1200));
            var line = lineAt(map, 0);
            var units = line.Line.Units.ToArray();
            units[1] = new TimedUnit
            {
                Text = units[1].Text,
                StartTime = 1100,
                EndTime = 1200,
                Source = TimingSource.Explicit,
                Confidence = 1,
                SyllableBoundaries = new[] { 1150d },
            };
            setUnits(line, units);
            foreach (var o in TypeBeatEditorOperations.OrderedLines(map))
                o.Granularity = TimingGranularity.Syllable;

            Assert.That(TypeBeatEditorOperations.NormalizeWords(map, line, new[] { 1 }), Is.EqualTo(1));
            var word = lineAt(map, 0).Line.Units[1];
            Assert.That((word.StartTime, word.EndTime), Is.EqualTo((1100d, 1900d)));
            Assert.That(word.SyllableBoundaries, Has.Count.EqualTo(2), "the text's three segments came back");
            Assert.That(word.SyllableBoundaries[0], Is.EqualTo(1100 + 800.0 / 3).Within(1e-6));
            Assert.That(word.SyllableBoundaries[1], Is.EqualTo(1100 + 1600.0 / 3).Within(1e-6));
            assertReloadStable(map);
        }

        [Test]
        public void APlainWordIsNeverSubdividedByNormalize()
        {
            var map = build("a alpha", 1000, 5000, 1150, (1000, 1100), (1100, 1150));
            Assert.That(TypeBeatEditorOperations.NormalizeWords(map, lineAt(map, 0), new[] { 1 }), Is.EqualTo(1));
            var word = lineAt(map, 0).Line.Units[1];
            Assert.That((word.StartTime, word.EndTime), Is.EqualTo((1100d, 1600d)));
            Assert.That(word.SyllableBoundaries, Is.Empty, "a subdivision is the D gesture, not normalize's");
            assertReloadStable(map);
        }

        /// <summary>Gives the first word of line 0 these dividers, on a Syllable map (what the encoder persists).</summary>
        private static void subdivideFirst(EditorBeatmap map, params double[] boundaries)
        {
            var line = lineAt(map, 0);
            var units = line.Line.Units.ToArray();
            units[0] = new TimedUnit
            {
                Text = units[0].Text,
                StartTime = units[0].StartTime,
                EndTime = units[0].EndTime,
                Source = TimingSource.Explicit,
                Confidence = 1,
                SyllableBoundaries = boundaries,
            };
            setUnits(line, units);
            foreach (var o in TypeBeatEditorOperations.OrderedLines(map))
                o.Granularity = TimingGranularity.Syllable;
        }

        private static void setUnits(TypeBeatHitObject hitObject, TimedUnit[] units)
        {
            var line = hitObject.Line;
            hitObject.Line = new LyricLine
            {
                RawText = line.RawText,
                StartTime = line.StartTime,
                EndTime = line.EndTime,
                SingEndTime = line.SingEndTime,
                Units = units,
            };
        }

        private static TypeBeatHitObject lineAt(EditorBeatmap map, int index)
            => TypeBeatEditorOperations.OrderedLines(map)[index];

        private static EditorBeatmap createBeatmap()
            => build("alpha beta a", 1000, 7000, 6000, (1000, 2000), (2000, 3000), (3000, 6000));

        private static EditorBeatmap createPlausibleBeatmap()
            => build("alpha beta", 1000, 4000, 2800, (1000, 2000), (2000, 2800));

        private static EditorBeatmap createSqueezedBeatmap()
            => build("a nenapisannykh", 1000, 5000, 1150, (1000, 1100), (1100, 1150));

        private static EditorBeatmap createWalledBeatmap()
            => build("alpha b", 1000, 2050, 2010, (1000, 2000), (2000, 2010));

        private static EditorBeatmap createSubdividedBeatmap()
        {
            var map = build("cdefghij ab", 1000, 3000, 1090, (1000, 1080), (1080, 1090));
            var line = lineAt(map, 0);
            var units = line.Line.Units.ToArray();
            units[1] = new TimedUnit
            {
                Text = units[1].Text,
                StartTime = 1080,
                EndTime = 1090,
                Source = TimingSource.Explicit,
                Confidence = 1,
                SyllableBoundaries = new[] { 1082.0, 1084, 1086, 1088 },
            };
            setUnits(line, units);
            foreach (var o in TypeBeatEditorOperations.OrderedLines(map))
                o.Granularity = TimingGranularity.Syllable;
            return map;
        }

        private static EditorBeatmap createRestBeatmap()
        {
            var map = build("abc defghijklmnop", 1000, 5000, 4130, (1000, 4000), (4000, 4130));
            var line = lineAt(map, 0);
            var units = line.Line.Units.ToArray();
            units[0] = new TimedUnit
            {
                Text = units[0].Text,
                StartTime = 1000,
                EndTime = 4000,
                Source = TimingSource.Explicit,
                Confidence = 1,
                Pauses = new[] { new WordPause(1500, 1600, 1) },
            };
            setUnits(line, units);
            return map;
        }

        /// <summary>
        /// The line under test plus a following line at its end, so it is INTERIOR and its tail wall
        /// is its own EndTime. params rather than a tuple-of-array: a nested array literal would infer
        /// (double,int)[] from mixed literals and refuse to convert.
        /// </summary>
        private static EditorBeatmap build(string text, double start, double end, double singEnd, params (double s, double e)[] words)
        {
            var beatmap = new Beatmap();
            beatmap.BeatmapInfo.Ruleset = new TypeBeatRuleset().RulesetInfo;
            beatmap.Metadata.Artist = "Op";
            beatmap.Metadata.Title = "Test";
            beatmap.Metadata.AudioFile = "audio.mp3";
            addLine(beatmap, 0, text, start, end, singEnd, words);
            addLine(beatmap, 1, "next", end, end + 2000, end + 1000, (end, end + 1000));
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
