// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.


using System;

namespace typebeat.Game.Rulesets.TypeBeat.Edit
{
    /// <summary>
    /// The NORMAL division of a word: its span cut into equal parts, one boundary between each pair
    /// of neighbouring segments. This is the same rule authoring a subdivision with '|' already
    /// follows (SplitMarkers.Authored cuts a plain word's span into equal segments), applied as a
    /// REPAIR: a word whose dividers were bunched or lost to an edge drag comes back divided evenly.
    ///
    /// The segment COUNT is not decided here. It has to come from something that survives the drag
    /// which dropped the boundaries — the word's own text, through the syllabifier — because the
    /// surviving boundary count is exactly what the drag reduced.
    /// </summary>
    public static class WordDivision
    {
        /// <summary>
        /// The boundaries dividing [<paramref name="start"/>, <paramref name="end"/>] into
        /// <paramref name="segments"/> equal parts, ascending and strictly inside the span.
        /// Empty when there is nothing to divide (fewer than two segments) or when the span cannot
        /// give every segment <see cref="TypeBeatEditorOperations.MIN_SYLLABLE_MS"/>.
        /// </summary>
        public static double[] EqualBoundaries(double start, double end, int segments)
        {
            double span = end - start;

            if (segments < 2 || span < MinimumSpan(segments))
                return Array.Empty<double>();

            var boundaries = new double[segments - 1];

            // Multiply before dividing, so a whole-millisecond span lands on whole milliseconds.
            for (int i = 1; i < segments; i++)
                boundaries[i - 1] = start + span * i / segments;

            return boundaries;
        }

        /// <summary>The least span that holds <paramref name="segments"/> equal segments legally.</summary>
        public static double MinimumSpan(int segments)
            => Math.Max(1, segments) * TypeBeatEditorOperations.MIN_SYLLABLE_MS;
    }
}
