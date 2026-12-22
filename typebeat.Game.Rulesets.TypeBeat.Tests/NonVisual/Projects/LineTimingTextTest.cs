// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using NUnit.Framework;
using typebeat.Game.Rulesets.TypeBeat.Edit;

namespace typebeat.Game.Rulesets.TypeBeat.Tests.NonVisual.Projects
{
    [TestFixture]
    public class LineTimingTextTest
    {
        [TestCase("37400", 37400)]
        [TestCase("37921.14", 37921.14)]
        [TestCase("37921,14", 37921.14)]
        [TestCase(" 1000 ", 1000)]
        [TestCase("1e3", 1000)]
        [TestCase("0", 0)]
        [TestCase("1 000", 1000)]
        public void ValidInputParses(string text, double expected)
        {
            Assert.That(LineTimingText.TryParse(text, out double value), Is.True);
            Assert.That(value, Is.EqualTo(expected).Within(1e-9));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("-5")]
        [TestCase("abc")]
        [TestCase("NaN")]
        [TestCase("Infinity")]
        [TestCase("-Infinity")]
        public void InvalidInputRefuses(string? text)
            => Assert.That(LineTimingText.TryParse(text, out _), Is.False);

        [Test]
        public void FormatIsIntegralWhenWhole()
            => Assert.That(LineTimingText.Format(45000), Is.EqualTo("45000"));

        [Test]
        public void FormatKeepsThreeDecimals()
            => Assert.That(LineTimingText.Format(37921.142857), Is.EqualTo("37921.143"));

        [Test]
        public void FormatParseRoundTrips()
        {
            const double original = 37921.143;
            Assert.That(LineTimingText.TryParse(LineTimingText.Format(original), out double back), Is.True);
            Assert.That(back, Is.EqualTo(original).Within(1e-9));
        }

        [TestCase(37400, "00:37.400")]
        [TestCase(0, "00:00.000")]
        [TestCase(65000, "01:05.000")]
        [TestCase(193450, "03:13.450")]
        public void FormatTimecodeProducesMmSsMmm(double ms, string expected)
    => Assert.That(LineTimingText.FormatTimecode(ms), Is.EqualTo(expected));

        [TestCase("00:37.400", 37400)]
        [TestCase("[00:37.400]", 37400)]
        [TestCase("1:05", 65000)]
        [TestCase("00:37", 37000)]
        [TestCase("[ 00:37.400 ]", 37400)]
        [TestCase("00 : 37 . 400", 37400)]
        [TestCase("00:37,400", 37400)]
        public void TimecodeParses(string text, double expected)
        {
            Assert.That(LineTimingText.TryParse(text, out double value), Is.True);
            Assert.That(value, Is.EqualTo(expected).Within(1e-6));
        }

        [TestCase("00:60.000")]
        [TestCase("-1:00.000")]
        [TestCase("1:2:3")]
        public void BadTimecodeRefuses(string text)
            => Assert.That(LineTimingText.TryParse(text, out _), Is.False);

        [TestCase(52700, 55400, "window end 00:55.400 · void 00:02.700")]
        [TestCase(45000, 45000, "window end 00:45.000 · void 00:00.000")]
        [TestCase(60000, 55400, "window end 00:55.400 · void 00:00.000")]
        public void DescribeWindowShowsTheVoid(double singEnd, double windowEnd, string expected)
            => Assert.That(LineTimingText.DescribeWindow(singEnd, windowEnd), Is.EqualTo(expected));
    }
}
