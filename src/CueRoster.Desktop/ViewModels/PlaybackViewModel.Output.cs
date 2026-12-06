using CueRoster.Application.Playback;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels;

// The warning shown when the sound output is missing, for example a USB sound
// card that was unplugged during the show.
public sealed partial class PlaybackViewModel
{
    private OutputState _output = OutputState.Ready;
    private string? _outputName;

    /// <summary>Gets whether the sound output needs the operator's attention.</summary>
    public bool HasOutputAlert => _output != OutputState.Ready;

    /// <summary>Gets whether the player can switch to the system default output.</summary>
    public bool CanUseFallback => _output == OutputState.Lost && _outputName is not null;

    /// <summary>Gets what is wrong with the sound output and what happens next.</summary>
    public string OutputAlertText => _output switch
    {
        OutputState.Lost when _outputName is null => Localizer.Get("Output_LostDefault"),
        OutputState.Lost => Localizer.Format("Output_Lost", _outputName),
        OutputState.Fallback => Localizer.Format("Output_Fallback", _outputName ?? string.Empty),
        _ => string.Empty,
    };

    /// <summary>Gets the command that plays on the system default output until the chosen one is back.</summary>
    public RelayCommand UseFallbackCommand { get; private set; } = null!;

    private void CreateOutputCommands() =>
        UseFallbackCommand = Command(() => Context.Send(new UseFallbackOutput()), () => CanUseFallback);

    private void ApplyOutput(PlaybackStatus? status)
    {
        var output = status?.Output ?? OutputState.Ready;
        var name = status?.OutputName;
        if (output == _output && name == _outputName)
        {
            return;
        }

        (_output, _outputName) = (output, name);
        OnPropertyChanged(nameof(HasOutputAlert));
        OnPropertyChanged(nameof(CanUseFallback));
        OnPropertyChanged(nameof(OutputAlertText));
        UseFallbackCommand.RaiseCanExecuteChanged();
    }
}
