// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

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
        /// window with the tail it carried. Words are never re-timed by hand here — on a Word map
        /// they are preserved, on a Line map they re-interpolate exactly as those ops do.</para>
        ///
        /// <para>One undo step. False when the line already fits, has no words, or is not in the map.</para>
        /// </summary>
        public static bool NormalizeLine(EditorBeatmap editorBeatmap, TypeBeatHitObject hitObject)
        {
            if (!editorBeatmap.HitObjects.Contains(hitObject) || hitObject.Line.Units.Count == 0)
                return false;

            var before = hitObject.Line;

            if (before.StartTime == before.Units[0].StartTime && before.SingEndTime == before.Units[^1].EndTime)
                return false;

            editorBeatmap.BeginChange();

            if (hitObject.Line.StartTime != hitObject.Line.Units[0].StartTime)
                SetLineStart(editorBeatmap, hitObject, hitObject.Line.Units[0].StartTime);

            // Read the last word AGAIN: the boundary move re-clamps units into the new window.
            if (hitObject.Line.SingEndTime != hitObject.Line.Units[^1].EndTime)
                SetSingEnd(editorBeatmap, hitObject, hitObject.Line.Units[^1].EndTime);

            editorBeatmap.EndChange();

            return !ReferenceEquals(before, hitObject.Line);
        }
    }
}
