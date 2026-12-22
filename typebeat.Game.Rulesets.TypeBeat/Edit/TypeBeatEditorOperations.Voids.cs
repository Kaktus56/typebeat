// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.


using System.Collections.Generic;
using typebeat.Game.Rulesets.TypeBeat.Objects;
using typebeat.Game.Screens.Edit;

namespace typebeat.Game.Rulesets.TypeBeat.Edit
{
    public static partial class TypeBeatEditorOperations
    {
        /// <summary>
        /// The instrumental VOID the given song time falls in, or null when it falls inside a block.
        /// A void is the silence between two line BLOCKS: (SingEndTime_i, StartTime_(i+1)). It is
        /// already in the data — the format stores the sung end separately from the next start —
        /// so pointing at it needs no new model, only a name (UI_MODEL).
        /// </summary>
        public static LineVoid? LineVoidAt(EditorBeatmap editorBeatmap, double time)
        {
            var ordered = orderedLines(editorBeatmap);

            for (int i = 0; i < ordered.Count - 1; i++)
            {
                double from = ordered[i].Line.SingEndTime;
                double to = ordered[i + 1].Line.StartTime;

                if (to <= from)
                    continue;

                if (time > from && time < to)
                    return new LineVoid(i, from, to);
            }

            return null;
        }

        /// <summary>
        /// Closes the void at <paramref name="time"/>: every line after it moves EARLIER by exactly
        /// the void's width, as one rigid block, and the preceding line's typeable window ends where
        /// its vocals do. No content is deleted — only the silence between two blocks.
        ///
        /// <para>The shift is <see cref="ShiftLine"/>, so every word, subdivision, rest, hold and
        /// backing vocal rides it at the same offset: the blocks keep their shape. The boundary
        /// invariant holds by construction (the next line's new start IS the preceding sung end),
        /// and the last line keeps its tail, so the map reopens exactly as the editor showed it.</para>
        ///
        /// <para>Nothing before the void moves, and nothing can go negative: the first shifted line
        /// lands on the preceding sung end, which is at or after zero. One undo step. False when the
        /// time is inside a block, past the last line, or the gap has no width.</para>
        /// </summary>
        public static bool CloseLineVoidAt(EditorBeatmap editorBeatmap, double time)
            => LineVoidAt(editorBeatmap, time) is LineVoid void_ && CloseLineVoid(editorBeatmap, void_);

        /// <summary>Closes a void already located by <see cref="LineVoidAt"/>.</summary>
        public static bool CloseLineVoid(EditorBeatmap editorBeatmap, LineVoid gap)
        {
            var ordered = orderedLines(editorBeatmap);

            if (gap.PrecedingIndex < 0 || gap.PrecedingIndex >= ordered.Count - 1)
                return false;

            double delta = gap.End - gap.Start;
            if (delta <= 0)
                return false;

            editorBeatmap.BeginChange();

            shiftFrom(editorBeatmap, ordered, gap.PrecedingIndex + 1, -delta);

            // The preceding line's window now ends where its vocals do; its own start, sung end and
            // words are untouched (ClampedBefore only re-clamps into the narrower window).
            var preceding = ordered[gap.PrecedingIndex];
            setLine(editorBeatmap, preceding,
                ClampedBefore(preceding.Line, preceding.Granularity, gap.Start) ?? preceding.Line);

            editorBeatmap.EndChange();
            return true;
        }

        /// <summary>
        /// Moves lines [<paramref name="firstIndex"/>, end) rigidly by <paramref name="deltaMs"/>,
        /// keeping the hit object's own StartTime in step. The shared primitive behind closing a
        /// void and (next) a ripple delete. The caller owns the transaction and the bounds.
        /// </summary>
        private static void shiftFrom(EditorBeatmap editorBeatmap, IReadOnlyList<TypeBeatHitObject> ordered, int firstIndex, double deltaMs)
        {
            for (int i = firstIndex; i < ordered.Count; i++)
            {
                var hitObject = ordered[i];
                setLine(editorBeatmap, hitObject, ShiftLine(hitObject.Line, deltaMs));
                hitObject.StartTime = hitObject.Line.StartTime;
            }
        }
    }

    /// <summary>
    /// One instrumental void between line blocks: the index of the line BEFORE it, and the silence's
    /// own [Start, End) — the preceding sung end to the next line's start.
    /// </summary>
    public readonly record struct LineVoid(int PrecedingIndex, double Start, double End)
    {
        public double Width => End - Start;
    }
}
