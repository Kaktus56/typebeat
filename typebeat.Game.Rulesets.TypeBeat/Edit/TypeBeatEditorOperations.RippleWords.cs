// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.


using System.Collections.Generic;
using System.Linq;
using typebeat.Game.Rulesets.TypeBeat.Beatmaps;
using typebeat.Game.Rulesets.TypeBeat.Objects;
using typebeat.Game.Screens.Edit;

namespace typebeat.Game.Rulesets.TypeBeat.Edit
{
    public static partial class TypeBeatEditorOperations
    {
        /// <summary>
        /// RIPPLE word removal (the Delete key): removes words and CLOSES the space they occupied,
        /// so every later word of the same line moves earlier. Its lift counterpart is
        /// <see cref="RemoveWords"/>, which leaves the freed space as a gap (Ctrl+X). The same pair
        /// the LINE level uses, so one key means one thing across objects.
        ///
        /// <para>The slot a word occupied is its own start to the NEXT word's start — its block plus
        /// the gap trailing it. The line's LAST word has nothing after it to pull in, so its ripple
        /// IS its lift, exactly as a line's is. The line's own bounds never move: its start is a
        /// boundary shared with its predecessor, and closing a word's slot must not cascade into
        /// the sheet. The sung end follows the new last word through the usual guard.</para>
        ///
        /// <para>Followers move through the rigid translation the word MOVE uses, so each carries
        /// its subdivisions, authored split, rests and holds at the same offsets. A LINE-granularity
        /// map persists no word timing: <see cref="RemoveWord"/> re-interpolates it over the line's
        /// span already, and a hand shift would be re-derived away on reload, so there this is the
        /// plain removal.</para>
        ///
        /// <para>Highest index first, so the pending indices stay addressable as the list shrinks.
        /// One undo step. Returns how many words went.</para>
        /// </summary>
        public static int RippleRemoveWords(EditorBeatmap editorBeatmap, TypeBeatHitObject hitObject, IReadOnlyList<int> unitIndices)
        {
            if (unitIndices.Count == 0 || !editorBeatmap.HitObjects.Contains(hitObject))
                return 0;

            int removed = 0;

            editorBeatmap.BeginChange();

            foreach (int index in unitIndices.OrderByDescending(i => i))
            {
                var line = hitObject.Line;

                if (index < 0 || index >= line.Units.Count)
                    continue;

                double slot = index + 1 < line.Units.Count
                    ? line.Units[index + 1].StartTime - line.Units[index].StartTime
                    : 0;

                if (!RemoveWord(editorBeatmap, hitObject, index))
                    continue;

                removed++;

                if (slot <= 0 || hitObject.Granularity == TimingGranularity.Line)
                    continue;

                // The words that were AFTER the removed one now sit at its index and beyond.
                var after = hitObject.Line;
                var units = after.Units.ToArray();

                for (int k = index; k < units.Length; k++)
                    units[k] = Retimed(units[k], units[k].StartTime - slot, units[k].EndTime - slot, translate: true);

                setLine(editorBeatmap, hitObject, rebuild(after, units: units));
                syncSingEndToLastUnit(editorBeatmap, hitObject, lastUnitEnd(after));
            }

            editorBeatmap.EndChange();

            return removed;
        }
    }
}
