using System.Collections.ObjectModel;
using Avalonia.Threading;
using CueRoster.Application.Display;
using CueRoster.Application.Queries;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;
using CueRoster.Domain;

namespace CueRoster.Desktop.ViewModels;

/// <summary>A computer that runs a zone of the same event, heard on the network.</summary>
/// <param name="Key">Sender and zone.</param>
/// <param name="Name">Hall, zone and computer, for the list.</param>
public sealed record StandbySource(string Key, string Name);

/// <summary>
/// Standby: this computer follows another that runs a zone of the same event
/// (the other must share on the network). When the other goes quiet, the
/// operator takes over with one click: ready for the next cue, or resuming
/// the track that was playing from where it was. Nothing happens by itself.
/// </summary>
public sealed class StandbyViewModel : ViewModelBase, IDisposable
{
    /// <summary>How long the other computer may be silent before it counts as lost (it sends every second).</summary>
    public static readonly TimeSpan LostAfter = TimeSpan.FromSeconds(3);

    /// <summary>Gets how much of the interface is shown; starting standby is an advanced feature.</summary>
    public InterfaceMode Mode => _context.Mode;

    private readonly UiContext _context;
    private readonly ILiveStatusChannel _channel;
    private readonly Func<ZoneId, Task> _tookOver;
    private readonly DispatcherTimer _timer;
    private bool _isActive;
    private EventId? _event;
    private StandbySource? _selected;
    private ReceivedDisplay? _heard;

    /// <summary>Creates the standby section.</summary>
    /// <param name="context">Dispatcher and dialogs.</param>
    /// <param name="channel">The network channel.</param>
    /// <param name="tookOver">Called after taking over a zone, to log the operator's zone and refresh the panel.</param>
    public StandbyViewModel(UiContext context, ILiveStatusChannel channel, Func<ZoneId, Task> tookOver)
    {
        (_context, _channel, _tookOver) = (context, channel, tookOver);
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(500), DispatcherPriority.Background, async (_, _) => await PollAsync().ConfigureAwait(true));
        StartCommand = new RelayCommand(() => context.RunAsync(StartAsync));
        StopCommand = new RelayCommand(() =>
        {
            Stop();
            return Task.CompletedTask;
        });
        TakeOverNextCommand = new RelayCommand(() => context.RunAsync(() => TakeOverAsync(resume: false)), () => _heard?.Display.Position is not null);
        TakeOverResumeCommand = new RelayCommand(() => context.RunAsync(() => TakeOverAsync(resume: true)), () => CanResume);
    }

    /// <summary>Gets whether this computer is standing by.</summary>
    public bool IsActive { get => _isActive; private set => SetProperty(ref _isActive, value); }

    /// <summary>Gets the computers heard that run a zone of this event.</summary>
    public ObservableCollection<StandbySource> Sources { get; } = [];

    /// <summary>Gets or sets the computer to follow.</summary>
    public StandbySource? Selected { get => _selected; set => SetProperty(ref _selected, value); }

    /// <summary>Gets whether no computer of this event is heard yet.</summary>
    public bool IsSearching => IsActive && _heard is null;

    /// <summary>Gets whether the followed computer has gone quiet.</summary>
    public bool IsLost => _heard is { } heard && DateTimeOffset.Now - heard.At > LostAfter;

    /// <summary>Gets whether the followed computer is heard.</summary>
    public bool IsInSync => _heard is not null && !IsLost;

    /// <summary>Gets what the followed computer does, such as "Fjordbyen · 1:23 · heard 0 s ago".</summary>
    public string StatusText => _heard is not { } heard
        ? Localizer.Get("Standby_Searching")
        : Localizer.Format("Standby_Status", heard.Display.Now?.Title ?? Localizer.Get("Playback_Idle"),
            TimeText.Format(TimeSpan.FromMilliseconds(heard.Display.Position?.ElapsedMs ?? 0)),
            (int)(DateTimeOffset.Now - heard.At).TotalSeconds);

    /// <summary>Gets the label of "take over and resume", naming the team and the time.</summary>
    public string ResumeText => _heard?.Display is { Now: { } now, Position: { } p }
        ? Localizer.Format("Standby_Resume", now.Title, TimeText.Format(TimeSpan.FromMilliseconds(p.ElapsedMs)))
        : string.Empty;

    /// <summary>Gets whether the followed computer was playing a program track, which can be resumed.</summary>
    public bool CanResume => _heard?.Display.Position is { PlayingItem: not null, PlayingTrack: not null };

    /// <summary>Gets the command that starts standing by.</summary>
    public RelayCommand StartCommand { get; }

    /// <summary>Gets the command that stops standing by.</summary>
    public RelayCommand StopCommand { get; }

    /// <summary>Gets the command that takes over, ready for the next cue.</summary>
    public RelayCommand TakeOverNextCommand { get; }

    /// <summary>Gets the command that takes over and resumes the playing track at once.</summary>
    public RelayCommand TakeOverResumeCommand { get; }

    /// <summary>Stops standing by.</summary>
    public void Dispose() => Stop();

    private async Task StartAsync()
    {
        _event = (await _context.Query(new GetDocumentState()).ConfigureAwait(true)).Event;
        if (_event is null || IsActive)
        {
            return;
        }

        _channel.Listen();
        IsActive = true;
        _timer.Start();
        await PollAsync().ConfigureAwait(true);
    }

    private void Stop()
    {
        if (!IsActive)
        {
            return;
        }

        _timer.Stop();
        _channel.StopListening();
        IsActive = false;
        (_heard, _selected) = (null, null);
        Sources.Clear();
        Raise();
    }

    private Task PollAsync()
    {
        var mine = _channel.Received.Where(r => r.Display.Position?.Event == _event?.Value).ToList();
        foreach (var heard in mine)
        {
            var key = Key(heard);
            if (Sources.All(s => s.Key != key))
            {
                Sources.Add(new StandbySource(key, $"{heard.Display.HallName} · {heard.Display.ZoneName} ({heard.Display.Machine})"));
            }
        }

        Selected ??= Sources.FirstOrDefault();

        // Keep the last packet when the computer goes quiet: it is what the takeover continues from.
        _heard = mine.FirstOrDefault(r => Key(r) == Selected?.Key) ?? (_heard is { } last && Key(last) == Selected?.Key ? last : null);
        Raise();
        return Task.CompletedTask;
    }

    private async Task TakeOverAsync(bool resume)
    {
        if (_heard?.Display is not { Position: { } position } display)
        {
            return;
        }

        // Resume where the last packet said: at most a second of music repeats,
        // which is better than skipping part of the routine.
        TimeSpan? at = resume ? TimeSpan.FromMilliseconds(position.ElapsedMs) : null;
        var zone = new ZoneId(display.Zone);
        if (!await _context.Send(new TakeOverZone(zone, position, at)).ConfigureAwait(true))
        {
            await _context.Ui.ShowMessageAsync(Localizer.Get("Standby_Title"), Localizer.Get("Standby_Mismatch")).ConfigureAwait(true);
            return;
        }

        Stop();
        await _tookOver(zone).ConfigureAwait(true);
    }

    private void Raise()
    {
        foreach (var name in new[] { nameof(IsSearching), nameof(IsLost), nameof(IsInSync), nameof(StatusText), nameof(ResumeText), nameof(CanResume) })
        {
            OnPropertyChanged(name);
        }

        TakeOverNextCommand.RaiseCanExecuteChanged();
        TakeOverResumeCommand.RaiseCanExecuteChanged();
    }

    private static string Key(ReceivedDisplay heard) => $"{heard.Sender:N}/{heard.Display.Zone:N}";
}
