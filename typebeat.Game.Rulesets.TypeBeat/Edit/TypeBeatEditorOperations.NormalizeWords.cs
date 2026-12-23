// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.


using System;
using System.Collections.Generic;
using System.Linq;
using typebeat.Game.Rulesets.TypeBeat.Beatmaps;
using typebeat.Game.Rulesets.TypeBeat.Gameplay;
using typebeat.Game.Rulesets.TypeBeat.Objects;
using typebeat.Game.Screens.Edit;

namespace typebeat.Game.Rulesets.TypeBeat.Edit
{
    public static partial class TypeBeatEditorOperations
    {
        /// <summary>
        /// How far a word's span must sit from its cadence estimate before normalize touches it.
        /// Live singing is not obliged to match its neighbours' pace — a held vowel is legitimately
        /// long — so normalize is a REPAIR for gross outliers, not a re-timer of plausible words.
        /// </summary>
        public const double WORD_NORMALIZE_OUTLIER = 2.0;

        /// <summary>
        /// Milliseconds per typeable character of a line, measured from its OTHER words: the pace
        /// this song is actually sung at here. Falls back to the tap pass's own default when the
        /// word is alone in its line.
        /// </summary>
        public static double WordPerChar(LyricLine line, int excludeIndex)
        {
            double total = 0;
            double chars = 0;

            for (int i = 0; i < line.Units.Count; i++)
            {
                if (i == excludeIndex)
                    continue;

                var unit = line.Units[i];
                total += unit.EndTime - unit.StartTime;
                chars += Math.Max(1, Typeability.TypeableCount(unit.Text));
            }

            return chars > 0 && total > 0 ? total / chars : TapTimingBuilder.DEFAULT_CHAR_MS;
        }

        /// <summary>
        /// How many syllable segments normalize places inside a word. A word that still CARRIES
        /// dividers keeps at least that many; when an edge drag ate some of them (a resize clamps
        /// the dividers the shrunken span cannot hold, long before normalize is pressed), the word's
        /// OWN TEXT puts them back through the syllabifier's natural count — the same answer a fresh
        /// pipe-authored subdivision would get.
        ///
        /// <para>A word carrying NO divider stays undivided: normalize repairs a division, it never
        /// invents one on a plain word, because a subdivision changes judgement groups and that is
        /// the D / pipe gesture, not this one. A stylised spelling the syllabifier refuses
        /// (<see cref="Syllabifier.IsSyllabifiable"/>) keeps exactly what it carries.</para>
        /// </summary>
        private static int WordSegments(TimedUnit unit)
        {
            int carried = unit.SyllableBoundaries.Count + 1;

            if (carried <= 1)
                return carried;

            int natural = Syllabifier.IsSyllabifiable(unit.Text) ? Syllabifier.CountSyllables(unit.Text) : 0;
            return Math.Max(carried, natural);
        }

        /// <summary>
        /// The span a word is given by normalize: its typeable characters at its line's pace, never
        /// below what its segments need room for. A word's letters have no times of their own (the
        /// engine spreads them across whatever span it has), so this is a CADENCE estimate, not a
        /// geometric fit to content bounds.
        /// </summary>
        public static double WordTargetSpan(LyricLine line, int index)
        {
            var unit = line.Units[index];
            double target = Math.Max(1, Typeability.TypeableCount(unit.Text)) * WordPerChar(line, index);

            // Equal segments all share span / segments, so this floor is exact: every gap lands at
            // or above the minimum, with no narrowest-gap arithmetic needed.
            double floor = Math.Max(MIN_WORD_SPAN_MS, WordDivision.MinimumSpan(WordSegments(unit)));

            // An authored rest keeps its relative place through the rescale, but the span still has
            // to reach past the last breath plus a character.
            if (unit.Pauses.Count > 0)
                floor = Math.Max(floor, unit.Pauses.Max(p => p.EndTime) - unit.StartTime + MIN_SYLLABLE_MS);

            return Math.Max(target, floor);
        }

