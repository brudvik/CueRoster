using CueRoster.Application.Display;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels;

// The countdown of a break GO has passed, with a warning in its last minute
// so the operator can call the next team in time.
public sealed partial class PlaybackViewModel
{
    private BreakCountdown? _break;

    /// <summary>Gets whether a break with a planned length is on the floor.</summary>
    public bool HasBreak => _break is not null;

    /// <summary>Gets whether the break is in its last minute, or over.</summary>
    public bool IsBreakEnding => _break?.IsEnding ?? false;

    /// <summary>Gets the break's name.</summary>
    public string BreakTitle => _break?.Label ?? string.Empty;

    /// <summary>Gets the time left, such as "6:00", or the time over, such as "+0:30".</summary>
    public string BreakTimeText => _break is not { } b ? string.Empty
        : b.IsOver ? $"+{TimeText.Format(-b.Remaining)}" : TimeText.Format(b.Remaining);

    /// <summary>Gets what to do, such as "Call the next team" in the last minute.</summary>
    public string BreakHint => _break is not { } b ? string.Empty
        : b.IsOver ? Localizer.Get("Break_Over")
        : b.IsEnding ? Localizer.Get("Break_Ending")
        : Localizer.Format("Break_Planned", TimeText.Format(b.Duration));

    /// <summary>Gets how much of the break has passed, 0–100.</summary>
    public double BreakProgress => _break is { Duration.Ticks: > 0 } b
        ? Math.Clamp(100 * (1 - (b.Remaining / b.Duration)), 0, 100)
        : 0;

    private async Task PollBreakAsync()
    {
        var countdown = _hasEvent ? await Context.Query(new GetBreakCountdown()).ConfigureAwait(true) : null;
        if (countdown == _break)
        {
            return;
        }

        _break = countdown;
        foreach (var name in new[] { nameof(HasBreak), nameof(IsBreakEnding), nameof(BreakTitle), nameof(BreakTimeText), nameof(BreakHint), nameof(BreakProgress), nameof(ShowReady) })
        {
            OnPropertyChanged(name);
        }
    }
}
