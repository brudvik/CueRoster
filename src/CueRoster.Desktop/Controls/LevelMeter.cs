using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace CueRoster.Desktop.Controls;

/// <summary>
/// A stereo level meter like the one on a mixing desk: two segmented bars
/// (left over right) from -60 to 0 dBFS, green while safe, amber when loud
/// and red near clipping, a thin mark for the recent peak, and a dB scale.
/// </summary>
/// <remarks>
/// The meter only draws. Levels arrive as fractions of the scale (see
/// <see cref="ToFraction"/>); the rise and fall of the bars are worked out in
/// the view model, so the drawing stays simple and cheap at 25 frames a second.
/// </remarks>
public sealed class LevelMeter : Control
{
    /// <summary>The bottom of the scale, in dBFS.</summary>
    public const double FloorDb = -60;

    /// <summary>Defines the <see cref="Left"/> property.</summary>
    public static readonly StyledProperty<double> LeftProperty = AvaloniaProperty.Register<LevelMeter, double>(nameof(Left));

    /// <summary>Defines the <see cref="Right"/> property.</summary>
    public static readonly StyledProperty<double> RightProperty = AvaloniaProperty.Register<LevelMeter, double>(nameof(Right));

    /// <summary>Defines the <see cref="LeftPeak"/> property.</summary>
    public static readonly StyledProperty<double> LeftPeakProperty = AvaloniaProperty.Register<LevelMeter, double>(nameof(LeftPeak));

    /// <summary>Defines the <see cref="RightPeak"/> property.</summary>
    public static readonly StyledProperty<double> RightPeakProperty = AvaloniaProperty.Register<LevelMeter, double>(nameof(RightPeak));

    /// <summary>Defines the <see cref="GoodBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> GoodBrushProperty = AvaloniaProperty.Register<LevelMeter, IBrush?>(nameof(GoodBrush));

    /// <summary>Defines the <see cref="HotBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> HotBrushProperty = AvaloniaProperty.Register<LevelMeter, IBrush?>(nameof(HotBrush));

    /// <summary>Defines the <see cref="ClipBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> ClipBrushProperty = AvaloniaProperty.Register<LevelMeter, IBrush?>(nameof(ClipBrush));

    /// <summary>Defines the <see cref="TrackBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> TrackBrushProperty = AvaloniaProperty.Register<LevelMeter, IBrush?>(nameof(TrackBrush));

    /// <summary>Defines the <see cref="ScaleBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> ScaleBrushProperty = AvaloniaProperty.Register<LevelMeter, IBrush?>(nameof(ScaleBrush));

    private const double HotDb = -18, ClipDb = -6, BarHeight = 7, Gap = 3, SegmentWidth = 3, SegmentGap = 1, ScaleHeight = 12;
    private static readonly double[] ScaleMarks = [-48, -36, -24, -18, -12, -6, -3, 0];

    static LevelMeter() =>
        AffectsRender<LevelMeter>(LeftProperty, RightProperty, LeftPeakProperty, RightPeakProperty,
            GoodBrushProperty, HotBrushProperty, ClipBrushProperty, TrackBrushProperty, ScaleBrushProperty);

    /// <summary>Gets or sets the left level, 0–1 of the scale.</summary>
    public double Left { get => GetValue(LeftProperty); set => SetValue(LeftProperty, value); }

    /// <summary>Gets or sets the right level, 0–1 of the scale.</summary>
    public double Right { get => GetValue(RightProperty); set => SetValue(RightProperty, value); }

    /// <summary>Gets or sets the left recent peak, 0–1 of the scale.</summary>
    public double LeftPeak { get => GetValue(LeftPeakProperty); set => SetValue(LeftPeakProperty, value); }

    /// <summary>Gets or sets the right recent peak, 0–1 of the scale.</summary>
    public double RightPeak { get => GetValue(RightPeakProperty); set => SetValue(RightPeakProperty, value); }

    /// <summary>Gets or sets the colour below -18 dBFS.</summary>
    public IBrush? GoodBrush { get => GetValue(GoodBrushProperty); set => SetValue(GoodBrushProperty, value); }

    /// <summary>Gets or sets the colour from -18 to -6 dBFS.</summary>
    public IBrush? HotBrush { get => GetValue(HotBrushProperty); set => SetValue(HotBrushProperty, value); }

    /// <summary>Gets or sets the colour above -6 dBFS.</summary>
    public IBrush? ClipBrush { get => GetValue(ClipBrushProperty); set => SetValue(ClipBrushProperty, value); }

    /// <summary>Gets or sets the colour of the unlit segments.</summary>
    public IBrush? TrackBrush { get => GetValue(TrackBrushProperty); set => SetValue(TrackBrushProperty, value); }

    /// <summary>Gets or sets the colour of the scale text.</summary>
    public IBrush? ScaleBrush { get => GetValue(ScaleBrushProperty); set => SetValue(ScaleBrushProperty, value); }

    /// <summary>Converts a level in dBFS to its place on the scale.</summary>
    /// <param name="db">The level; below <see cref="FloorDb"/> counts as the floor.</param>
    /// <returns>0 at the floor, 1 at full scale.</returns>
    public static double ToFraction(double db) => Math.Clamp((db - FloorDb) / -FloorDb, 0, 1);

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize) =>
        new(double.IsInfinity(availableSize.Width) ? 200 : availableSize.Width, (2 * BarHeight) + Gap + ScaleHeight + 2);

    /// <inheritdoc />
    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var width = Bounds.Width;
        DrawBar(context, 0, width, Left, LeftPeak);
        DrawBar(context, BarHeight + Gap, width, Right, RightPeak);

        var scaleTop = (2 * BarHeight) + Gap + 2;
        foreach (var db in ScaleMarks)
        {
            var text = new FormattedText(db.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight, Typeface.Default, 9, ScaleBrush);
            var x = Math.Clamp((ToFraction(db) * width) - (text.Width / 2), 0, width - text.Width);
            context.DrawText(text, new Point(x, scaleTop));
        }
    }

    private void DrawBar(DrawingContext context, double top, double width, double level, double peak)
    {
        var segments = (int)(width / (SegmentWidth + SegmentGap));
        var lit = level * segments;
        for (var i = 0; i < segments; i++)
        {
            var db = FloorDb + ((i + 0.5) / segments * -FloorDb);
            var brush = i < lit ? (db >= ClipDb ? ClipBrush : db >= HotDb ? HotBrush : GoodBrush) : TrackBrush;
            context.DrawRectangle(brush, null, new Rect(i * (SegmentWidth + SegmentGap), top, SegmentWidth, BarHeight));
        }

        if (peak > 0.01)
        {
            var db = FloorDb + (peak * -FloorDb);
            var x = Math.Min(width - 2, peak * width);
            context.DrawRectangle(db >= ClipDb ? ClipBrush : db >= HotDb ? HotBrush : GoodBrush, null, new Rect(x, top, 2, BarHeight));
        }
    }
}
