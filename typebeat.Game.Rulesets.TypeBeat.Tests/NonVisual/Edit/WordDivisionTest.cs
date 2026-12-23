// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.


using System;
using System.Linq;
using NUnit.Framework;
using typebeat.Game.Rulesets.TypeBeat.Edit;

namespace typebeat.Game.Rulesets.TypeBeat.Tests.NonVisual.Edit
{
    /// <summary>
    /// The normal division: equal parts, strictly inside the span, every gap legal, and nothing
    /// authored when the span cannot hold the segments asked for.
    /// </summary>
    [TestFixture]
    public class WordDivisionTest
    {
        [Test]
        public void OneDividerLandsInTheMiddle()
            => Assert.That(WordDivision.EqualBoundaries(1000, 1900, 2), Is.EqualTo(new[] { 1450d }));

        [Test]
        public void TwoDividersCutThirds()
            => Assert.That(WordDivision.EqualBoundaries(1000, 1900, 3), Is.EqualTo(new[] { 1300d, 1600d }));

        [Test]
        public void ThreeDividersCutQuarters()
            => Assert.That(WordDivision.EqualBoundaries(1000, 2000, 4), Is.EqualTo(new[] { 1250d, 1500d, 1750d }));

        [Test]
        public void EveryGapIsTheSameAndLegal()
        {
            var boundaries = WordDivision.EqualBoundaries(0, 100, 5);
            Assert.That(boundaries, Is.EqualTo(new[] { 20d, 40, 60, 80 }));

            var edges = new[] { 0d }.Concat(boundaries).Concat(new[] { 100d }).ToArray();
            var gaps = edges.Skip(1).Select((e, i) => e - edges[i]).ToArray();
            Assert.That(gaps, Is.All.EqualTo(20d));
            Assert.That(gaps, Is.All.GreaterThanOrEqualTo(TypeBeatEditorOperations.MIN_SYLLABLE_MS));
        }

        [Test]
        public void BoundariesAreStrictlyInsideTheSpan()
        {
            var boundaries = WordDivision.EqualBoundaries(1000, 1900, 3);
            Assert.That(boundaries, Is.All.GreaterThan(1000));
            Assert.That(boundaries, Is.All.LessThan(1900));
        }

        [Test]
        public void ASpanTooShortForTheSegmentsAuthorsNothing()
            => Assert.That(WordDivision.EqualBoundaries(1000, 1030, 2), Is.Empty, "30 ms cannot hold two 20 ms segments");

        [TestCase(1)]
        [TestCase(0)]
        [TestCase(-3)]
        public void FewerThanTwoSegmentsIsNothingToDivide(int segments)
            => Assert.That(WordDivision.EqualBoundaries(1000, 5000, segments), Is.Empty);

        [Test]
        public void TheMinimumSpanIsOneSegmentMinimumEach()
        {
            Assert.That(WordDivision.MinimumSpan(3), Is.EqualTo(3 * TypeBeatEditorOperations.MIN_SYLLABLE_MS));
            Assert.That(WordDivision.MinimumSpan(0), Is.EqualTo(TypeBeatEditorOperations.MIN_SYLLABLE_MS));
        }
    }
}
