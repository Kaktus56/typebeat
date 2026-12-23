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
        /// The word paste into a VOID: the copied run becomes a line of its own at
        /// <paramref name="time"/>, because a gap between two blocks is empty space, not the tail
        /// of the block before it (UI_MODEL). Inside a block the ordinary word paste applies; this
        /// is the branch that route does not cover, since <see cref="PasteWordsAnywhere"/> measures
        /// "inside a line" by the typeable WINDOW, which swallows the void.
        ///
        /// <para>Refused (null) when the time is in no void, when the payload carries no pasteable
        /// words, when the gap left of the next line's start cannot hold the run at
        /// <see cref="MIN_WORD_SPAN_MS"/> a word, or when <see cref="InsertCopiedLine"/> refuses the
        /// time itself (a line start within <see cref="MIN_SPAN_MS"/> of it). Nothing moves on a
        /// refusal. One undo step on success, as <see cref="InsertCopiedLine"/> wraps it.</para>
        /// </summary>
        public static TypeBeatHitObject? PasteWordsAsNewLine(EditorBeatmap editorBeatmap, double time, LyricTimingClipboard.UnitTimingsPayload payload)
        {
            if (payload.Units.Count == 0 || payload.Units.Any(u => string.IsNullOrEmpty(u.Text) || u.Text.Contains(' ')))
                return null;

            if (LineVoidAt(editorBeatmap, time) is not LineVoid void_)
                return null;

            // The new line's window will run to the next line's start, which is the void's end:
            // that is all the room the run gets.
            if (void_.End - time < MIN_WORD_SPAN_MS * payload.Units.Count)
                return null;

            return InsertCopiedLine(editorBeatmap, time, new LyricTimingClipboard.LineTimings
            {
                // Offsets are already relative to the run's first word start, so the run lands at
                // the caret exactly as it lands inside a line.
                Units = payload.Units,
                SingEndOffset = payload.Units.Max(u => u.End),
                Granularity = TimingGranularity.Word,
            });
        }
    }
}
