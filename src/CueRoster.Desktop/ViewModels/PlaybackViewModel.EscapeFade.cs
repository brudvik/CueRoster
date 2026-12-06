using Avalonia.Threading;

namespace CueRoster.Desktop.ViewModels;

// Escape fades out only when pressed twice. Most people press Escape to close
// or leave something, and a single stray press must never fade a team's
// music; the first press says what a second one does.
public sealed partial class PlaybackViewModel
{
    /// <summary>How long after the first Escape a second one fades out.</summary>
    public static readonly TimeSpan EscapeWindow = TimeSpan.FromSeconds(2);

    private DispatcherTimer? _escapeTimer;
    private bool _isEscapeArmed;

    /// <summary>Gets whether one Escape was pressed while music plays, so the panel says to press it again.</summary>
    public bool IsEscapeArmed
    {
        get => _isEscapeArmed;
        private set => SetProperty(ref _isEscapeArmed, value);
    }

    /// <summary>
    /// Handles Escape: the first press while music plays arms the fade and
    /// shows a hint; a second press within <see cref="EscapeWindow"/> fades out.
    /// </summary>
    /// <returns>Whether the key was used (music plays).</returns>
    public bool PressEscape()
    {
        if (!FadeOutCommand.CanExecute(null))
        {
            IsEscapeArmed = false;
            return false;
        }

        if (IsEscapeArmed)
        {
            DisarmEscape();
            FadeOutCommand.TryExecute();
            return true;
        }

        IsEscapeArmed = true;
        _escapeTimer ??= new DispatcherTimer(EscapeWindow, DispatcherPriority.Background, (_, _) => DisarmEscape());
        _escapeTimer.Stop();
        _escapeTimer.Start();
        return true;
    }

    private void DisarmEscape()
    {
        _escapeTimer?.Stop();
        IsEscapeArmed = false;
    }
}
