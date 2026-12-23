// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Linq;
using osu.Framework.Localisation;
using typebeat.Game.Input.Bindings;
using typebeat.Game.Overlays.OSD;
using typebeat.Game.Rulesets.Objects;

namespace typebeat.Game.Screens.Edit
{
    public partial class Editor
    {
        /// <summary>
        /// The media keys inside the editor (a mouse hotkey app sends these too). The game-level
        /// MusicKeyBindingHandler drives the MUSIC PLAYER and is gated off in here, so the editor
        /// answers them itself: play/pause is its own transport, and next/previous step the caret
        /// between the map's BLOCKS instead of switching tracks — there is only one track to edit.
        ///
        /// Reached ahead of that handler for the same reason every other editor action is: the
        /// screen sits above the game's own components, so its press is offered first.
        ///
        /// A tap-timing pass owns the transport and the sheet (record-then-commit), so all three
        /// are swallowed while one runs; the pass has its own pause key. Reviewing is not an edit,
        /// so a map locked for a review still plays and navigates.
        /// </summary>
        private bool handleMediaKey(GlobalAction action)
        {
            if (clock == null || editorBeatmap == null)
                return false;

            if (RulesetAction.Armed.Value)
                return true;

            switch (action)
            {
                case GlobalAction.MusicPlay:
                    if (clock.IsRunning)
                        clock.Stop();
                    else
                        clock.Start();
                    return true;

                case GlobalAction.MusicNext:
                    return stepBetweenBlocks(forward: true);

                case GlobalAction.MusicPrev:
                    return stepBetweenBlocks(forward: false);
            }

            return false;
        }

        /// <summary>
        /// One next/previous press, decided by <see cref="EditorTimelineNavigation"/> and carried
        /// out on the editor's own clock. The blocks are read through <see cref="ITimelineBlock"/>,
        /// so this stays ruleset-agnostic: a ruleset with no blocks simply has nothing to step to.
        /// </summary>
        private bool stepBetweenBlocks(bool forward)
        {
            var blocks = editorBeatmap.HitObjects.OfType<ITimelineBlock>().OrderBy(b => b.BlockStartTime).ToList();

            if (blocks.Count == 0)
                return true;

            double[] starts = blocks.Select(b => b.BlockStartTime).ToArray();
            double time = clock.CurrentTime;

            var step = forward
                ? EditorTimelineNavigation.NextStep(starts, blocks[^1].BlockEndTime, clock.TrackLength, time)
                : EditorTimelineNavigation.PreviousStep(starts, time);

            switch (step.Step)
            {
                case TimelineStep.Seek:
                    // An immediate seek, not a smoothed one: a navigation press should land where
                    // it says, so the next press is measured against the block it arrived at.
                    clock.Seek(step.Time);
                    break;

                case TimelineStep.SeekAndStop:
                    clock.Seek(step.Time);
                    clock.Stop();
                    onScreenDisplay?.Display(new MediaStepToast("End of track"));
                    break;

                case TimelineStep.Restart:
                    clock.Seek(0);
                    clock.Start();
                    onScreenDisplay?.Display(new MediaStepToast("Playing from the start"));
                    break;
            }

            // Consumed either way: a press with nowhere to go must not fall through to the music player.
            return true;
        }

        private partial class MediaStepToast : Toast
        {
            public MediaStepToast(LocalisableString value)
                : base("Editor", value)
            {
            }
        }
    }
}
