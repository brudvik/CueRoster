using CueRoster.Application.Playback;
using CueRoster.Application.Queries;
using CueRoster.Desktop.Localization;

namespace CueRoster.Desktop.ViewModels;

// How far behind the plan the zone being played is, under the GO button.
public sealed partial class PlaybackViewModel
{
    // The delay changes by the minute: every few seconds is plenty.
    private static readonly TimeSpan ScheduleInterval = TimeSpan.FromSeconds(5);

    private DateTimeOffset _nextSchedule;
    private string _delayText = string.Empty;
    private bool _isBehind;

    /// <summary>Raised after the schedule was read again, so the program page can update its times.</summary>
    public event EventHandler? ScheduleRefreshed;

    /// <summary>Gets the delay, such as "12 min behind schedule"; empty when no times are planned.</summary>
    public string DelayText
    {
        get => _delayText;
        private set => SetProperty(ref _delayText, value);
    }

    /// <summary>Gets whether the show is a minute or more behind schedule.</summary>
    public bool IsBehind
    {
        get => _isBehind;
        private set => SetProperty(ref _isBehind, value);
    }

    /// <summary>Reads the schedule now rather than at the next interval, for example after GO.</summary>
    public void RefreshScheduleSoon() => _nextSchedule = DateTimeOffset.MinValue;

    private async Task PollScheduleAsync(PlaybackStatus? status)
    {
        var now = DateTimeOffset.UtcNow;
        if (now < _nextSchedule)
        {
            return;
        }

        _nextSchedule = now + ScheduleInterval;
        var schedule = status?.Zone is { } zone ? await Context.Query(new GetSchedule(zone)).ConfigureAwait(true) : null;
        var minutes = schedule?.Delay is { } delay ? (int)Math.Round(delay.TotalMinutes) : (int?)null;
        DelayText = minutes switch
        {
            null => string.Empty,
            0 => Localizer.Get("Schedule_OnTime"),
            > 0 => Localizer.Format("Schedule_Behind", minutes),
            _ => Localizer.Format("Schedule_Ahead", -minutes),
        };
        IsBehind = minutes > 0;
        ScheduleRefreshed?.Invoke(this, EventArgs.Empty);
    }
}
