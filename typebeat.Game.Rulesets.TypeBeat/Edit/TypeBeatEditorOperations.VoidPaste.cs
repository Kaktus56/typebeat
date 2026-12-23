// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.


using System.Linq;
using typebeat.Game.Rulesets.TypeBeat.Beatmaps;
using typebeat.Game.Rulesets.TypeBeat.Objects;
using typebeat.Game.Screens.Edit;

namespace typebeat.Game.Rulesets.TypeBeat.Edit
{
    public static partial class TypeBeatEditorOperations
    {
        /// <summary>
        /// The word paste into EMPTY SPACE: a caret standing in a void puts the copied run down as a
        /// LINE OF ITS OWN at the caret, because a gap between blocks is empty space, not the tail of
        /// the block before it. Three regions count as void: between two blocks, before the first
        /// one, and after the last one's SUNG end (its derived tail window is judging grace, not
        /// content, so a caret in it pastes a new last line and the tail closes onto the new start by
        /// the boundary invariant; appending words to the last line is a caret inside its sung span).
        /// Inside a block this returns <see cref="WordPasteOutcome.OutsideLine"/> and changes nothing,
        /// which is the caller's cue to fall through to the ordinary word paste.
        ///
        /// <para>SIZE (owner's rule): the run lands at its OWN size when the void has room for it, and
        /// is scaled about its start to fill the void when it does not (<see cref="fitInto"/>), so a
        /// long copy into a short gap keeps its rhythm in proportion instead of being squashed word by
        /// word. Under <see cref="MIN_WORD_SPAN_MS"/> a word of room the paste is refused.</para>
        ///
        /// <para>One undo step (<see cref="InsertCopiedLine"/>). <paramref name="result"/> carries the
        /// refusal reason.</para>
        /// </summary>
        public static TypeBeatHitObject? PasteWordsAsNewLine(EditorBeatmap editorBeatmap, double time,
                                                             LyricTimingClipboard.UnitTimingsPayload payload, out WordPasteResult result)
        {
            result = new WordPasteResult(WordPasteOutcome.OutsideLine);

            var ordered = orderedLines(editorBeatmap);
            if (ordered.Count == 0)
                return null;

            if (payload.Units.Count == 0 || payload.Units.Any(u => string.IsNullOrEmpty(u.Text) || u.Text.Contains(' ')))
            {
                result = new WordPasteResult(WordPasteOutcome.NoText);
                return null;
            }

            double room;
            if (LineVoidAt(editorBeatmap, time) is LineVoid gap)
                room = gap.End - time;
            else if (time < ordered[0].Line.StartTime)
                room = ordered[0].Line.StartTime - time;
            else if (time > ordered[^1].Line.SingEndTime)
                room = TrackLengthOf(editorBeatmap) - time;
            else
                return null; // the caret is inside some block: the ordinary word paste's job

            int count = payload.Units.Count;
            if (room < MIN_WORD_SPAN_MS * count)
            {
                result = new WordPasteResult(WordPasteOutcome.InsertNoRoom);
                return null;
            }

            var units = fitInto(payload.Units, room);
            var added = InsertCopiedLine(editorBeatmap, time, new LyricTimingClipboard.LineTimings
            {
                // Offsets are relative to the run's first word start, so the run lands at the caret.
                Units = units,
                SingEndOffset = units.Max(u => u.End),
                Granularity = TimingGranularity.Word,
            });

            result = added != null
                ? new WordPasteResult(WordPasteOutcome.Inserted, 0, units.Count)
                : new WordPasteResult(WordPasteOutcome.InsertNoRoom);
            return added;
        }
    }
}
