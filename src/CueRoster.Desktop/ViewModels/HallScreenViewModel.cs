using System.Collections.ObjectModel;
using Avalonia.Threading;
using CueRoster.Application.Display;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels;

/// <summary>A zone a hall screen can follow: the one this computer plays, or one heard on the network.</summary>
/// <param name="Key">Identifies the source; <see langword="null"/> for this computer.</param>
/// <param name="Label">The text in the source list.</param>
public sealed record HallSource(string? Key, string Label);

/// <summary>A line in the "get ready" list.</summary>
/// <param name="Time">The expected start, such as "10:51", or empty.</param>
/// <param name="Text">Team and entry, or the break.</param>
public sealed record GetReadyLine(string Time, string Text);

/// <summary>
/// A screen for the hall (a projector or TV): who is on the floor, who is
/// next and who should get ready, large enough to read from the stands.
/// It follows the zone this computer plays, or a zone played on another
/// computer that shares its status on the local network.
/// </summary>
public sealed partial class HallScreenViewModel : ViewModelBase, IDisposable
{
    // Twice a second: the screen follows GO without visible delay.
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(500);

    private readonly UiContext _context;
    private readonly ILiveStatusChannel? _network;
    private readonly DispatcherTimer _timer;
    private HallSource _source;
    private HallDisplay? _display;
    private string _clockText = string.Empty;
    private bool _isListening;

    /// <summary>Creates the screen and starts following this computer's zone.</summary>
    /// <param name="context">Dispatcher.</param>
    /// <param name="network">Zones shared by other computers, or <see langword="null"/> without a network.</param>
    public HallScreenViewModel(UiContext context, ILiveStatusChannel? network)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        _network = network;
        _source = new HallSource(null, Localizer.Get("Hall_ThisComputer"));
        Sources.Add(_source);

