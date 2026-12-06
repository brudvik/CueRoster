using CueRoster.Application.Playback;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels;

// What plays on the preview output (headphones) and in the warm-up area, shown under the transport.
public sealed partial class PlaybackViewModel
{
    private PreviewStatus _preview = PreviewStatus.Idle;
    private PreviewStatus _warmUp = PreviewStatus.Idle;

    /// <summary>Gets whether music plays in the warm-up area.</summary>
    public bool IsWarmingUp => _warmUp.IsPlaying;

    /// <summary>Gets what plays in the warm-up area, with its time.</summary>
    public string WarmUpText => _warmUp.IsPlaying
        ? Localizer.Format("Playback_WarmUp", _warmUp.Title ?? string.Empty, TimeText.Format(_warmUp.Position), TimeText.Format(_warmUp.Length))
        : string.Empty;

    /// <summary>Gets the command that stops the warm-up music.</summary>
    public RelayCommand StopWarmUpCommand { get; private set; } = null!;

    /// <summary>Gets whether something plays on the preview output.</summary>
    public bool IsPreviewing => _preview.IsPlaying;

    /// <summary>Gets what plays on the preview output, with its time.</summary>
    public string PreviewText => _preview.IsPlaying
        ? $"{_preview.Title}   {TimeText.Format(_preview.Position)} / {TimeText.Format(_preview.Length)}"
        : string.Empty;

    /// <summary>Gets the command that stops the preview.</summary>
    public RelayCommand StopPreviewCommand { get; }

    private async Task PollPreviewAsync()
    {
        var warmUp = await Context.Query(new GetWarmUpStatus()).ConfigureAwait(true);
        if (warmUp != _warmUp)
        {
            _warmUp = warmUp;
            OnPropertyChanged(nameof(IsWarmingUp));
            OnPropertyChanged(nameof(WarmUpText));
        }

        var status = await Context.Query(new GetPreviewStatus()).ConfigureAwait(true);
        if (status == _preview)
        {
            return;
        }

        _preview = status;
        OnPropertyChanged(nameof(IsPreviewing));
        OnPropertyChanged(nameof(PreviewText));
    }
}
