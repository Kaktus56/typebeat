// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using System.Globalization;

namespace typebeat.Game.Rulesets.TypeBeat.Edit
{
    /// <summary>
    /// The numeric contract of the manual start/end fields (SPEC 4.2): milliseconds as text.
    /// Pure and culture-stable so a field round-trips exactly what the model holds.
    /// The ops (SetLineStart / SetSingEnd) own all clamping; this only accepts or rejects input.
    /// </summary>
    public static class LineTimingText
    {
        /// <summary>Whole milliseconds when integral, else up to three decimals (the format's own precision).</summary>
        public static string Format(double milliseconds)
            => milliseconds.ToString("0.###", CultureInfo.InvariantCulture);

        /// <summary>
        /// Accepts a non-negative finite millisecond value. A comma is read as a decimal separator
        /// (RU-friendly) when no dot is present; exponent notation is allowed. NaN/Infinity/negative/garbage refuse.
        /// </summary>
        public static bool TryParse(string? text, out double milliseconds)
        {
            milliseconds = 0;
            if (string.IsNullOrWhiteSpace(text))
                return false;

            string trimmed = text.Trim();
            if (!trimmed.Contains('.') && trimmed.Contains(','))
                trimmed = trimmed.Replace(',', '.');

            trimmed = trimmed.Trim('[', ']', ' ');
            // A pasted timecode may carry spacing anywhere ("[ 00:37.400 ]", "00 : 37 . 400").
            trimmed = string.Concat(trimmed.Where(c => !char.IsWhiteSpace(c)));
            if (trimmed.Contains(':'))
                return tryParseTimecode(trimmed, out milliseconds);

            if (!double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
                return false;

            if (!double.IsFinite(value) || value < 0)
                return false;

            milliseconds = value;
            return true;
        }

        /// <summary>[mm:ss.mmm] presentation of a millisecond value (SPEC/UI_MODEL).</summary>
        public static string FormatTimecode(double milliseconds)
        {
            double total = Math.Max(0, milliseconds);
            int minutes = (int)(total / 60000);
            int seconds = (int)(total / 1000) % 60;
            int millis = (int)Math.Round(total % 1000);
            if (millis == 1000) { millis = 0; seconds++; if (seconds == 60) { seconds = 0; minutes++; } }
            return $"{minutes:00}:{seconds:00}.{millis:000}";
        }

        /// <summary>
        /// The line's derived typeable window end and the VOID after its sung end. The void is the
        /// gap the format already stores (next line's start minus this line's sung end) — it is not
        /// empty space inside the block, which is why normalize refuses to eat it.
        /// </summary>
        public static string DescribeWindow(double singEnd, double windowEnd)
            => $"window end {FormatTimecode(windowEnd)} · void {FormatTimecode(Math.Max(0, windowEnd - singEnd))}";
        private static bool tryParseTimecode(string text, out double milliseconds)
        {
            milliseconds = 0;
            string[] parts = text.Split(':');
            if (parts.Length != 2)
                return false;
            if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int minutes) || minutes < 0)
                return false;
            string sec = parts[1].Replace(',', '.');
            if (!double.TryParse(sec, NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds)
                || !double.IsFinite(seconds) || seconds < 0 || seconds >= 60)
                return false;
            milliseconds = minutes * 60000 + seconds * 1000;
            return true;
        }
    }
}
