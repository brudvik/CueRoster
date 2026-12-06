using Avalonia.Threading;
using CueRoster.Application.Playback;
using CueRoster.Desktop.Localization;

namespace CueRoster.Desktop.ViewModels;

// The music playing on the floor: its title, how far it has come, and the
// live loudness for the picture that moves with it.
public sealed partial class HallScreenViewModel
{
    // As often as the operator's meters, so the picture moves with the beat.
    private static readonly TimeSpan LevelInterval = TimeSpan.FromMilliseconds(40);

    // Mastered music sits in the top few decibels; a 30 dB window (not the
    // meters' 60) shows its beats as clearly different heights.
    private const double VisualFloorDb = -30;

    private DispatcherTimer? _levelTimer;
    private double _level;

    /// <summary>Gets whether a program track plays on the floor.</summary>
    public bool IsPlayingMusic => _display?.Playing is not null;

    /// <summary>
    /// Gets whether the screen is in its active state: a team's music plays
    /// on the floor, so the team and the track take the whole screen. Between
    /// performances and in breaks it is quiet, with who is next and who gets ready.
    /// </summary>
    public bool IsActive => IsPlayingMusic && _display?.Now is { IsBreak: false };

    /// <summary>Gets whether the next team is the screen's main news: nothing is on the floor yet.</summary>
    public bool IsNextHero => HasNext && !HasNow;

    /// <summary>Gets whether the next team shows under the line on the floor (a break).</summary>
    public bool IsNextAfterNow => HasNext && HasNow;

    /// <summary>Gets the track's title.</summary>
    public string TrackTitle => _display?.Playing?.Title ?? string.Empty;

    /// <summary>Gets which track of how many, such as "Track 2 of 4"; empty for an entry with one track.</summary>
    public string TrackNumberText => _display?.Playing is { Count: > 1 } p ? Localizer.Format("Hall_TrackOf", p.Number, p.Count) : string.Empty;

    /// <summary>Gets how far the track has played, from 0 to 100.</summary>
    public double TrackProgress => (_display?.Playing?.Progress ?? 0) * 100;

    /// <summary>
    /// Gets whether the live picture shows: only for this computer's zone, since
    /// another computer shares its status once a second, too seldom for it.
    /// </summary>
    public bool ShowsVisual => IsPlayingMusic && _source.Key is null;

    /// <summary>Gets the loudness now, from 0 to 1, for the live picture.</summary>
    public double Level
    {
        get => _level;
        private set => SetProperty(ref _level, value);
    }

    private static readonly string[] MusicProperties =
        [nameof(IsPlayingMusic), nameof(IsActive), nameof(IsNextHero), nameof(IsNextAfterNow), nameof(TrackTitle), nameof(TrackNumberText), nameof(TrackProgress), nameof(ShowsVisual), nameof(Caption), nameof(HasCaption)];

    /// <summary>Gets the text of a text cue point just passed, such as "Welcome the team from Bergen".</summary>
    public string Caption => _display?.Caption ?? string.Empty;

    /// <summary>Gets whether a text cue point is shown.</summary>
    public bool HasCaption => !string.IsNullOrEmpty(_display?.Caption);

    private void StartLevels()
    {
        _levelTimer = new DispatcherTimer(LevelInterval, DispatcherPriority.Render, async (_, _) => await PollLevelAsync().ConfigureAwait(true));
        _levelTimer.Start();
    }

    private void StopLevels() => _levelTimer?.Stop();

    private async Task PollLevelAsync()
    {
        if (!ShowsVisual)
        {
            return;
        }

        var levels = await _context.Query(new GetOutputLevels()).ConfigureAwait(true);
        var peak = Math.Max(levels.PeakLeft, levels.PeakRight);
        Level = peak > 0 ? Math.Clamp((20 * Math.Log10(peak) - VisualFloorDb) / -VisualFloorDb, 0, 1) : 0;
    }
}
