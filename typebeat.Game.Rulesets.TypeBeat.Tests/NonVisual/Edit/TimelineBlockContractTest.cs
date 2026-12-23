// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.


using System.Linq;
using NUnit.Framework;
using typebeat.Game.Beatmaps;
using typebeat.Game.Rulesets.Objects;
using typebeat.Game.Rulesets.TypeBeat.Beatmaps;
using typebeat.Game.Rulesets.TypeBeat.Edit;
using typebeat.Game.Rulesets.TypeBeat.Objects;
using typebeat.Game.Screens.Edit;

namespace typebeat.Game.Rulesets.TypeBeat.Tests.NonVisual.Edit
{
    /// <summary>
    /// What the summary timeline is allowed to draw: the line's SUNG span, never the judging window
    /// (which carries the seal grace on top), so the gaps between blocks stay the instrumental
    /// silences the mapper reads.
    /// </summary>
    [TestFixture]
    public class TimelineBlockContractTest
    {
        [SetUp]
        public void SetUp() => LyricBeatmapDecoder.Register();

        [Test]
        public void TheBlockIsTheSungSpanNotTheJudgingWindow()
        {
            var map = createBeatmap();
            var line = TypeBeatEditorOperations.OrderedLines(map)[0];
            var block = (ITimelineBlock)line;

            Assert.That(block.BlockStartTime, Is.EqualTo(line.Line.StartTime));
            Assert.That(block.BlockEndTime, Is.EqualTo(line.Line.SingEndTime));
            Assert.That(line.EndTime, Is.GreaterThan(block.BlockEndTime), "the seal grace is judging, not content");
        }

        [Test]
        public void TheVoidBetweenBlocksStaysVisible()
        {
            var ordered = TypeBeatEditorOperations.OrderedLines(createBeatmap());
            Assert.That(((ITimelineBlock)ordered[0]).BlockEndTime,
                Is.LessThan(((ITimelineBlock)ordered[1]).BlockStartTime));
        }

        [Test]
        public void EveryLineIsABlock()
        {
            var map = createBeatmap();
            Assert.That(map.HitObjects.OfType<ITimelineBlock>().Count(),
                Is.EqualTo(TypeBeatEditorOperations.OrderedLines(map).Count));
        }

        private static EditorBeatmap createBeatmap()
        {
            var beatmap = new Beatmap();
            beatmap.BeatmapInfo.Ruleset = new TypeBeatRuleset().RulesetInfo;
            beatmap.Metadata.Artist = "Op";
            beatmap.Metadata.Title = "Test";
            beatmap.Metadata.AudioFile = "audio.mp3";
            addLine(beatmap, 0, "alpha beta", 1000, 3000, 2800, 250, (1000, 1800), (1900, 2800));
            addLine(beatmap, 1, "omega", 3000, 5000, 4000, 0, (3000, 4000));
            return new EditorBeatmap(beatmap);
        }

        private static void addLine(Beatmap beatmap, int index, string text, double start, double end, double singEnd, double sealGrace,
                                    params (double s, double e)[] words)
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
                    SealGraceMs = sealGrace,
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
    }
}
