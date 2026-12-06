using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace CueRoster.Desktop.Controls;

// Zoom and beats. Zoomed in, the timeline is wider than the window and sits
// in a horizontal ScrollViewer: its width is the viewport times the zoom.
// Ctrl + mouse wheel zooms around the pointer; while listening, the view
// follows the play position. Beats show as faint lines through the tracks.
public sealed partial class SequenceTimeline
{
    /// <summary>Defines <see cref="Zoom"/>.</summary>
    public static readonly StyledProperty<double> ZoomProperty =
        AvaloniaProperty.Register<SequenceTimeline, double>(nameof(Zoom), 1, defaultBindingMode: BindingMode.TwoWay);

    /// <summary>Defines <see cref="BeatBrush"/>.</summary>
    public static readonly StyledProperty<IBrush?> BeatBrushProperty = AvaloniaProperty.Register<SequenceTimeline, IBrush?>(nameof(BeatBrush));

    private ScrollViewer? _scroll;

    /// <summary>Gets or sets how far the timeline is zoomed in: 1 fits the whole entry, up to 16.</summary>
    public double Zoom
    {
        get => GetValue(ZoomProperty);
        set => SetValue(ZoomProperty, value);
    }

    /// <summary>Gets or sets the brush of the beat lines.</summary>
    public IBrush? BeatBrush
    {
        get => GetValue(BeatBrushProperty);
        set => SetValue(BeatBrushProperty, value);
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        var viewport = _scroll?.Viewport.Width is > 0 and var w ? w : availableSize.Width;
        var width = double.IsInfinity(viewport) ? 800 : viewport * Math.Clamp(Zoom, 1, 16);
        return new Size(width, double.IsInfinity(availableSize.Height) ? 220 : availableSize.Height);
    }

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _scroll = this.FindAncestorOfType<ScrollViewer>();
        if (_scroll is not null)
        {
            _scroll.PropertyChanged += OnScrollChanged;
        }
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (_scroll is not null)
        {
            _scroll.PropertyChanged -= OnScrollChanged;
            _scroll = null;
        }
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        ArgumentNullException.ThrowIfNull(change);
        base.OnPropertyChanged(change);
        if (change.Property == ZoomProperty)
        {
            InvalidateMeasure();
        }
        else if (change.Property == PlayheadProperty && Playhead is { } at && Zoom > 1 && _scroll is { } scroll)
        {
            // Keep the play position in view while listening.
            var x = X(at);
            if (x < scroll.Offset.X || x > scroll.Offset.X + scroll.Viewport.Width - 40)
            {
                scroll.Offset = new Vector(Math.Max(0, x - 80), scroll.Offset.Y);
            }
        }
    }

    /// <inheritdoc />
    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (!e.KeyModifiers.HasFlag(KeyModifiers.Control) || _scroll is not { } scroll)
        {
            base.OnPointerWheelChanged(e);
            return;
        }

        // Zoom around the pointer: the time under it stays under it.
        var point = e.GetPosition(this);
        var seconds = SecondsAt(point);
        var onScreen = point.X - scroll.Offset.X;
        SetCurrentValue(ZoomProperty, Math.Clamp(Zoom * (e.Delta.Y > 0 ? 1.25 : 0.8), 1, 16));
        Dispatcher.UIThread.Post(() => scroll.Offset = new Vector(Math.Max(0, X(seconds) - onScreen), scroll.Offset.Y), DispatcherPriority.Render);
        e.Handled = true;
    }

    private void OnScrollChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == ScrollViewer.ViewportProperty)
        {
            InvalidateMeasure();
        }
    }

    /// <summary>A faint line through the tracks at every beat (when beats are far enough apart to see).</summary>
    private void DrawBeats(DrawingContext context)
    {
        if (Layout is not { Beats.Count: > 0 } layout || BeatBrush is not { } brush)
        {
            return;
        }

        var top = RulerHeight + FlagHeight;
        var last = double.MinValue;
        foreach (var beat in layout.Beats)
        {
            var x = X(beat);
            if (x - last >= 4)
            {
                context.DrawRectangle(brush, null, new Rect(x, top, 1, Bounds.Height - top - 4));
                last = x;
            }
        }
    }
}
