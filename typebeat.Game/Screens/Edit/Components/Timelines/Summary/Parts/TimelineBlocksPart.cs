// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Extensions.ObjectExtensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Shapes;
using typebeat.Game.Graphics;
using typebeat.Game.Rulesets.Objects;

namespace typebeat.Game.Screens.Edit.Components.Timelines.Summary.Parts
{
    /// <summary>
    /// The whole map's BLOCKS on the summary timeline: one short bar per <see cref="ITimelineBlock"/>,
    /// so the density of the chart and the silences between its blocks read at a glance, next to the
    /// preview point.
    ///
    /// DISPLAY ONLY. The summary's own navigation (click to seek) is untouched: this part takes no
    /// input, exactly like the preview point it sits beside.
    ///
    /// A block is never drawn narrower than <see cref="min_block_pixels"/>, however short it is. A
    /// map whose blocks were shuffled around can hold one a few milliseconds long, and a bar that
    /// renders as less than a pixel would hide it while the game still counts it. The floor is in
    /// PIXELS, so it is re-derived whenever the bar's width or the track's length changes: this
    /// part's children are positioned and sized in MILLISECONDS (see TimelinePart's RelativeChildSize).
    ///
    /// Rebuilt on a committed change rather than polled: an idle editor does no work here, and a
    /// transaction commits once however many objects it touched.
    ///
    /// LOAD ORDER: this part is built from TimelinePart's own load, which runs BEFORE a derived
    /// type's [Resolved] members are injected. So nothing here may read a resolved dependency while
    /// building — each bar resolves its own colour, exactly as PreviewTimeVisualisation does.
    /// </summary>
    public partial class TimelineBlocksPart : TimelinePart
    {
        /// <summary>The narrowest a block may be drawn, in pixels.</summary>
        private const float min_block_pixels = 2f;

        private readonly List<BlockVisualisation> blocks = new List<BlockVisualisation>();

        private float lastDrawWidth = -1;
        private float lastScale = -1;

        protected override void LoadBeatmap(EditorBeatmap beatmap)
        {
            base.LoadBeatmap(beatmap);
            beatmap.TransactionEnded -= rebuild;
            beatmap.TransactionEnded += rebuild;
            rebuild();
        }

        private void rebuild()
        {
            Clear();
            blocks.Clear();

            foreach (var block in EditorBeatmap.HitObjects.OfType<ITimelineBlock>().OrderBy(b => b.BlockStartTime))
            {
                double start = block.BlockStartTime;
                double duration = block.BlockEndTime - start;

                if (!double.IsFinite(start) || !double.IsFinite(duration) || duration <= 0)
                    continue;

                var visualisation = new BlockVisualisation(start, duration);
                blocks.Add(visualisation);
                Add(visualisation);
            }

            lastDrawWidth = -1;
            applyWidthFloor();
        }

        protected override void Update()
        {
            base.Update();
            applyWidthFloor();
        }

        /// <summary>
        /// Re-applies the pixel floor when the scale changed: a window resize, or the track finishing
        /// loading and replacing TimelinePart's placeholder length. Nothing to do otherwise, so an
        /// idle bar reads two floats and stops.
        /// </summary>
        private void applyWidthFloor()
        {
            float width = Content.DrawWidth;
            float scale = Content.RelativeChildSize.X;

            if (blocks.Count == 0 || width <= 0 || scale <= 0)
                return;

            if (width == lastDrawWidth && scale == lastScale)
                return;

            lastDrawWidth = width;
            lastScale = scale;

            // `scale` is the track length in ms across `width` pixels, so this is the span that
            // renders as the floor. Blocks closer together than that will visually touch: the cost
            // of never hiding one, and the right trade at whole-track zoom.
            double minimum = min_block_pixels * scale / width;

            foreach (var block in blocks)
                block.Width = (float)Math.Max(block.Duration, minimum);
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);

            if (EditorBeatmap.IsNotNull())
                EditorBeatmap.TransactionEnded -= rebuild;
        }

        /// <summary>
        /// One block's bar. It resolves its OWN colour rather than taking one from the part: the
        /// part is built during its base type's load, before the part's own [Resolved] members exist,
        /// while a child loads later and resolves from the container normally.
        /// </summary>
        private partial class BlockVisualisation : Box
        {
            /// <summary>The block's true span in milliseconds, before the pixel floor widens it.</summary>
            public readonly double Duration;

            public BlockVisualisation(double start, double duration)
            {
                Duration = duration;
                // The part's content is scaled to the track length, so relative X and Width are ms.
                RelativePositionAxes = Axes.X;
                RelativeSizeAxes = Axes.Both;
                Anchor = Anchor.CentreLeft;
                Origin = Anchor.CentreLeft;
                X = (float)start;
                Width = (float)duration;
                Alpha = 0.5f;
            }

            [BackgroundDependencyLoader]
            private void load(OsuColour colours) => Colour = colours.Yellow;
        }
    }
}
