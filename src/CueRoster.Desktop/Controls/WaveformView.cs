using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace CueRoster.Desktop.Controls;

/// <summary>
/// The waveform of the music that plays: the part already played in the
/// accent colour, the rest in a quiet colour, the parts cut off by the
/// track's start and end points faint, a line where the entry reaches its
/// maximum time, and the play position. Clicking seeks, when allowed.
/// </summary>
/// <remarks>
/// Positions are fractions of the whole file (0–1), so the control needs no
/// times and can be tested by eye with any values.
/// </remarks>
public sealed class WaveformView : Control
{
    /// <summary>Defines the <see cref="Peaks"/> property.</summary>
    public static readonly StyledProperty<float[]?> PeaksProperty = AvaloniaProperty.Register<WaveformView, float[]?>(nameof(Peaks));

    /// <summary>Defines the <see cref="Start"/> property.</summary>
    public static readonly StyledProperty<double> StartProperty = AvaloniaProperty.Register<WaveformView, double>(nameof(Start));

    /// <summary>Defines the <see cref="End"/> property.</summary>
    public static readonly StyledProperty<double> EndProperty = AvaloniaProperty.Register<WaveformView, double>(nameof(End), 1);

    /// <summary>Defines the <see cref="Position"/> property.</summary>
    public static readonly StyledProperty<double> PositionProperty = AvaloniaProperty.Register<WaveformView, double>(nameof(Position));

    /// <summary>Defines the <see cref="Marker"/> property.</summary>
    public static readonly StyledProperty<double?> MarkerProperty = AvaloniaProperty.Register<WaveformView, double?>(nameof(Marker));

    /// <summary>Defines the <see cref="PlayedBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> PlayedBrushProperty = AvaloniaProperty.Register<WaveformView, IBrush?>(nameof(PlayedBrush));

    /// <summary>Defines the <see cref="WaveBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> WaveBrushProperty = AvaloniaProperty.Register<WaveformView, IBrush?>(nameof(WaveBrush));

    /// <summary>Defines the <see cref="TrimmedBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> TrimmedBrushProperty = AvaloniaProperty.Register<WaveformView, IBrush?>(nameof(TrimmedBrush));

    /// <summary>Defines the <see cref="MarkerBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> MarkerBrushProperty = AvaloniaProperty.Register<WaveformView, IBrush?>(nameof(MarkerBrush));

    /// <summary>Defines the <see cref="SeekCommand"/> property.</summary>
    public static readonly StyledProperty<ICommand?> SeekCommandProperty = AvaloniaProperty.Register<WaveformView, ICommand?>(nameof(SeekCommand));

    /// <summary>Defines the <see cref="IsEditable"/> property.</summary>
    public static readonly StyledProperty<bool> IsEditableProperty = AvaloniaProperty.Register<WaveformView, bool>(nameof(IsEditable));

    private const double BarWidth = 2, BarGap = 1, HandleWidth = 3, TabSize = 10;
    private Handle _dragging;

    static WaveformView() =>
        AffectsRender<WaveformView>(PeaksProperty, StartProperty, EndProperty, PositionProperty, MarkerProperty,
            PlayedBrushProperty, WaveBrushProperty, TrimmedBrushProperty, MarkerBrushProperty, IsEditableProperty);

    private enum Handle
    {
        None,
        Start,
        End,
    }

    /// <summary>
    /// Gets or sets whether the start and end points are drawn as handles that
    /// can be dragged (bind <see cref="Start"/> and <see cref="End"/> two-way).
    /// Editing replaces seeking.
    /// </summary>
    public bool IsEditable { get => GetValue(IsEditableProperty); set => SetValue(IsEditableProperty, value); }

    /// <summary>Gets or sets the loudest sample of each slice of the file; <see langword="null"/> draws a flat line.</summary>
    public float[]? Peaks { get => GetValue(PeaksProperty); set => SetValue(PeaksProperty, value); }

    /// <summary>Gets or sets where the track starts in the file, 0–1.</summary>
    public double Start { get => GetValue(StartProperty); set => SetValue(StartProperty, value); }

    /// <summary>Gets or sets where the track ends in the file, 0–1.</summary>
    public double End { get => GetValue(EndProperty); set => SetValue(EndProperty, value); }

    /// <summary>Gets or sets the play position in the file, 0–1.</summary>
    public double Position { get => GetValue(PositionProperty); set => SetValue(PositionProperty, value); }

    /// <summary>Gets or sets where the entry reaches its maximum time, 0–1, or <see langword="null"/>.</summary>
    public double? Marker { get => GetValue(MarkerProperty); set => SetValue(MarkerProperty, value); }

    /// <summary>Gets or sets the colour of the part played.</summary>
    public IBrush? PlayedBrush { get => GetValue(PlayedBrushProperty); set => SetValue(PlayedBrushProperty, value); }

