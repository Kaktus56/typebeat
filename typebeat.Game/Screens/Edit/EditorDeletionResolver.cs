// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;

namespace typebeat.Game.Screens.Edit
{
    /// <summary>What a Delete/Cut press is aimed at.</summary>
    public enum EditorDeletionKind
    {
        None,
        Void,
        Words,
        Lines,
    }

    /// <summary>The resolved target, and for a caret word its index.</summary>
    public readonly record struct EditorDeletionTarget(EditorDeletionKind Kind, int WordIndex = -1);

    /// <summary>
    /// Which object a Delete/Cut press means, as ONE precedence table instead of the order the
    /// editor's branches happened to be written in.
    ///
    /// <para>The case this exists for: an external void belongs to the line on its LEFT (the format
    /// derives EndTime_i == StartTime_(i+1)), so the old surfaces select that line for a click in
    /// the void — and playback keeps it selected while the caret runs into the silence. A press
    /// meant for the silence then ate the line. So a caret standing in a void OUTRANKS a single
    /// selected line, while an explicit multi-line section or word selection still outranks the
    /// caret: those are the mapper naming a target, not the playhead passing over one.</para>
    ///
    /// <para>Pure: no beatmap, no clock, no drawables. The caller measures the inputs.</para>
    /// </summary>
    public static class EditorDeletionResolver
    {
        public static EditorDeletionTarget Resolve(
            bool interactionLocked,
            int selectedLines,
            bool lineSelected,
            int selectedWords,
            bool caretInVoid,
            int caretWordIndex)
        {
            if (interactionLocked)
                return new EditorDeletionTarget(EditorDeletionKind.None);

            if (selectedLines >= 2)
                return new EditorDeletionTarget(EditorDeletionKind.Lines);

            if (selectedWords > 0)
                return new EditorDeletionTarget(EditorDeletionKind.Words);

            if (caretInVoid)
                return new EditorDeletionTarget(EditorDeletionKind.Void);

            if (lineSelected)
                return new EditorDeletionTarget(EditorDeletionKind.Lines);

            if (caretWordIndex >= 0)
                return new EditorDeletionTarget(EditorDeletionKind.Words, caretWordIndex);

            return new EditorDeletionTarget(EditorDeletionKind.None);
        }

        /// <summary>
        /// The index of the span the caret is INSIDE, half-open [start, end): a caret exactly on a
        /// span's start is in it (that span is beginning), one exactly on its end is not (the next
        /// span, or the gap after it, is). -1 when the caret is in no span at all.
        ///
        /// <para>The caret-as-pointer half of the table above: with nothing selected, what a press
        /// means is what the caret is pointing at. Spans are (start, end) pairs in sheet order —
        /// a lyric line's words, for the caller that asks about words.</para>
        /// </summary>
        public static int SpanIndexAt(IReadOnlyList<(double Start, double End)> spans, double time)
        {
            for (int i = 0; i < spans.Count; i++)
            {
                if (spans[i].Start <= time && time < spans[i].End)
                    return i;
            }

            return -1;
        }
    }
}
