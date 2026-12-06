using System.ComponentModel;
using CueRoster.Application.Playback;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels;

// Checking the sound outputs before the show: a chime on each so the operator
// hears which speakers it is, and a warning when headphones or the warm-up
// area are set to the hall's own output.
public sealed partial class SettingsViewModel
{
    /// <summary>Gets the command that plays a chime on the show's output.</summary>
    public RelayCommand TestDeviceCommand { get; private set; } = null!;

    /// <summary>Gets the command that plays a chime on the preview output.</summary>
    public RelayCommand TestPreviewCommand { get; private set; } = null!;

    /// <summary>Gets the command that plays a chime on the warm-up output.</summary>
    public RelayCommand TestWarmUpCommand { get; private set; } = null!;

    /// <summary>Gets whether the preview output is the hall's own (preview is then off).</summary>
    public bool PreviewIsShowOutput => IsShowOutput(_previewDevice);

    /// <summary>Gets whether the warm-up output is the hall's own (warm-up music would play in the hall).</summary>
    public bool WarmUpIsShowOutput => IsShowOutput(_warmUpDevice);

    private void CreateOutputChecks()
    {
        TestDeviceCommand = Command(() => Context.Send(new PlayTestTone(_device?.Value)), () => _device is not null);
        TestPreviewCommand = Command(() => Context.Send(new PlayTestTone(_previewDevice?.Value)), () => _previewDevice?.Value is not null);
        TestWarmUpCommand = Command(() => Context.Send(new PlayTestTone(_warmUpDevice?.Value)), () => _warmUpDevice?.Value is not null);
        PropertyChanged += OnOutputChanged;
    }

    private void OnOutputChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(Device) or nameof(PreviewDevice) or nameof(WarmUpDevice))
        {
            TestDeviceCommand.RaiseCanExecuteChanged();
            TestPreviewCommand.RaiseCanExecuteChanged();
            TestWarmUpCommand.RaiseCanExecuteChanged();
            OnPropertyChanged(nameof(PreviewIsShowOutput));
            OnPropertyChanged(nameof(WarmUpIsShowOutput));
        }
    }

    /// <summary>
    /// Whether <paramref name="choice"/> is the device the show plays on. "System
    /// default" is resolved to the device it means, as the player does.
    /// </summary>
    private bool IsShowOutput(SettingChoice? choice)
    {
        if (choice?.Value is not { } name)
        {
            return false;
        }

        var show = _device?.Value;
        if (show is null && _devices.GetDefaultPlaybackDevice() is { } index)
        {
            show = _devices.GetPlaybackDevices().ElementAtOrDefault(index);
        }

        return show == name;
    }
}