    /// <summary>Gets or sets the colour of the part still to play.</summary>
    public IBrush? WaveBrush { get => GetValue(WaveBrushProperty); set => SetValue(WaveBrushProperty, value); }

    /// <summary>Gets or sets the colour of the parts cut off by the start and end points.</summary>
    public IBrush? TrimmedBrush { get => GetValue(TrimmedBrushProperty); set => SetValue(TrimmedBrushProperty, value); }

    /// <summary>Gets or sets the colour of the maximum-time line.</summary>
    public IBrush? MarkerBrush { get => GetValue(MarkerBrushProperty); set => SetValue(MarkerBrushProperty, value); }

    /// <summary>Gets or sets the command run with the clicked position (0–1 of the file); none disables seeking.</summary>
    public ICommand? SeekCommand { get => GetValue(SeekCommandProperty); set => SetValue(SeekCommandProperty, value); }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize) =>
        new(double.IsInfinity(availableSize.Width) ? 300 : availableSize.Width, double.IsInfinity(availableSize.Height) ? 56 : availableSize.Height);

    /// <inheritdoc />
    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var (width, height) = (Bounds.Width, Bounds.Height);
        var middle = height / 2;
        var bars = Math.Max(1, (int)(width / (BarWidth + BarGap)));
        for (var i = 0; i < bars; i++)
        {
            var at = (i + 0.5) / bars;
            var level = Peaks is { Length: > 0 } peaks ? Loudest(peaks, i, bars) : 0f;
            // Square root, like a DAW's display: quiet passages stay visible next to loud ones.
            var half = Math.Max(1, Math.Sqrt(level) * (middle - 1));
            var brush = at < Start || at > End ? TrimmedBrush : at <= Position ? PlayedBrush : WaveBrush;
            context.DrawRectangle(brush, null, new Rect(i * (BarWidth + BarGap), middle - half, BarWidth, half * 2));
        }

        if (Marker is { } marker && marker is > 0 and < 1)
        {
            context.DrawRectangle(MarkerBrush, null, new Rect((marker * width) - 1, 0, 2, height));
        }

        if (Position > 0)
        {
            context.DrawRectangle(PlayedBrush, null, new Rect(Math.Min(width - 2, Position * width), 0, 2, height));
        }

        if (IsEditable)
        {
            // A handle with a tab at the top, like the trim handles of an audio editor.
            foreach (var at in new[] { Start, End })
            {
                var x = Math.Clamp((at * width) - (HandleWidth / 2), 0, width - HandleWidth);
                context.DrawRectangle(MarkerBrush, null, new Rect(x, 0, HandleWidth, height));
                var tab = Math.Clamp(x + (HandleWidth / 2) - (TabSize / 2), 0, width - TabSize);
                context.DrawRectangle(MarkerBrush, null, new Rect(tab, 0, TabSize, TabSize), 2, 2);
            }
        }
    }

    /// <inheritdoc />
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPointerMoved(e);
        if (_dragging != Handle.None)
        {
            MoveHandle(_dragging, FractionAt(e));
            e.Handled = true;
        }
    }

    /// <inheritdoc />
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPointerReleased(e);
        if (_dragging != Handle.None)
        {
            _dragging = Handle.None;
            e.Pointer.Capture(null);
            e.Handled = true;
        }
    }

    private double FractionAt(PointerEventArgs e) => Math.Clamp(e.GetPosition(this).X / Math.Max(1, Bounds.Width), 0, 1);

    /// <summary>Moves a handle; the start always stays a little before the end.</summary>
    private void MoveHandle(Handle handle, double at)
    {
        const double MinGap = 0.002;
        if (handle == Handle.Start)
        {
            SetCurrentValue(StartProperty, Math.Min(at, End - MinGap));
        }
        else
        {
            SetCurrentValue(EndProperty, Math.Max(at, Start + MinGap));
        }
    }

    /// <inheritdoc />
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPointerPressed(e);
        var at = FractionAt(e);
        if (IsEditable)
        {
            // The nearer handle follows the pointer from here.
            _dragging = Math.Abs(at - Start) <= Math.Abs(at - End) ? Handle.Start : Handle.End;
            MoveHandle(_dragging, at);
            e.Pointer.Capture(this);
            e.Handled = true;
            return;
        }

        if (SeekCommand is { } command && command.CanExecute(at))
        {
            command.Execute(at);
            e.Handled = true;
        }
    }

    /// <summary>The loudest peak of the slices that fall in bar <paramref name="bar"/>.</summary>
    private static float Loudest(float[] peaks, int bar, int bars)
    {
        var from = bar * peaks.Length / bars;
        var to = Math.Max(from + 1, (bar + 1) * peaks.Length / bars);
        var loudest = 0f;
        for (var i = from; i < to && i < peaks.Length; i++)
        {
            loudest = Math.Max(loudest, peaks[i]);
        }

        return loudest;
    }
}
