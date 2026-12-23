// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.


namespace typebeat.Game.Rulesets.Objects
{
    /// <summary>
    /// A hit object that occupies a visible BLOCK of song time rather than an instant, so the
    /// editor's summary timeline can draw where the map's content sits and where it does not.
    ///
    /// The block is the object's own SUNG span, not any derived judging window that may run on
    /// past it: the gaps between blocks are what a mapper reads as silence. A ruleset that has
    /// no such span simply does not implement this, and the summary draws no blocks for it.
    /// </summary>
    public interface ITimelineBlock
    {
        /// <summary>Where the block begins, in song milliseconds.</summary>
        double BlockStartTime { get; }

        /// <summary>Where the block's content ends, in song milliseconds.</summary>
        double BlockEndTime { get; }
    }
}
