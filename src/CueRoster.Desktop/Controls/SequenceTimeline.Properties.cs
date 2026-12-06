using System.Windows.Input;
using Avalonia;
using Avalonia.Media;
using CueRoster.Desktop.ViewModels;

namespace CueRoster.Desktop.Controls;

// The timeline's bindable properties: what to draw, the colours and the commands.
public sealed partial class SequenceTimeline
{
    /// <summary>Defines the <see cref="Layout"/> property.</summary>
    public static readonly StyledProperty<SequenceLayout?> LayoutProperty = AvaloniaProperty.Register<SequenceTimeline, SequenceLayout?>(nameof(Layout));

    /// <summary>Defines the <see cref="Playhead"/> property.</summary>
    public static readonly StyledProperty<double?> PlayheadProperty = AvaloniaProperty.Register<SequenceTimeline, double?>(nameof(Playhead));

    /// <summary>Defines the <see cref="TrackBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> TrackBrushProperty = AvaloniaProperty.Register<SequenceTimeline, IBrush?>(nameof(TrackBrush));

    /// <summary>Defines the <see cref="WaveBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> WaveBrushProperty = AvaloniaProperty.Register<SequenceTimeline, IBrush?>(nameof(WaveBrush));

    /// <summary>Defines the <see cref="WaitBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> WaitBrushProperty = AvaloniaProperty.Register<SequenceTimeline, IBrush?>(nameof(WaitBrush));

    /// <summary>Defines the <see cref="FadeBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> FadeBrushProperty = AvaloniaProperty.Register<SequenceTimeline, IBrush?>(nameof(FadeBrush));

    /// <summary>Defines the <see cref="CueBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> CueBrushProperty = AvaloniaProperty.Register<SequenceTimeline, IBrush?>(nameof(CueBrush));

    /// <summary>Defines the <see cref="PlayheadBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> PlayheadBrushProperty = AvaloniaProperty.Register<SequenceTimeline, IBrush?>(nameof(PlayheadBrush));

    /// <summary>Defines the <see cref="TextBrush"/> property.</summary>
    public static readonly StyledProperty<IBrush?> TextBrushProperty = AvaloniaProperty.Register<SequenceTimeline, IBrush?>(nameof(TextBrush));

    /// <summary>Defines the <see cref="PickCommand"/> property.</summary>
    public static readonly StyledProperty<ICommand?> PickCommandProperty = AvaloniaProperty.Register<SequenceTimeline, ICommand?>(nameof(PickCommand));

    /// <summary>Defines the <see cref="AddCueCommand"/> property.</summary>
    public static readonly StyledProperty<ICommand?> AddCueCommandProperty = AvaloniaProperty.Register<SequenceTimeline, ICommand?>(nameof(AddCueCommand));

    /// <summary>Defines the <see cref="SelectCueCommand"/> property.</summary>
    public static readonly StyledProperty<ICommand?> SelectCueCommandProperty = AvaloniaProperty.Register<SequenceTimeline, ICommand?>(nameof(SelectCueCommand));

    /// <summary>Defines the <see cref="MoveCueCommand"/> property.</summary>
    public static readonly StyledProperty<ICommand?> MoveCueCommandProperty = AvaloniaProperty.Register<SequenceTimeline, ICommand?>(nameof(MoveCueCommand));

    /// <summary>Gets or sets the laid-out sequence.</summary>
    public SequenceLayout? Layout { get => GetValue(LayoutProperty); set => SetValue(LayoutProperty, value); }

    /// <summary>Gets or sets the play position in seconds from GO, or <see langword="null"/> for none.</summary>
    public double? Playhead { get => GetValue(PlayheadProperty); set => SetValue(PlayheadProperty, value); }

    /// <summary>Gets or sets the background of a track.</summary>
    public IBrush? TrackBrush { get => GetValue(TrackBrushProperty); set => SetValue(TrackBrushProperty, value); }

    /// <summary>Gets or sets the colour of the waveform.</summary>
    public IBrush? WaveBrush { get => GetValue(WaveBrushProperty); set => SetValue(WaveBrushProperty, value); }

    /// <summary>Gets or sets the colour of waits and pauses.</summary>
    public IBrush? WaitBrush { get => GetValue(WaitBrushProperty); set => SetValue(WaitBrushProperty, value); }

    /// <summary>Gets or sets the colour of the end fade's ramp (best partly transparent).</summary>
    public IBrush? FadeBrush { get => GetValue(FadeBrushProperty); set => SetValue(FadeBrushProperty, value); }

    /// <summary>Gets or sets the colour of cue points.</summary>
    public IBrush? CueBrush { get => GetValue(CueBrushProperty); set => SetValue(CueBrushProperty, value); }

    /// <summary>Gets or sets the colour of the play position.</summary>
    public IBrush? PlayheadBrush { get => GetValue(PlayheadBrushProperty); set => SetValue(PlayheadBrushProperty, value); }

    /// <summary>Gets or sets the colour of text and the ruler.</summary>
    public IBrush? TextBrush { get => GetValue(TextBrushProperty); set => SetValue(TextBrushProperty, value); }

    /// <summary>Gets or sets the command run with the clicked time (seconds from GO).</summary>
    public ICommand? PickCommand { get => GetValue(PickCommandProperty); set => SetValue(PickCommandProperty, value); }

    /// <summary>Gets or sets the command run with the double-clicked time, to add a cue point.</summary>
    public ICommand? AddCueCommand { get => GetValue(AddCueCommandProperty); set => SetValue(AddCueCommandProperty, value); }

    /// <summary>Gets or sets the command run with a clicked cue point's identity.</summary>
    public ICommand? SelectCueCommand { get => GetValue(SelectCueCommandProperty); set => SetValue(SelectCueCommandProperty, value); }

    /// <summary>Gets or sets the command run with a <see cref="CueMove"/> when a flag is dropped.</summary>
    public ICommand? MoveCueCommand { get => GetValue(MoveCueCommandProperty); set => SetValue(MoveCueCommandProperty, value); }
}
