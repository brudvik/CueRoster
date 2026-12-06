using System.Collections.ObjectModel;
using Avalonia.Threading;
using CueRoster.Application.Playback;
using CueRoster.Desktop.Localization;

namespace CueRoster.Desktop.ViewModels.Outputs;

/// <summary>A signal in the log: when, what and the details.</summary>
/// <param name="Time">The time of day, such as "19:04:12".</param>
/// <param name="What">The kind of signal, such as "Cue point".</param>
/// <param name="Detail">The team, track, cue point and value.</param>
public sealed record SignalLine(string Time, string What, string Detail);

// The latest signals, so the operator and the lighting technician can see
// what was sent while they check the equipment.
public sealed partial class OutputsViewModel
{
    private const int LogLength = 40;
    private DispatcherTimer? _logTimer;
    private ShowSignal? _newest;

    /// <summary>Gets the latest signals, newest first.</summary>
    public ObservableCollection<SignalLine> Signals { get; } = [];

    /// <summary>Starts following the signals (while the window is open).</summary>
    public void StartSignalLog() => _logTimer?.Start();

    /// <summary>Gets the name of a kind of signal, as the log shows it.</summary>
    /// <param name="kind">The kind.</param>
    /// <returns>The name.</returns>
    public static string NameOf(ShowSignalKind kind) => Localizer.Get("Signal_" + kind);

    private void CreateSignalLog()
    {
        _logTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(500), DispatcherPriority.Background, async (_, _) => await PollSignalsAsync().ConfigureAwait(true));
        _logTimer.Stop();   // runs only while the window is open
    }

    private void StopSignalLog() => _logTimer?.Stop();

    private async Task PollSignalsAsync()
    {
        var recent = await _context.Query(new GetSentSignals()).ConfigureAwait(true);
        var fresh = _newest is null ? recent : recent.SkipWhile(s => !ReferenceEquals(s, _newest)).Skip(1).ToList();
        if (_newest is not null && !recent.Any(s => ReferenceEquals(s, _newest)))
        {
            fresh = recent;   // more than the player keeps came since: start over
        }

        foreach (var signal in fresh)
        {
            var parts = new[] { signal.Team, signal.Title, signal.Label, signal.Value }.Where(p => !string.IsNullOrEmpty(p));
            Signals.Insert(0, new SignalLine(signal.At.ToString("HH:mm:ss", Localizer.Culture), NameOf(signal.Kind), string.Join(" · ", parts)));
        }

        while (Signals.Count > LogLength)
        {
            Signals.RemoveAt(Signals.Count - 1);
        }

        _newest = recent.Count > 0 ? recent[^1] : _newest;
        if (fresh.Count > 0)
        {
            OnPropertyChanged(nameof(LogSummary));
        }
    }
}
