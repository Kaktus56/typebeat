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
        /// RIPPLE delete (the Delete key): removes lines and CLOSES the space they occupied, so
        /// every block after them moves earlier. Its lift counterpart is <see cref="DeleteLines"/>,
        /// which leaves the freed space as a void (UI_MODEL: Delete = ripple, Ctrl+X = lift).
        ///
        /// <para>The slot a line occupied is its own start to the NEXT line's start — its block plus
        /// the void trailing it — and that whole slot is what closes. The void BEFORE the removed
        /// line stays: it belongs to the predecessor, not to the line being taken out.</para>
        ///
        /// <para>The predecessor needs no adjustment at all. Its EndTime already was the removed
        /// line's start, and the first shifted follower lands exactly there, so the boundary
        /// invariant EndTime_i == StartTime_(i+1) holds by construction. Followers move through
        /// <see cref="ShiftLine"/>, so every word, subdivision, rest, hold and backing vocal rides
        /// the shift rigidly and keeps its shape.</para>
        ///
        /// <para>Ascending sheet order, so several removals telescope: each slot is measured against
        /// the map as the previous removal left it, and the deltas accumulate. The LAST line has
        /// nothing after it to pull in, so its ripple IS its lift (<see cref="DeleteLine"/>, with the
        /// reload-derived cap on the predecessor's inherited window).</para>
        ///
        /// <para>One undo step. Returns how many lines went; lines already gone are skipped.</para>
        /// </summary>
        public static int RippleDeleteLines(EditorBeatmap editorBeatmap, IReadOnlyList<TypeBeatHitObject> hitObjects)
        {
            var targets = hitObjects.Where(o => editorBeatmap.HitObjects.Contains(o))
                                    .OrderBy(o => o.Line.StartTime).ThenBy(o => o.LineIndex)
                                    .ToList();

            if (targets.Count == 0)
                return 0;

            int removed = 0;

            editorBeatmap.BeginChange();

            foreach (var target in targets)
            {
                var ordered = orderedLines(editorBeatmap);
                int index = ordered.IndexOf(target);

                if (index < 0)
                    continue;

                if (index == ordered.Count - 1)
                {
                    DeleteLine(editorBeatmap, target);
                    removed++;
                    continue;
                }

                double slot = ordered[index + 1].Line.StartTime - target.Line.StartTime;

                editorBeatmap.Remove(target);

                // The snapshot still holds the removed line at `index`; the shift starts past it,
                // and the followers in it are the live instances (setLine mutates, never replaces).
                if (slot > 0)
                    shiftFrom(editorBeatmap, ordered, index + 1, -slot);

                renumber(editorBeatmap);
                removed++;
            }

            editorBeatmap.EndChange();

            return removed;
        }
    }
}
