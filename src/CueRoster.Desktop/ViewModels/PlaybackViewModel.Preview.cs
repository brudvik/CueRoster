using CueRoster.Application.Playback;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels;

// What plays on the preview output (headphones), shown under the transport.
public sealed partial class PlaybackViewModel
{
    private PreviewStatus _preview = PreviewStatus.Idle;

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
