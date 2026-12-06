using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace CueRoster.Desktop.Controls;

/// <summary>
/// A live picture of the music for the hall screen: the loudness of the last
/// few seconds as bars mirrored around a centre line, newest on the right,
/// scrolling left as the music plays. A bar is added at a steady pace from
/// <see cref="Level"/>, so it moves with the music (a beat shows as a tall
/// bar) without needing a spectrum analysis.
/// </summary>
public sealed class MusicVisual : Control
{
    /// <summary>Defines <see cref="Level"/>.</summary>
    public static readonly StyledProperty<double> LevelProperty = AvaloniaProperty.Register<MusicVisual, double>(nameof(Level));

    /// <summary>Defines <see cref="BarBrush"/>.</summary>
    public static readonly StyledProperty<IBrush?> BarBrushProperty = AvaloniaProperty.Register<MusicVisual, IBrush?>(nameof(BarBrush));

    /// <summary>Defines <see cref="Bars"/>.</summary>
    public static readonly StyledProperty<int> BarsProperty = AvaloniaProperty.Register<MusicVisual, int>(nameof(Bars), 96);

    // A bar every 40 ms: about four seconds across with the default 96 bars.
    private static readonly TimeSpan Step = TimeSpan.FromMilliseconds(40);

    // The newest bars, oldest first; a level of zero still draws a thin line.
    private readonly Queue<double> _history = new();
    private DispatcherTimer? _timer;

    static MusicVisual() => AffectsRender<MusicVisual>(BarBrushProperty);

    /// <summary>Gets or sets the loudness now, from 0 (silence) to 1.</summary>
    public double Level
    {
        get => GetValue(LevelProperty);
        set => SetValue(LevelProperty, value);
    }

    /// <summary>Gets or sets the colour of the bars (the newest are drawn solid, older ones fainter).</summary>
    public IBrush? BarBrush
    {
        get => GetValue(BarBrushProperty);
        set => SetValue(BarBrushProperty, value);
    }

    /// <summary>Gets or sets how many bars fit across.</summary>
    public int Bars
    {
        get => GetValue(BarsProperty);
        set => SetValue(BarsProperty, value);
    }

    /// <inheritdoc />
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _timer = new DispatcherTimer(Step, DispatcherPriority.Render, (_, _) => AddBar());
        _timer.Start();
    }

    /// <inheritdoc />
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _timer?.Stop();
        _timer = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void AddBar()
    {
        if (!IsEffectivelyVisible)
        {
            _history.Clear();   // starts empty the next time music plays
            return;
        }

        _history.Enqueue(Math.Clamp(Level, 0, 1));
        while (_history.Count > Math.Max(1, Bars))
        {
            _history.Dequeue();
        }

        InvalidateVisual();
    }

    /// <inheritdoc />
    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (BarBrush is not { } brush || Bounds.Width <= 0 || Bounds.Height <= 0)
        {
            return;
        }

        var count = Math.Max(1, Bars);
        var slot = Bounds.Width / count;
        var width = Math.Max(1, slot * 0.6);
        var middle = Bounds.Height / 2;
        var values = _history.ToArray();

        // Right-aligned: the newest bar is at the right edge.
        for (var i = 0; i < values.Length; i++)
        {
            var age = values.Length - 1 - i;
            var x = Bounds.Width - ((age + 1) * slot) + ((slot - width) / 2);

            // A gentle curve makes quiet passages visible and loud ones fill the height.
            var half = Math.Max(1.5, Math.Pow(values[i], 2.2) * (middle - 2));
            using (context.PushOpacity(1 - (0.75 * age / count)))
            {
                context.DrawRectangle(brush, null, new Rect(x, middle - half, width, half * 2), width / 2, width / 2);
            }
        }
    }
}
