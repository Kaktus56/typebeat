// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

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
    }
}
