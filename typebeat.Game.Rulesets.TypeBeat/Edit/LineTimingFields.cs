// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.


using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osuTK;
using typebeat.Game.Graphics.Sprites;
using typebeat.Game.Graphics.UserInterfaceV2;
using typebeat.Game.Overlays;
using typebeat.Game.Rulesets.TypeBeat.Objects;
using typebeat.Game.Rulesets.TypeBeat.UI;
using typebeat.Game.Screens.Edit;

namespace typebeat.Game.Rulesets.TypeBeat.Edit
{
    /// <summary>
    /// Manual numeric start/end of the ACTIVE line (SPEC 4.2).
    /// start routes to SetLineStart (the shared boundary with the previous line);
    /// end routes to SetSingEnd (the persisted end_ms / vocal end).
    /// The readout below names the DERIVED window and the void after the sung end, so the
    /// gap the old timeline draws as "the line" is legible as what it is: space between blocks.
    /// </summary>
    internal partial class LineTimingFields : CompositeDrawable
    {
        [Cached]
        private readonly OverlayColourProvider colourProvider = new OverlayColourProvider(OverlayColourScheme.Blue);

        [Resolved]
        private LyricEditState state { get; set; } = null!;

        [Resolved]
        private EditorBeatmap editorBeatmap { get; set; } = null!;

        [Resolved]
        private EditorClock editorClock { get; set; } = null!;
        private bool caretInVoid;

        private FormTextBox startBox = null!;
        private FormTextBox endBox = null!;
        private OsuSpriteText windowReadout = null!;

        private TypeBeatHitObject? boundLine;
        private double boundStart;
        private double boundEnd;
        private double boundWindow;
        private bool committing;

        public LineTimingFields()
        {
            RelativeSizeAxes = Axes.X;
            AutoSizeAxes = Axes.Y;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            InternalChild = new FillFlowContainer
            {
                RelativeSizeAxes = Axes.X,
                AutoSizeAxes = Axes.Y,
                Direction = FillDirection.Vertical,
                Spacing = new Vector2(0, 4),
                Children = new Drawable[]
                {
                    new GridContainer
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
                                        Caption = "start",
                                        HintText = "Line start as [mm:ss.mmm] or plain ms. Moves the shared boundary with the previous line.",
                                        SelectAllOnFocus = true,
                                    },
                                },
                                new Container
                                {
                                    RelativeSizeAxes = Axes.X,
                                    AutoSizeAxes = Axes.Y,
                                    Padding = new MarginPadding { Left = 4 },
                                    Child = endBox = new FormTextBox
                                    {
                                        Caption = "end (sung)",
                                        HintText = "Sung end (end_ms) as [mm:ss.mmm] or plain ms. The void up to the next line is preserved.",
                                        SelectAllOnFocus = true,
                                    },
                                },
                            },
                        },
                    },
                    windowReadout = new OsuSpriteText
                    {
                        Font = TypeBeatStyle.Mono(12),
                        Colour = TypeBeatStyle.UntypedChar,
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
                windowReadout.Text = string.Empty;
                return;
            }

            /*
            var l = line!.Line;
            if (!ReferenceEquals(boundLine, line) || l.StartTime != boundStart || l.SingEndTime != boundEnd || l.EndTime != boundWindow)
                refresh();
            */

            var l = line!.Line;
            // A pure comparison: asking LineVoidAt here would sort the whole sheet every frame,
            // and the idle editor must allocate nothing (EditorIdleAllocationTest).
            bool inVoid = editorClock.CurrentTime > l.SingEndTime && editorClock.CurrentTime < l.EndTime;

            if (!ReferenceEquals(boundLine, line) || l.StartTime != boundStart || l.SingEndTime != boundEnd
                || l.EndTime != boundWindow || inVoid != caretInVoid)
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
            boundWindow = line.Line.EndTime;
            setText(startBox, LineTimingText.FormatTimecode(boundStart));
            setText(endBox, LineTimingText.FormatTimecode(boundEnd));

            caretInVoid = editorClock.CurrentTime > boundEnd && editorClock.CurrentTime < boundWindow;
            windowReadout.Text = LineTimingText.DescribeWindow(boundEnd, boundWindow)
                                 + (caretInVoid ? "   (G closes the void)" : string.Empty);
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
