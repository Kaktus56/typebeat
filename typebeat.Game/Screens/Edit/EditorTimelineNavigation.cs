// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;

namespace typebeat.Game.Screens.Edit
{
    /// <summary>What a media next/previous press asks the editor's transport to do.</summary>
    public enum TimelineStep
    {
        /// <summary>Nothing to do; the caret is already where the press would put it.</summary>
        None,

        /// <summary>Move the caret, leaving playback as it was.</summary>
        Seek,

        /// <summary>Move the caret and hold it there (the track's end).</summary>
        SeekAndStop,

        /// <summary>Go back to the top and play again.</summary>
        Restart,
    }

    /// <summary>A step's kind and the time it targets (0 for None/Restart).</summary>
    public readonly record struct TimelineStepResult(TimelineStep Step, double Time = 0);

    /// <summary>
    /// Steps the editor's caret between the STARTS of the map's blocks, the way a media player's
    /// next/previous track buttons step between tracks. A lyric map's blocks are its lines, so the
    /// media keys a mapper already has on their mouse become line navigation inside the editor.
    ///
    /// The semantics fall out of "strictly before / strictly after the caret", and they are the
    /// player's own: NEXT goes to the following start; PREVIOUS restarts the block the caret is
    /// inside, and only steps to the one before it when the caret is already AT its start.
    ///
    /// Past the last block the two keys walk the track's own ends (owner's decision): NEXT goes to
    /// the last block's end, then to the track's end and holds it, then plays the track again from
    /// the top; PREVIOUS goes to the track's start and stops there.
    ///
    /// Pure and ruleset-agnostic: the caller passes the starts it considers blocks, ascending
    /// (for a lyric map, TypeBeatEditorOperations.OrderedLines' Line.StartTime), the last block's
    /// sung end, and the track length (0 or NaN while it is unknown).
    /// </summary>
    public static class EditorTimelineNavigation
    {
        /// <summary>
        /// How close to a landmark counts as BEING at it. A smoothed seek lands a hair either side
        /// of the exact time, and without this tolerance a press just after arriving at a start
        /// would step straight back onto the start the caret is already on.
        /// </summary>
        public const double AT_START_TOLERANCE_MS = 1;

        /// <summary>The first start after the caret, or null when the caret is at/past the last one.</summary>
        public static double? NextStart(IReadOnlyList<double> starts, double time)
        {
            for (int i = 0; i < starts.Count; i++)
            {
                if (starts[i] > time + AT_START_TOLERANCE_MS)
                    return starts[i];
            }

            return null;
        }

        /// <summary>
        /// The last start before the caret: the start of the block the caret is INSIDE, or the
        /// previous block's when the caret sits at its own start. Null before the first one.
        /// </summary>
        public static double? PreviousStart(IReadOnlyList<double> starts, double time)
        {
            for (int i = starts.Count - 1; i >= 0; i--)
            {
                if (starts[i] < time - AT_START_TOLERANCE_MS)
                    return starts[i];
            }

            return null;
        }

        /// <summary>
        /// The media NEXT press: the following block's start, else the last block's own end, else
        /// the track's end held there, else a restart from the top. A track whose length is not
        /// known yet offers no end to walk to, so past its last block the press does nothing.
        /// </summary>
        public static TimelineStepResult NextStep(IReadOnlyList<double> starts, double lastBlockEnd, double trackLength, double time)
        {
            if (NextStart(starts, time) is double next)
                return new TimelineStepResult(TimelineStep.Seek, next);

            if (time < lastBlockEnd - AT_START_TOLERANCE_MS)
                return new TimelineStepResult(TimelineStep.Seek, lastBlockEnd);

            bool trackKnown = double.IsFinite(trackLength) && trackLength > 0;

            if (trackKnown && time < trackLength - AT_START_TOLERANCE_MS)
                return new TimelineStepResult(TimelineStep.SeekAndStop, trackLength);

            return trackKnown ? new TimelineStepResult(TimelineStep.Restart) : new TimelineStepResult(TimelineStep.None);
        }

        /// <summary>
        /// The media PREVIOUS press: the start of the block the caret is in (or the one before it),
        /// else the track's start, else nothing when it is already there.
        /// </summary>
        public static TimelineStepResult PreviousStep(IReadOnlyList<double> starts, double time)
        {
            if (PreviousStart(starts, time) is double previous)
                return new TimelineStepResult(TimelineStep.Seek, previous);

            return time > AT_START_TOLERANCE_MS
                ? new TimelineStepResult(TimelineStep.Seek, 0)
                : new TimelineStepResult(TimelineStep.None);
        }
    }
}