        /// <summary>
        /// Normalizes WORD spans (the word face of <see cref="NormalizeLine"/>): each selected word
        /// whose span is a gross outlier against its line's pace is re-timed to
        /// <see cref="WordTargetSpan"/>, keeping its START (the onset is evidence; the duration is
        /// what is being repaired).
        ///
        /// <para>THE DIVIDERS ARE EVENED OUT, not rescaled, and their COUNT is restored from the
        /// word's text where a drag had eaten some (see <see cref="WordSegments"/>). Normalize is a
        /// statement about the word's whole duration, and the marks inside it were derived from the
        /// span that was wrong, so keeping their relative places would preserve the very bunching
        /// an edge drag produced. RESTS are the exception: a breath is a time, not a syllable, so it
        /// keeps its relative place through a proportional rescale.</para>
        ///
        /// <para>Composed from <see cref="SetUnitTiming"/>, so every clamp stays theirs: a word may
        /// only grow into the room before the next word (or its line's end), and nothing else moves.
        /// Words carrying a HOLD are skipped — a hold is direct evidence of how long the note is. A
        /// LINE-granularity map persists no word timing, so there is nothing to repair.</para>
        ///
        /// <para>One undo step. Returns how many words actually changed.</para>
        /// </summary>
        public static int NormalizeWords(EditorBeatmap editorBeatmap, TypeBeatHitObject hitObject, IReadOnlyList<int> unitIndices)
        {
            if (unitIndices.Count == 0 || !editorBeatmap.HitObjects.Contains(hitObject))
                return 0;

            if (hitObject.Granularity == TimingGranularity.Line)
                return 0;

            var wanted = unitIndices
                         .Where(i => i >= 0 && i < hitObject.Line.Units.Count)
                         .Distinct()
                         .OrderBy(i => i)
                         .Where(i => needsWordNormalize(hitObject.Line, i))
                         .ToList();

            if (wanted.Count == 0)
                return 0;

            int changed = 0;

            editorBeatmap.BeginChange();

            foreach (int i in wanted)
            {
                // Captured BEFORE the resize: it is the word the interior was authored against, and
                // the resize itself may already have dropped dividers the repair must place again.
                var before = hitObject.Line.Units[i];
                double beforeEnd = before.EndTime;

                SetUnitTiming(editorBeatmap, hitObject, i, before.StartTime, before.StartTime + WordTargetSpan(hitObject.Line, i));

                var after = hitObject.Line.Units[i];
                var evened = withEvenInterior(before, after);

                if (!ReferenceEquals(evened, after))
                {
                    var units = hitObject.Line.Units.ToArray();
                    units[i] = evened;
                    setLine(editorBeatmap, hitObject, rebuild(hitObject.Line, units: units));
                }

                if (hitObject.Line.Units[i].EndTime != beforeEnd)
                    changed++;
            }

            editorBeatmap.EndChange();

            return changed;
        }

        /// <summary>
        /// The resized word with its dividers spread evenly over the new span (restored to the
        /// count its text asks for, see <see cref="WordSegments"/>) and its rests carried
        /// proportionally. The authored character split rides along only while the segment count
        /// is unchanged; a restored divider count has no authored cuts to keep and falls back to
        /// derived, as every resize does.
        /// </summary>
        private static TimedUnit withEvenInterior(TimedUnit before, TimedUnit after)
        {
            int segments = WordSegments(before);

            if (segments < 2 && before.Pauses.Count == 0)
                return after;

            var boundaries = WordDivision.EqualBoundaries(after.StartTime, after.EndTime, segments);

            // Named target type on purpose: the branches are IReadOnlyList<int> and int[], and
            // spelling the local's type keeps the conditional from having to infer one.
            IReadOnlyList<int> splits = boundaries.Length == before.SyllableBoundaries.Count
                ? before.SyllableSplits
                : Array.Empty<int>();

            return new TimedUnit
            {
                Objects = after.Objects,
                Text = after.Text,
                Original = after.Original,
                OriginalSplits = after.OriginalSplits,
                StartTime = after.StartTime,
                EndTime = after.EndTime,
                Source = after.Source,
                Confidence = after.Confidence,
                SyllableBoundaries = boundaries,
                SyllableSplits = splits,
                Pauses = scalePauses(before, after.StartTime, after.EndTime),
            };
        }

        private static bool needsWordNormalize(LyricLine line, int index)
        {
            var unit = line.Units[index];

            if (unit.Objects.Holds.Count > 0)
                return false;

            double span = unit.EndTime - unit.StartTime;
            double target = WordTargetSpan(line, index);
            return span > target * WORD_NORMALIZE_OUTLIER || span < target / WORD_NORMALIZE_OUTLIER;
        }
    }
}
