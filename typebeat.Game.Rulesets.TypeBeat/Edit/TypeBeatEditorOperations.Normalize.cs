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
        /// Fits a line to the words it holds (UI_MODEL "normalize"): the start moves to the first
        /// word's start, the sung end (end_ms) to the last word's end. Removes the lead-in a removed
        /// first word leaves behind and a trailing-vocal overhang past the last word.
        ///
        /// <para>Composed from the two existing levers, so every clamp stays theirs:
        /// <see cref="SetLineStart"/> keeps both neighbours' minimum windows, <see cref="SetSingEnd"/>
        /// keeps the sung end inside the window and, on the LAST line, drags the derived typeable
        /// window with the tail it carried. Words are never re-timed by hand here.</para>
        ///
        /// <para>One undo step. False when the line already fits, has no words, or is not in the map.</para>
        /// </summary>
        public static bool NormalizeLine(EditorBeatmap editorBeatmap, TypeBeatHitObject hitObject)
        {
            if (!needsNormalize(editorBeatmap, hitObject))
                return false;

            var before = hitObject.Line;

            editorBeatmap.BeginChange();

            if (hitObject.Line.StartTime != hitObject.Line.Units[0].StartTime)
                SetLineStart(editorBeatmap, hitObject, hitObject.Line.Units[0].StartTime);

            // Read the last word AGAIN: the boundary move re-clamps units into the new window.
            if (hitObject.Line.SingEndTime != hitObject.Line.Units[^1].EndTime)
                SetSingEnd(editorBeatmap, hitObject, hitObject.Line.Units[^1].EndTime);

            editorBeatmap.EndChange();

            return !ReferenceEquals(before, hitObject.Line);
        }

        /// <summary>
        /// Normalizes several lines as ONE undo step, the multi-selection face of
        /// <see cref="NormalizeLine"/> (the same shape <see cref="DeleteLines"/> and
        /// <see cref="RemoveWords"/> take). Returns how many lines actually changed.
        ///
        /// <para>Ascending sheet order, and the order is safe rather than arbitrary: a line's first
        /// word never sits before its own start, so normalizing only ever moves a start LATER.
        /// That widens the predecessor's window, which loosens its clamps and changes none of its
        /// times — so no line already visited can be invalidated by a later one.</para>
        ///
        /// <para>Lines that already fit are filtered out BEFORE the transaction opens: a selection
        /// with nothing to fit costs no undo press at all.</para>
        /// </summary>
        public static int NormalizeLines(EditorBeatmap editorBeatmap, IReadOnlyList<TypeBeatHitObject> hitObjects)
        {
            var targets = hitObjects.Where(o => needsNormalize(editorBeatmap, o))
                                    .OrderBy(o => o.Line.StartTime).ThenBy(o => o.LineIndex)
                                    .ToList();

            if (targets.Count == 0)
                return 0;

            int changed = 0;

            editorBeatmap.BeginChange();

            foreach (var hitObject in targets)
            {
                if (NormalizeLine(editorBeatmap, hitObject))
                    changed++;
            }

            editorBeatmap.EndChange();

            return changed;
        }

        /// <summary>Whether this line is in the map, has words, and does not already fit them.</summary>
        private static bool needsNormalize(EditorBeatmap editorBeatmap, TypeBeatHitObject hitObject)
        {
            if (!editorBeatmap.HitObjects.Contains(hitObject))
                return false;

            var line = hitObject.Line;
            return line.Units.Count > 0
                   && (line.StartTime != line.Units[0].StartTime || line.SingEndTime != line.Units[^1].EndTime);
        }
    }
}
