using System.Collections.ObjectModel;
using Avalonia.Threading;
using CueRoster.Application.Events;
using CueRoster.Application.Playback;
using CueRoster.Application.Queries;
using CueRoster.Desktop.ViewModels.Infrastructure;
using CueRoster.Domain;

namespace CueRoster.Desktop.ViewModels;

/// <summary>A zone this computer can run, for the playback panel's zone list.</summary>
/// <param name="Zone">The zone.</param>
/// <param name="Name">Hall and zone name.</param>
public sealed record ZoneChoice(ZoneId Zone, string Name);

/// <summary>
/// The playback panel: the zone this computer runs, GO and the transport
/// buttons, and what plays now with elapsed time against the maximum time.
/// The display parts are in <c>PlaybackViewModel.Display.cs</c>, the
/// missing-output warning in <c>PlaybackViewModel.Output.cs</c>.
/// </summary>
public sealed partial class PlaybackViewModel : PageViewModel, IDisposable
{
    /// <summary>How long "Fade out" takes.</summary>
    public static readonly TimeSpan FadeOutTime = TimeSpan.FromSeconds(3);

    // Ten updates a second keeps the clock smooth; the query is a cheap snapshot.
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(100);

    private readonly DispatcherTimer _timer;
    private ZoneChoice? _selectedZone;
    private bool _hasEvent;
    private bool _loading;
    private string _operatorName = string.Empty;

    /// <summary>Creates the panel and starts updating it.</summary>
    /// <param name="context">Dispatcher and dialogs.</param>
    public PlaybackViewModel(UiContext context)
        : base(context)
    {
        GoCommand = Command(GoAsync, () => _hasEvent && _selectedZone is not null && _hasNext);
        BackCommand = Command(() => Context.Send(new StepBack()), () => _hasEvent);
        SkipCommand = Command(() => Context.Send(new StepForward()), () => _hasEvent);
        PauseCommand = Command(() => Context.Send(new TogglePause()), () => !IsIdle);
        FadeOutCommand = Command(() => Context.Send(new StopPlayback(FadeOutTime)), () => !IsIdle);
        StopCommand = Command(() => Context.Send(new StopPlayback(TimeSpan.Zero)), () => !IsIdle);
        StopPreviewCommand = Command(() => Context.Send(new StopPreview()));
        StopWarmUpCommand = Command(() => Context.Send(new StopWarmUp()));
        CreateOutputCommands();
        CreateMeterCommands();

        _timer = new DispatcherTimer(PollInterval, DispatcherPriority.Background, async (_, _) => await PollAsync().ConfigureAwait(true));
        _timer.Start();
    }

    /// <summary>Raised when the next or current program line changed, so the program page can mark them.</summary>
    public event EventHandler<PlaybackStatus>? CueChanged;

    /// <summary>Gets the zones of the event.</summary>
    public ObservableCollection<ZoneChoice> Zones { get; } = [];

    /// <summary>Gets or sets the zone this computer runs. Choosing one is logged as an operator change.</summary>
    public ZoneChoice? SelectedZone
    {
        get => _selectedZone;
        set
        {
            if (SetProperty(ref _selectedZone, value) && !_loading && value is not null)
            {
                _ = Context.RunAsync(() => ChooseZoneAsync(value.Zone));
            }

            GoCommand.RaiseCanExecuteChanged();
            OnPropertyChanged(nameof(HasZone));
            OnPropertyChanged(nameof(ShowReady));
            OnPropertyChanged(nameof(ShowChooseZone));
        }
    }

    /// <summary>Gets the GO command: start the next cue of the program.</summary>
    public RelayCommand GoCommand { get; }

    /// <summary>Gets the command that moves the cursor one cue back.</summary>
    public RelayCommand BackCommand { get; }

    /// <summary>Gets the command that skips one cue.</summary>
    public RelayCommand SkipCommand { get; }

    /// <summary>Gets the command that pauses or resumes.</summary>
    public RelayCommand PauseCommand { get; }

    /// <summary>Gets the command that fades out what plays.</summary>
    public RelayCommand FadeOutCommand { get; }

    /// <summary>Gets the command that stops at once.</summary>
    public RelayCommand StopCommand { get; }

    /// <inheritdoc />
    public override async Task RefreshAsync(bool hasEvent)
    {
        _hasEvent = hasEvent;
        _loading = true;
        try
        {
            Zones.Clear();
            ZoneId? chosen = null;
            if (hasEvent)
            {
                var overview = await Context.Query(new GetEventOverview()).ConfigureAwait(true);
                foreach (var hall in overview.Halls)
                {
                    foreach (var zone in hall.Zones)
                    {
                        Zones.Add(new ZoneChoice(zone.Zone, $"{hall.Name} · {zone.Name}"));
                    }
                }

                var document = await Context.Query(new GetDocumentState()).ConfigureAwait(true);
                _operatorName = document.OperatorName;
                chosen = (await Context.Query(new GetPlaybackStatus()).ConfigureAwait(true)).Zone;
            }

            SelectedZone = Zones.FirstOrDefault(z => z.Zone == chosen);
        }
        finally
        {
            _loading = false;
        }

        _lastNextItem = null;
        _describeDue = true;
        GoCommand.RaiseCanExecuteChanged();
        BackCommand.RaiseCanExecuteChanged();
        SkipCommand.RaiseCanExecuteChanged();
        await PollAsync().ConfigureAwait(true);
    }

    /// <summary>Stops updating the panel.</summary>
    public void Dispose()
    {
        _timer.Stop();
        _meterTimer?.Stop();
    }

    private async Task GoAsync()
    {
        if (!await Context.Send(new Go()).ConfigureAwait(true))
        {
            await Context.Ui.ShowMessageAsync(
                Localization.Localizer.Get("Cmd_Go"), Localization.Localizer.Get("Playback_EndOfProgram")).ConfigureAwait(true);
        }
    }

    /// <summary>
    /// After this computer took over a zone from another: logs the operator's
    /// new zone and shows it in the zone list, without moving GO's place.
    /// </summary>
    /// <param name="zone">The zone taken over.</param>
    /// <returns>A task that completes when the panel shows the zone.</returns>
    public async Task AfterTakeOverAsync(ZoneId zone)
    {
        await Context.Send(new SetOperator(_operatorName, zone)).ConfigureAwait(true);
        await RefreshAsync(true).ConfigureAwait(true);
    }

    private async Task ChooseZoneAsync(ZoneId zone)
    {
        // The operator's zone is part of the log context, so the log shows
        // which computer ran which zone. Then GO starts from the top.
        await Context.Send(new SetOperator(_operatorName, zone)).ConfigureAwait(true);
        await Context.Send(new SelectPlaybackZone(zone)).ConfigureAwait(true);
    }
}
