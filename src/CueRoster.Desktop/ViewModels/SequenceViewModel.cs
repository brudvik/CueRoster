using System.Collections.ObjectModel;
using Avalonia.Threading;
using CueRoster.Application.Playback;
using CueRoster.Application.Queries;
using CueRoster.Application.Teams;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;
using CueRoster.Domain;
using CueRoster.Domain.Teams;

namespace CueRoster.Desktop.ViewModels;

/// <summary>
/// The Sequence page: an entry's tracks on a timeline, with the wait after
/// GO, the transitions between tracks, the end fade and cue points. Edits are
/// shown at once and stored half a second after the last change, so spinning
/// a number does not fill the change log. Previewing and cue points are in
/// <c>SequenceViewModel.Cues.cs</c>.
/// </summary>
public sealed partial class SequenceViewModel : PageViewModel
{
    private readonly Dictionary<string, float[]> _peaks = [];
    private readonly DispatcherTimer _saveTimer;
    private EntryId? _entryId;
    private EntryView? _entry;
    private string _team = string.Empty;
    private bool _isSequence;
    private decimal _startDelay;
    private decimal _fadeOut;
    private bool _loading;
    private SequenceLayout _layout = SequenceLayout.Empty;

    /// <summary>Creates the page.</summary>
    /// <param name="context">Dispatcher and dialogs.</param>
    public SequenceViewModel(UiContext context)
        : base(context)
    {
        _saveTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(500), DispatcherPriority.Background, async (_, _) => await SaveAsync().ConfigureAwait(true));
        _saveTimer.Stop();
        _previewTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(80), DispatcherPriority.Background, async (_, _) => await PollPreviewAsync().ConfigureAwait(true));
        _previewTimer.Stop();
        InitializeCueCommands();
        InitializeBeatCommands();
        InitializeCopyCommands();
        InitializeRehearsal();
    }

    /// <summary>Gets whether an entry is shown.</summary>
    public bool HasEntry => _entry is not null;

    /// <summary>Gets the team and entry, such as "Fjordbyen – Show".</summary>
    public string Heading => _entry is null ? string.Empty : $"{_team} – {_entry.Title}";

    /// <summary>Gets the window title, such as "Sequence – Fjordbyen – Show".</summary>
    public string WindowTitle => _entry is null ? Localizer.Get("Cmd_Sequence") : $"{Localizer.Get("Cmd_Sequence")} – {Heading}";

    /// <summary>Gets the number of tracks and the time from GO to the end.</summary>
    public string Summary => _entry is null ? string.Empty
        : Localizer.Format("Sequence_Summary", _entry.Tracks.Count, TimeText.Format(TimeSpan.FromSeconds(_layout.Length)))
          + (Transitions.Count(t => t.IsHold) is var stops and > 0 ? Localizer.Format("Sequence_SummaryStops", stops) : string.Empty);

    /// <summary>Gets or sets whether the entry runs as a sequence after one GO.</summary>
    public bool IsSequence
    {
        get => _isSequence;
        set
        {
            if (SetProperty(ref _isSequence, value))
            {
                Changed();
            }
        }
    }

    /// <summary>Gets or sets the wait between GO and the first track, in seconds.</summary>
    public decimal StartDelay
    {
        get => _startDelay;
        set => Set(ref _startDelay, Math.Clamp(value, 0, (decimal)EntrySequence.MaxWait.TotalSeconds));
    }

    /// <summary>Gets or sets the fade at the end of the last track, in seconds; zero for none.</summary>
    public decimal FadeOut
    {
        get => _fadeOut;
        set => Set(ref _fadeOut, Math.Clamp(value, 0, (decimal)EntrySequence.MaxFadeOut.TotalSeconds));
    }

    /// <summary>Gets the transitions into the tracks after the first.</summary>
    public ObservableCollection<TransitionRow> Transitions { get; } = [];

    /// <summary>Gets whether the entry has more than one track (so it has transitions).</summary>
    public bool HasTransitions => Transitions.Count > 0;

    /// <summary>Gets the timeline.</summary>
    public SequenceLayout Layout
    {
        get => _layout;
        private set
        {
            if (SetProperty(ref _layout, value))
            {
                OnPropertyChanged(nameof(Summary));
            }
        }
    }

    /// <summary>Shows an entry's sequence.</summary>
    /// <param name="entry">The entry.</param>
    /// <returns>A task that completes when shown.</returns>
    public async Task ShowEntryAsync(EntryId entry)
    {
        await FlushAsync().ConfigureAwait(true);
        _entryId = entry;
        Playhead = null;
        await LoadAsync(rebuild: true).ConfigureAwait(true);
        await LoadTemplatesAsync().ConfigureAwait(true);
    }

    /// <inheritdoc />
    public override async Task RefreshAsync(bool hasEvent)
    {
        if (!hasEvent)
        {
            _entryId = null;
        }

        await LoadAsync(rebuild: false).ConfigureAwait(true);
    }

    /// <summary>Stores a change still waiting, such as when the page is left.</summary>
    /// <returns>A task that completes when stored.</returns>
    public async Task FlushAsync()
    {
        if (_saveTimer.IsEnabled)
        {
            await SaveAsync().ConfigureAwait(true);
        }

        await StopPreviewAsync().ConfigureAwait(true);
        await StopRehearsalAsync().ConfigureAwait(true);
    }

    private async Task LoadAsync(bool rebuild)
    {
        var teams = _entryId is null ? [] : await Context.Query(new GetTeams()).ConfigureAwait(true);
        var found = teams.SelectMany(t => t.Entries.Select(e => (Team: t.Name, e.Entry))).FirstOrDefault(x => x.Entry.Entry == _entryId);
        _entry = found.Entry;
        _team = found.Team ?? string.Empty;
        FillCopySources(teams);
        foreach (var track in _entry?.Tracks ?? [])
        {
            if (!_peaks.ContainsKey(track.ContentHash) && await Context.Query(new GetWaveform(track.ContentHash)).ConfigureAwait(true) is { } peaks)
            {
                _peaks[track.ContentHash] = peaks;
            }
        }

        // Our own save comes back as a refresh: keep the fields (and focus) when nothing else changed.
        var stored = _entry?.Sequence;
        if (rebuild || _entry is null || Key(stored) != Key(_isSequence ? Build() : null))
        {
            Fill(stored);
        }

        UpdateLayout();
        RaiseBeats();
        foreach (var name in new[] { nameof(HasEntry), nameof(Heading), nameof(WindowTitle), nameof(Summary), nameof(HasTransitions) })
        {
            OnPropertyChanged(name);
        }
    }

    private void UpdateLayout() =>
        Layout = _entry is null ? SequenceLayout.Empty : SequenceLayout.Build(_entry, Build(), _peaks, SelectedCue?.Id);

    private void Set(ref decimal field, decimal value)
    {
        if (SetProperty(ref field, value))
        {
            Changed();
        }
    }

    /// <summary>A field changed: redraw now, store shortly.</summary>
    private void Changed()
    {
        if (_loading)
        {
            return;
        }

        UpdateLayout();
        _saveTimer.Stop();
        _saveTimer.Start();
    }
}
