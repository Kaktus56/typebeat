// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.


using NUnit.Framework;
using typebeat.Game.Screens.Edit;

namespace typebeat.Game.Rulesets.TypeBeat.Tests.NonVisual.Edit
{
    /// <summary>
    /// The media keys' line navigation: next steps forward, previous restarts the block the caret
    /// is in and only then steps back, and a smoothed seek that lands a hair off a start does not
    /// make a press step onto the start it is already at.
    /// </summary>
    [TestFixture]
    public class EditorTimelineNavigationTest
    {
        private static readonly double[] starts = { 1000, 3000, 6000 };

        [TestCase(0, 1000)]
        [TestCase(1000, 3000)]
        [TestCase(2990, 3000)]
        [TestCase(2999.9, 6000)]
        [TestCase(3500, 6000)]
        public void NextStepsToTheFollowingStart(double time, double expected)
            => Assert.That(EditorTimelineNavigation.NextStart(starts, time), Is.EqualTo(expected));

        [Test]
        public void NextAtTheLastStartHasNowhereToGo()
            => Assert.That(EditorTimelineNavigation.NextStart(starts, 6000), Is.Null);

        [TestCase(3500, 3000)]
        [TestCase(3000, 1000)]
        [TestCase(3000.1, 1000)]
        [TestCase(9000, 6000)]
        public void PreviousRestartsTheBlockThenStepsBack(double time, double expected)
            => Assert.That(EditorTimelineNavigation.PreviousStart(starts, time), Is.EqualTo(expected));

        [Test]
        public void BeforeTheFirstStartThereIsNoPrevious()
            => Assert.That(EditorTimelineNavigation.PreviousStart(starts, 0), Is.Null);

        [Test]
        public void AnEmptyMapStepsNowhere()
        {
            Assert.That(EditorTimelineNavigation.NextStart(System.Array.Empty<double>(), 1000), Is.Null);
            Assert.That(EditorTimelineNavigation.PreviousStart(System.Array.Empty<double>(), 1000), Is.Null);
        }

        // The track's own ends: last block [6000..7000], track to 10000.
        private const double last_block_end = 7000;
        private const double track_length = 10000;

        [TestCase(0, 1000)]
        [TestCase(1500, 3000)]
        [TestCase(3000, 6000)]
        public void NextStepsToTheFollowingBlockStart(double time, double expected)
            => Assert.That(EditorTimelineNavigation.NextStep(starts, last_block_end, track_length, time),
                Is.EqualTo(new TimelineStepResult(TimelineStep.Seek, expected)));

        [Test]
        public void NextInsideTheLastBlockGoesToItsEnd()
            => Assert.That(EditorTimelineNavigation.NextStep(starts, last_block_end, track_length, 6500),
                Is.EqualTo(new TimelineStepResult(TimelineStep.Seek, last_block_end)));

        [Test]
        public void NextInTheVoidAfterTheLastBlockHoldsAtTheTrackEnd()
            => Assert.That(EditorTimelineNavigation.NextStep(starts, last_block_end, track_length, 7500),
                Is.EqualTo(new TimelineStepResult(TimelineStep.SeekAndStop, track_length)));

        [Test]
        public void NextAtTheTrackEndPlaysFromTheTop()
            => Assert.That(EditorTimelineNavigation.NextStep(starts, last_block_end, track_length, track_length),
                Is.EqualTo(new TimelineStepResult(TimelineStep.Restart)));

        [Test]
        public void NextPastTheLastBlockWithNoKnownTrackLengthDoesNothing()
            => Assert.That(EditorTimelineNavigation.NextStep(starts, last_block_end, 0, last_block_end),
                Is.EqualTo(new TimelineStepResult(TimelineStep.None)));

        [Test]
        public void PreviousInsideABlockRestartsIt()
            => Assert.That(EditorTimelineNavigation.PreviousStep(starts, 3500),
                Is.EqualTo(new TimelineStepResult(TimelineStep.Seek, 3000)));

        [Test]
        public void PreviousAtTheFirstBlocksStartGoesToTheTrackStart()
            => Assert.That(EditorTimelineNavigation.PreviousStep(starts, 1000),
                Is.EqualTo(new TimelineStepResult(TimelineStep.Seek, 0)));

        [Test]
        public void PreviousAtTheTrackStartDoesNothing()
            => Assert.That(EditorTimelineNavigation.PreviousStep(starts, 0),
                Is.EqualTo(new TimelineStepResult(TimelineStep.None)));
    }
}