        // Listening is started only when asked (FindOthersCommand): opening a
        // socket makes Windows ask about the firewall, which should happen
        // only for someone who uses the network.
        FindOthersCommand = new RelayCommand(
            () =>
            {
                StartListening();
                return Task.CompletedTask;
            },
            () => _network is not null && !_isListening);
        _timer = new DispatcherTimer(PollInterval, DispatcherPriority.Background, async (_, _) => await PollAsync().ConfigureAwait(true));
        _timer.Start();
        StartLevels();
        _ = PollAsync();
    }

    /// <summary>Gets the command that starts listening for zones shared by other computers.</summary>
    public RelayCommand FindOthersCommand { get; }

    /// <summary>Gets whether it listens for other computers (and none is heard yet).</summary>
    public bool IsSearching => _isListening && Sources.Count == 1;

    /// <summary>Gets the zones that can be followed.</summary>
    public ObservableCollection<HallSource> Sources { get; } = [];

    /// <summary>Gets or sets the zone followed.</summary>
    public HallSource Source
    {
        get => _source;
        set
        {
            if (value is not null && SetProperty(ref _source, value))
            {
                _ = PollAsync();
            }
        }
    }

    /// <summary>Gets the hall and zone, such as "Hall A · Zone 1".</summary>
    public string Heading => _display is { } d ? $"{d.HallName} · {d.ZoneName}" : Localizer.Get("Hall_Waiting");

    /// <summary>Gets the event's name.</summary>
    public string EventName => _display?.EventName ?? string.Empty;

    /// <summary>Gets the time of day, as on the hall clock.</summary>
    public string ClockText => _clockText;

    /// <summary>Gets whether a line is on the floor.</summary>
    public bool HasNow => _display?.Now is not null;

    /// <summary>Gets whether there is nothing to show yet: no team on the floor and none next.</summary>
    public bool IsWaiting => !HasNow && !HasNext;

    /// <summary>Gets the team on the floor, or the break.</summary>
    public string NowTitle => _display?.Now?.Title ?? string.Empty;

    /// <summary>Gets the entry on the floor.</summary>
    public string NowDetail => _display?.Now?.Detail ?? string.Empty;

    /// <summary>Gets the break's countdown, such as "Ends in 6:00", or "Over time 0:30"; empty without one.</summary>
    public string BreakText => _display?.BreakRemaining is not { } left ? string.Empty
        : left >= TimeSpan.Zero ? Localizer.Format("Hall_BreakEndsIn", TimeText.Format(left))
        : Localizer.Format("Hall_BreakOver", TimeText.Format(-left));

    /// <summary>Gets whether the break has run over its planned length.</summary>
    public bool IsBreakOver => _display?.BreakRemaining < TimeSpan.Zero;

    /// <summary>Gets whether a line comes next.</summary>
    public bool HasNext => _display?.Upcoming.Count > 0;

    /// <summary>Gets the next team, or the break.</summary>
    public string NextTitle => NextLine?.Title ?? string.Empty;

    /// <summary>Gets the next entry.</summary>
    public string NextDetail => NextLine?.Detail ?? string.Empty;

    /// <summary>Gets when the next line is expected, such as "about 10:47".</summary>
    public string NextTime => NextLine?.Expected is { } t
        ? Localizer.Format("Hall_About", TimeText.FormatClock(t))
        : string.Empty;

    /// <summary>Gets the lines after the next one, for the teams warming up.</summary>
    public IReadOnlyList<GetReadyLine> GetReady => _display is { } d
        ? [.. d.Upcoming.Skip(1).Select(l => new GetReadyLine(
            l.Expected is { } t ? TimeText.FormatClock(t) : string.Empty,
            l.Detail is { } detail ? $"{l.Title} – {detail}" : l.Title))]
        : [];

    /// <summary>Gets whether there is a "get ready" list.</summary>
    public bool HasGetReady => _display?.Upcoming.Count > 1;

    /// <summary>Gets the delay, such as "12 min behind schedule"; empty when on time or not planned.</summary>
    public string DelayText => _display?.Delay is { } delay && (int)Math.Round(delay.TotalMinutes) is var minutes && minutes != 0
        ? minutes > 0 ? Localizer.Format("Schedule_Behind", minutes) : Localizer.Format("Schedule_Ahead", -minutes)
        : string.Empty;

    /// <summary>Gets who warms up to their music, such as "Warm-up: Fjordbyen"; empty when no one.</summary>
    public string WarmUpText => _display?.WarmUp is { Length: > 0 } team ? Localizer.Format("Hall_WarmUp", team) : string.Empty;

    private HallDisplayLine? NextLine => _display is { Upcoming.Count: > 0 } d ? d.Upcoming[0] : null;

    /// <summary>Stops updating and stops listening to the network.</summary>
    public void Dispose()
    {
        _timer.Stop();
        StopLevels();
        if (_isListening)
        {
            _network?.StopListening();
        }
    }

    private void StartListening()
    {
        if (_network is null || _isListening)
        {
            return;
        }

        _network.Listen();
        _isListening = true;
        FindOthersCommand.RaiseCanExecuteChanged();
        OnPropertyChanged(nameof(IsSearching));
    }

    private async Task PollAsync()
    {
        RefreshSources();
        _clockText = TimeText.FormatClock(TimeOnly.FromDateTime(DateTime.Now));
        _display = _source.Key is null
            ? await _context.Query(new GetHallDisplay()).ConfigureAwait(true)
            : _network?.Received.FirstOrDefault(r => SourceKey(r) == _source.Key)?.Display;
        foreach (var name in new[]
                 {
                     nameof(Heading), nameof(EventName), nameof(ClockText), nameof(HasNow), nameof(IsWaiting), nameof(NowTitle), nameof(NowDetail),
                     nameof(HasNext), nameof(NextTitle), nameof(NextDetail), nameof(NextTime), nameof(GetReady),
                     nameof(HasGetReady), nameof(DelayText), nameof(WarmUpText), nameof(IsSearching), nameof(BreakText), nameof(IsBreakOver),
                 })
        {
            OnPropertyChanged(name);
        }

        foreach (var name in MusicProperties)
        {
            OnPropertyChanged(name);
        }
    }

    /// <summary>Adds zones newly heard on the network; zones that went quiet stay listed (and show "waiting").</summary>
    private void RefreshSources()
    {
        foreach (var heard in _network?.Received ?? [])
        {
            var key = SourceKey(heard);
            if (Sources.All(s => s.Key != key))
            {
                Sources.Add(new HallSource(key, $"{heard.Display.HallName} · {heard.Display.ZoneName} ({heard.Display.Machine})"));
            }
        }
    }

    private static string SourceKey(ReceivedDisplay heard) => $"{heard.Sender:N}/{heard.Display.Zone:N}";
}
