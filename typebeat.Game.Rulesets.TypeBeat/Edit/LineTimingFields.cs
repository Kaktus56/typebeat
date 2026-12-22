// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.


using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using typebeat.Game.Graphics.UserInterfaceV2;
using typebeat.Game.Overlays;
using typebeat.Game.Rulesets.TypeBeat.Objects;
using typebeat.Game.Screens.Edit;

namespace typebeat.Game.Rulesets.TypeBeat.Edit
{
    /// <summary>
    /// Manual numeric start/end of the ACTIVE line (SPEC 4.2), the lever the marker-only editor lacks.
    /// start routes to SetLineStart (moves the shared boundary with the previous line);
    /// end routes to SetSingEnd (the persisted end_ms / vocal end, so the pause to the next line survives).
    /// All clamping stays in the ops; this only parses, guards and refreshes.
    /// </summary>
    internal partial class LineTimingFields : CompositeDrawable
    {
        // FormTextBox resolves a colour provider; compose may not cache one, so we supply it for our children.
        [Cached]
        private readonly OverlayColourProvider colourProvider = new OverlayColourProvider(OverlayColourScheme.Blue);

        [Resolved]
        private LyricEditState state { get; set; } = null!;

        [Resolved]
        private EditorBeatmap editorBeatmap { get; set; } = null!;

        private FormTextBox startBox = null!;
        private FormTextBox endBox = null!;

        private TypeBeatHitObject? boundLine;
        private double boundStart;
        private double boundEnd;
        private bool committing;

        public LineTimingFields()
        {
            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            InternalChild = new GridContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                ColumnDimensions = new[] { new Dimension(), new Dimension() },
                RowDimensions = new[] { new Dimension(GridSizeMode.AutoSize) },
                Content = new[]
                {
                    new Drawable[]
                    {
                        new Container
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Padding = new MarginPadding { Right = 4 },
                            Child = startBox = new FormTextBox
                            {
                                Caption = "start (ms)",
                                HintText = "Line start as [mm:ss.mmm] or plain ms. Moves the shared boundary with the previous line.",
                            },
                        },
                        new Container
                        {
                            RelativeSizeAxes = Axes.X,
                            AutoSizeAxes = Axes.Y,
                            Padding = new MarginPadding { Left = 4 },
                            Child = endBox = new FormTextBox
                            {
                                Caption = "end (ms)",
                                HintText = "Sung end (end_ms) as [mm:ss.mmm] or plain ms. The pause up to the next line is preserved.",
                            },
                        },
                    },
                },
            };

            startBox.OnCommit += (_, _) => commit(startBox, isStart: true);
            endBox.OnCommit += (_, _) => commit(endBox, isStart: false);
        }

        private void commit(FormTextBox box, bool isStart)
        {
            if (committing)
                return;

            var line = state.ActiveLine.Value;
            bool editable = line != null && editorBeatmap.HitObjects.Contains(line)
                            && !state.ReadOnly.Value && state.TapSession == null;

            if (!editable || !LineTimingText.TryParse(box.Current.Value, out double ms))
            {
                state.Refuse();
                refresh();
                return;
            }

            committing = true;
            if (isStart)
                TypeBeatEditorOperations.SetLineStart(editorBeatmap, line!, ms);
            else
                TypeBeatEditorOperations.SetSingEnd(editorBeatmap, line!, ms);
            committing = false;

            // Show the clamped truth, not what was typed.
            refresh();
        }

        protected override void Update()
        {
            base.Update();

            var line = state.ActiveLine.Value;
            bool live = line != null && editorBeatmap.HitObjects.Contains(line);
            bool editable = live && !state.ReadOnly.Value && state.TapSession == null;
            startBox.ReadOnly = !editable;
            endBox.ReadOnly = !editable;

            if (!live)
            {
                boundLine = null;
                setText(startBox, string.Empty);
                setText(endBox, string.Empty);
                return;
            }

            var l = line!.Line;
            if (!ReferenceEquals(boundLine, line) || l.StartTime != boundStart || l.SingEndTime != boundEnd)
                refresh();
        }

        private void refresh()
        {
            var line = state.ActiveLine.Value;
            if (line == null)
                return;

            boundLine = line;
            boundStart = line.Line.StartTime;
            boundEnd = line.Line.SingEndTime;
            setText(startBox, LineTimingText.FormatTimecode(boundStart));
            setText(endBox, LineTimingText.FormatTimecode(boundEnd));
        }

        private void setText(FormTextBox box, string text)
        {
            if (box.Current.Value == text)
                return;

            committing = true;
            box.Current.Value = text;
            committing = false;
        }
    }
}
