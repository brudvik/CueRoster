namespace CueRoster.Desktop.ViewModels.Infrastructure;

/// <summary>
/// How much of the interface this computer shows. One instance is shared
/// through <see cref="UiContext"/>, so every page binds to the same switch
/// and follows a change at once, without each view model passing it on.
/// </summary>
public sealed class InterfaceMode : ViewModelBase
{
    private bool _showAdvanced;
    private bool _isShowMode;

    /// <summary>
    /// Gets or sets whether the advanced features are shown: show outputs,
    /// standby for another computer and sequence cue points. Hiding them only
    /// changes what is shown; what is set up keeps working.
    /// </summary>
    public bool ShowAdvanced
    {
        get => _showAdvanced;
        set => SetProperty(ref _showAdvanced, value);
    }

    /// <summary>
    /// Gets or sets whether the window runs the show: the ribbon, the
    /// navigation and everything that edits are hidden, leaving the program,
    /// GO, the playback buttons and the favorites. Off means preparing.
    /// </summary>
    public bool IsShowMode
    {
        get => _isShowMode;
        set
        {
            if (SetProperty(ref _isShowMode, value))
            {
                OnPropertyChanged(nameof(IsPrepareMode));
            }
        }
    }

    /// <summary>Gets whether the window is in the preparing mode, with every editing tool.</summary>
    public bool IsPrepareMode => !_isShowMode;
}
