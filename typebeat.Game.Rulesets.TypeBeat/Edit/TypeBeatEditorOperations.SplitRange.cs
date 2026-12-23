// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.Linq;
using typebeat.Game.Rulesets.TypeBeat.Objects;
using typebeat.Game.Screens.Edit;

namespace typebeat.Game.Rulesets.TypeBeat.Edit
{
    public static partial class TypeBeatEditorOperations
    {
        /// <summary>
        /// Cuts a CONTIGUOUS run of words out of a line as a line of its own (UI_MODEL "group split"):
        /// [before][selected][after], up to three blocks where there was one. A run touching either
        /// end of the line makes two.
        ///
        /// <para>Composed from <see cref="SplitLine"/>, twice: the tail is parted at
        /// <paramref name="lastIndex"/> + 1 first, so <paramref name="firstIndex"/> stays addressable
        /// in the shortened line, then the head is parted there. Every word keeps its own span,
        /// sub-word timing and original, because a split carries units verbatim.</para>
        ///
        /// <para>BOTH cuts are validated against the line as it stands BEFORE either is made, and
        /// that is sound rather than optimistic: parting the tail only narrows the head cut's
        /// right-hand room, to the span the selected run itself occupies, which is at least the
        /// minimum whenever the tail cut is. So a refusal here is atomic — nothing is written and
        /// no undo step is opened.</para>
        ///
        /// <para>Returns how many lines were ADDED (0, 1 or 2). Zero for a run that is not
        /// contiguous, is the whole line, is a single word (that is the plain
        /// <see cref="SplitLine"/> gesture), or has a cut with no room.</para>
        /// </summary>
        public static int SplitLineRange(EditorBeatmap editorBeatmap, TypeBeatHitObject hitObject, int firstIndex, int lastIndex)
        {
            if (!editorBeatmap.HitObjects.Contains(hitObject))
                return 0;

            if (!editorBeatmap.HitObjects.Contains(hitObject) || !CanSplitLineRange(hitObject, firstIndex, lastIndex))
                return 0;

            int count = hitObject.Line.Units.Count;
            int tailCut = lastIndex + 1;
            bool needsTail = tailCut < count;
            bool needsHead = firstIndex > 0;

            editorBeatmap.BeginChange();

            if (needsTail)
                SplitLine(editorBeatmap, hitObject, tailCut);
            if (needsHead)
                SplitLine(editorBeatmap, hitObject, firstIndex);

            editorBeatmap.EndChange();

            return (needsTail ? 1 : 0) + (needsHead ? 1 : 0);
        }

        /// <summary>
        /// Whether <see cref="SplitLineRange"/> would cut this run out: a contiguous inner run that
        /// is not the whole line, with room for every cut it needs. The menu greys on this, so it
        /// offers exactly what the key would do.
        /// </summary>
        public static bool CanSplitLineRange(TypeBeatHitObject hitObject, int firstIndex, int lastIndex)
        {
            int count = hitObject.Line.Units.Count;

            if (firstIndex < 0 || lastIndex < firstIndex || lastIndex >= count)
                return false;
            if (firstIndex == lastIndex || (firstIndex == 0 && lastIndex == count - 1))
                return false;

            int tailCut = lastIndex + 1;
            if (tailCut < count && !CanSplitLine(hitObject, tailCut))
                return false;
            if (firstIndex > 0 && !CanSplitLine(hitObject, firstIndex))
                return false;

            return true;
        }
    }
}
