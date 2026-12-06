using System.Globalization;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using CueRoster.Desktop.ViewModels;

namespace CueRoster.Desktop.Controls;

/// <summary>A cue point dragged to a new time on the timeline.</summary>
/// <param name="Id">The cue point.</param>
/// <param name="At">Seconds from GO.</param>
public sealed record CueMove(Guid Id, double At);

/// <summary>
/// The sequence of an entry on a timeline, like a simple audio editor: a time
/// ruler, the tracks with their waveforms on two alternating rows (so a
/// crossfade shows as an overlap), waits and pauses as quiet blocks, the end
/// fade as a ramp, cue points as flags and the play position as a line.
/// A click sets the position, a double-click adds a cue point, and a flag can
/// be dragged.
/// </summary>
public sealed partial class SequenceTimeline : Control
{
    private const double Pad = 12, RulerHeight = 22, FlagHeight = 18, RowGap = 6;
    private Guid? _dragging;

    static SequenceTimeline() =>
        AffectsRender<SequenceTimeline>(LayoutProperty, PlayheadProperty, TrackBrushProperty, WaveBrushProperty, WaitBrushProperty,
            CueBrushProperty, PlayheadBrushProperty, TextBrushProperty, FadeBrushProperty);

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize) =>
        new(double.IsInfinity(availableSize.Width) ? 800 : availableSize.Width, double.IsInfinity(availableSize.Height) ? 220 : availableSize.Height);

    private double Scale => (Bounds.Width - (2 * Pad)) / Math.Max(1, Layout?.Length ?? 1);

    private double X(double seconds) => Pad + (seconds * Scale);

    private double SecondsAt(Point point) => Math.Clamp((point.X - Pad) / Scale, 0, Layout?.Length ?? 0);

    private (double Top, double Height) Row(int trackIndex)
    {
        var top = RulerHeight + FlagHeight;
        var height = (Bounds.Height - top - RowGap - 4) / 2;
        return (top + ((trackIndex % 2) * (height + RowGap)), height);
    }

    /// <inheritdoc />
    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (Layout is not { Length: > 0 } layout)
        {
            return;
        }

        DrawRuler(context, layout.Length);
        var laneTop = RulerHeight + FlagHeight;
        foreach (var segment in layout.Segments)
        {
            var (x1, x2) = (X(segment.From), Math.Max(X(segment.From) + 2, X(segment.To)));
            switch (segment.Kind)
            {
                case TimelineKind.Wait or TimelineKind.Pause:
                    var block = new Rect(x1, laneTop, x2 - x1, Bounds.Height - laneTop - 4);
                    context.DrawRectangle(WaitBrush, null, block, 6, 6);
                    DrawText(context, segment.Label, block.Center.X, block.Center.Y, centre: true);
                    break;
                case TimelineKind.Track:
                    DrawTrack(context, segment, x1, x2);
                    break;
                case TimelineKind.Crossfade or TimelineKind.Hold:
                    break;   // drawn after the tracks, on top of them
                case TimelineKind.FadeOut:
                    var (top, height) = Row(segment.TrackIndex);
                    var ramp = new StreamGeometry();
                    using (var g = ramp.Open())
                    {
                        g.BeginFigure(new Point(x1, top), true);
                        g.LineTo(new Point(x2, top + height));
                        g.LineTo(new Point(x2, top));
                        g.EndFigure(true);
                    }

                    context.DrawGeometry(FadeBrush, null, ramp);
                    break;
            }
        }

        foreach (var crossfade in layout.Segments.Where(s => s.Kind == TimelineKind.Crossfade))
        {
            DrawPill(context, $"⤫ {crossfade.Label}", (X(crossfade.From) + X(crossfade.To)) / 2, Row(1).Top - (RowGap / 2));
        }

        // A stop: a line through both rows, and "⏸ GO" where the next track waits
        foreach (var hold in layout.Segments.Where(s => s.Kind == TimelineKind.Hold))
        {
            var x = X(hold.From);
            context.DrawLine(new Pen(PlayheadBrush, 2, new DashStyle([3, 3], 0)), new Point(x, laneTop), new Point(x, Bounds.Height - 4));
            DrawPill(context, $"‖ {hold.Label}", x, Row(1).Top - (RowGap / 2));
        }

        foreach (var cue in layout.Cues)
        {
            DrawCue(context, cue);
        }

        if (Playhead is { } at)
        {
            context.DrawRectangle(PlayheadBrush, null, new Rect(X(at) - 1, 0, 2, Bounds.Height));
        }
    }

    private void DrawTrack(DrawingContext context, TimelineSegment segment, double x1, double x2)
    {
        var (top, height) = Row(segment.TrackIndex);
        var box = new Rect(x1, top, x2 - x1, height);
        context.DrawRectangle(TrackBrush, null, box, 6, 6);
        if (segment.Peaks is { Length: > 0 } peaks)
        {
            const double Bar = 2, Gap = 1;
            var middle = top + (height / 2) + 6;
            var half = (height / 2) - 10;
            var bars = Math.Max(1, (int)((x2 - x1 - 4) / (Bar + Gap)));
            for (var i = 0; i < bars; i++)
            {
                var from = segment.FileFrom + ((segment.FileTo - segment.FileFrom) * i / bars);
                var to = segment.FileFrom + ((segment.FileTo - segment.FileFrom) * (i + 1) / bars);
                var level = Loudest(peaks, from, to);
                var h = Math.Max(1, Math.Sqrt(level) * half);
                context.DrawRectangle(WaveBrush, null, new Rect(x1 + 2 + (i * (Bar + Gap)), middle - h, Bar, h * 2));
            }
        }

        using (context.PushClip(box))
        {
            DrawText(context, $"{segment.TrackIndex + 1}. {segment.Label}", x1 + 6, top + 3, centre: false, bold: true);
        }
    }

    private void DrawCue(DrawingContext context, TimelineCue cue)
    {
        var x = X(cue.At);
        var width = cue.IsSelected ? 3 : 2;
        context.DrawRectangle(CueBrush, null, new Rect(x - (width / 2.0), RulerHeight, width, Bounds.Height - RulerHeight));
        var text = Text(cue.Name, bold: cue.IsSelected);
        var flag = new Rect(x, RulerHeight, text.Width + 10, FlagHeight - 2);
        context.DrawRectangle(CueBrush, null, flag, 3, 3);
        text.SetForegroundBrush(Brushes.White);
        context.DrawText(text, new Point(x + 5, RulerHeight + ((FlagHeight - 2 - text.Height) / 2)));
    }

    /// <summary>A label on a small rounded background, centred on a point.</summary>
    private void DrawPill(DrawingContext context, string text, double x, double y)
    {
        var formatted = Text(text, bold: true);
        var box = new Rect(x - (formatted.Width / 2) - 6, y - (formatted.Height / 2) - 2, formatted.Width + 12, formatted.Height + 4);
        context.DrawRectangle(WaitBrush, null, box, 8, 8);
        context.DrawText(formatted, new Point(box.X + 6, box.Y + 2));
    }

    private void DrawRuler(DrawingContext context, double length)
    {
        // A tick every 5, 10, 30 or 60 seconds, so labels never crowd.
        var step = new[] { 5.0, 10, 30, 60, 120 }.FirstOrDefault(s => s * Scale >= 60, 300);
        for (var t = 0.0; t <= length + 0.01; t += step)
        {
            context.DrawRectangle(TextBrush, null, new Rect(X(t), RulerHeight - 6, 1, 6));
            DrawText(context, $"{(int)t / 60}:{(int)t % 60:00}", X(t) + 3, 2, centre: false);
        }
    }

    private static float Loudest(float[] peaks, double from, double to)
    {
        var a = Math.Clamp((int)(from * peaks.Length), 0, peaks.Length - 1);
        var b = Math.Clamp((int)Math.Ceiling(to * peaks.Length), a + 1, peaks.Length);
        var loudest = 0f;
        for (var i = a; i < b; i++)
        {
            loudest = Math.Max(loudest, peaks[i]);
        }

        return loudest;
    }

    private FormattedText Text(string text, bool bold = false) =>
        new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface(FontFamily.Default, FontStyle.Normal, bold ? FontWeight.SemiBold : FontWeight.Normal), 11, TextBrush);

    private void DrawText(DrawingContext context, string text, double x, double y, bool centre, bool bold = false)
    {
        var formatted = Text(text, bold);
        context.DrawText(formatted, centre ? new Point(x - (formatted.Width / 2), y - (formatted.Height / 2)) : new Point(x, y));
    }

    /// <inheritdoc />
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPointerPressed(e);
        var point = e.GetPosition(this);
        var seconds = SecondsAt(point);
        if (e.ClickCount >= 2)
        {
            Run(AddCueCommand, seconds);
            e.Handled = true;
            return;
        }

        // A press on (or right next to) a flag picks it up.
        var cue = Layout?.Cues.Where(c => Math.Abs(X(c.At) - point.X) <= 6 || (point.Y < RulerHeight + FlagHeight && point.X >= X(c.At) && point.X <= X(c.At) + 60))
            .OrderBy(c => Math.Abs(X(c.At) - point.X)).FirstOrDefault();
        if (cue is not null)
        {
            _dragging = cue.Id;
            e.Pointer.Capture(this);
            Run(SelectCueCommand, cue.Id);
        }
        else
        {
            Run(PickCommand, seconds);
        }

        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPointerMoved(e);
        if (_dragging is { } id && Layout is { } layout)
        {
            // Shown at once; stored when the pointer is released.
            var at = SecondsAt(e.GetPosition(this));
            SetCurrentValue(LayoutProperty, layout with { Cues = [.. layout.Cues.Select(c => c.Id == id ? c with { At = at } : c)] });
            e.Handled = true;
        }
    }

    /// <inheritdoc />
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPointerReleased(e);
        if (_dragging is { } id)
        {
            _dragging = null;
            e.Pointer.Capture(null);
            Run(MoveCueCommand, new CueMove(id, SecondsAt(e.GetPosition(this))));
            e.Handled = true;
        }
    }

    private static void Run(ICommand? command, object parameter)
    {
        if (command?.CanExecute(parameter) == true)
        {
            command.Execute(parameter);
        }
    }
}
