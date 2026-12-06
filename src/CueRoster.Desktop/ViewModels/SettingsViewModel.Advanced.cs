using CueRoster.Application.Settings;

namespace CueRoster.Desktop.ViewModels;

// The "advanced features" switch. Saved per computer, and shown at once on
// every page through the shared interface mode.
public sealed partial class SettingsViewModel
{
    /// <summary>
    /// Gets or sets whether the advanced features (show outputs, standby,
    /// sequence cue points) are shown on this computer.
    /// </summary>
    public bool ShowAdvanced
    {
        get => Context.Mode.ShowAdvanced;
        set
        {
            if (Context.Mode.ShowAdvanced == value)
            {
                return;
            }

            Context.Mode.ShowAdvanced = value;
            OnPropertyChanged();
            if (!_loading)
            {
                _ = Context.RunAsync(() => Context.Send(new SetShowAdvanced(value)));
            }
        }
    }
}
