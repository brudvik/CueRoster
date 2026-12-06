using System.Collections.ObjectModel;
using Avalonia.Threading;
using CueRoster.Application.Playback;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels;

/// <summary>A track in the sound check list, with what the operator noted.</summary>
public sealed class SoundCheckRow : ViewModelBase
{
    private bool _isCurrent;
    private bool _isHeard;
    private bool _isFlagged;

    /// <summary>Creates the row.</summary>
    /// <param name="item">The track and the part to play.</param>
    public SoundCheckRow(SoundCheckItem item) => Item = item;

    /// <summary>Gets the track and the part to play.</summary>
    public SoundCheckItem Item { get; }

    /// <summary>Gets the team and the track, such as "Fjordbyen · Entrance".</summary>
    public string Heading => $"{Item.Team} · {Item.TrackTitle}";

    /// <summary>Gets the program line's number and the entry, such as "1 · Senior troop".</summary>
    public string Detail => $"{Item.Number} · {Item.EntryTitle}";

    /// <summary>Gets whether it plays now.</summary>
    public bool IsCurrent
    {
        get => _isCurrent;
        set
        {
            if (SetProperty(ref _isCurrent, value))
            {
                OnPropertyChanged(nameof(ShowTick));
            }
        }
    }

    /// <summary>Gets whether it has been played.</summary>
    public bool IsHeard
    {
        get => _isHeard;
        set
        {
            if (SetProperty(ref _isHeard, value))
            {
                OnPropertyChanged(nameof(ShowTick));
            }
        }
    }

    /// <summary>Gets whether to show a tick: heard, and not the one playing.</summary>
    public bool ShowTick => _isHeard && !_isCurrent;

    /// <summary>Gets or sets whether the operator marked it as a problem.</summary>
    public bool IsFlagged { get => _isFlagged; set => SetProperty(ref _isFlagged, value); }
}

/// <summary>
/// The sound check: plays the opening seconds of every track of a zone on the
/// headphones, one after the other, and lets the operator mark a track that
/// sounds wrong. Nothing reaches the hall: it uses the preview output.
/// </summary>
public sealed class SoundCheckViewModel : ViewModelBase, IDisposable
{
    // A short gap between tracks, so each start is heard as a start.
    private static readonly TimeSpan Gap = TimeSpan.FromMilliseconds(700);

    private readonly UiContext _context;
    private readonly DispatcherTimer _timer;
    private int _index = -1;
    private bool _isRunning;
    private DateTime _quietSince;

    /// <summary>Creates the sound check for a zone's tracks.</summary>
    /// <param name="context">Dispatcher.</param>
    /// <param name="zoneName">The zone, for the heading.</param>
    /// <param name="items">The tracks, in playing order.</param>
    public SoundCheckViewModel(UiContext context, string zoneName, IReadOnlyList<SoundCheckItem> items)
    {
        _context = context;
        ZoneName = zoneName;
        foreach (var item in items)
        {
            Rows.Add(new SoundCheckRow(item));
        }

        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(250), DispatcherPriority.Background, async (_, _) => await TickAsync().ConfigureAwait(true));
        StartCommand = new RelayCommand(() => PlayAsync(Math.Max(0, _index)), () => !_isRunning && Rows.Count > 0);
        StopCommand = new RelayCommand(StopAsync, () => _isRunning);
        NextCommand = new RelayCommand(() => PlayAsync(_index + 1), () => _index + 1 < Rows.Count);
        PreviousCommand = new RelayCommand(() => PlayAsync(_index - 1), () => _index > 0);
        FlagCommand = new RelayCommand(() =>
        {
            if (Current is { } row)
            {
                row.IsFlagged = !row.IsFlagged;
                OnPropertyChanged(nameof(SummaryText));
            }

            return Task.CompletedTask;
        }, () => Current is not null);
    }

    /// <summary>Gets the zone's name.</summary>
    public string ZoneName { get; }

    /// <summary>Gets the tracks.</summary>
    public ObservableCollection<SoundCheckRow> Rows { get; } = [];

    /// <summary>Gets whether the zone has no music to check.</summary>
    public bool IsEmpty => Rows.Count == 0;

    /// <summary>Gets the track playing or last played.</summary>
    public SoundCheckRow? Current => _index >= 0 && _index < Rows.Count ? Rows[_index] : null;

    /// <summary>Gets the progress, such as "Track 3 of 12 · 1 marked".</summary>
    public string SummaryText => Localizer.Format("SoundCheck_Progress", Math.Max(0, _index + 1), Rows.Count, Rows.Count(r => r.IsFlagged));

    /// <summary>Gets the command that starts (or continues) the check.</summary>
    public RelayCommand StartCommand { get; }

    /// <summary>Gets the command that stops it.</summary>
    public RelayCommand StopCommand { get; }

    /// <summary>Gets the command that jumps to the next track.</summary>
    public RelayCommand NextCommand { get; }

    /// <summary>Gets the command that goes back one track.</summary>
    public RelayCommand PreviousCommand { get; }

    /// <summary>Gets the command that marks (or unmarks) the current track as a problem.</summary>
    public RelayCommand FlagCommand { get; }

    /// <summary>Gets the tracks marked as problems, for the closing summary.</summary>
    public IReadOnlyList<SoundCheckRow> Flagged => [.. Rows.Where(r => r.IsFlagged)];

    /// <summary>Stops the check and the preview.</summary>
    public void Dispose()
    {
        _timer.Stop();
        if (_isRunning)
        {
            _ = _context.RunAsync(() => _context.Send(new StopPreview()));
        }
    }

    private async Task PlayAsync(int index)
    {
        if (index < 0 || index >= Rows.Count)
        {
            await StopAsync().ConfigureAwait(true);
            return;
        }

        if (Current is { } previous)
        {
            previous.IsCurrent = false;
        }

        _index = index;
        var row = Rows[index];
        row.IsCurrent = true;
        row.IsHeard = true;
        _isRunning = true;
        _quietSince = DateTime.MaxValue;
        Raise();

        // A missing preview output or a missing file is reported once, and the check stops.
        var item = row.Item;
        if (!await _context.RunAsync(() => _context.Send(new PreviewSection(item.Entry, item.Track, item.From, item.To))).ConfigureAwait(true))
        {
            await StopAsync().ConfigureAwait(true);
            return;
        }

        _timer.Start();
    }

    private async Task StopAsync()
    {
        _timer.Stop();
        _isRunning = false;
        await _context.RunAsync(() => _context.Send(new StopPreview())).ConfigureAwait(true);
        Raise();
    }

    // When the snippet has ended (the preview went quiet), the next one starts after a short gap.
    private async Task TickAsync()
    {
        if (!_isRunning)
        {
            return;
        }

        var status = await _context.Query(new GetPreviewStatus()).ConfigureAwait(true);
        if (status.IsPlaying)
        {
            _quietSince = DateTime.MaxValue;
            return;
        }

        var now = DateTime.UtcNow;
        _quietSince = _quietSince == DateTime.MaxValue ? now : _quietSince;
        if (now - _quietSince >= Gap)
        {
            _timer.Stop();
            await PlayAsync(_index + 1).ConfigureAwait(true);
        }
    }

    private void Raise()
    {
        OnPropertyChanged(nameof(Current));
        OnPropertyChanged(nameof(SummaryText));
        foreach (var command in new[] { StartCommand, StopCommand, NextCommand, PreviousCommand, FlagCommand })
        {
            command.RaiseCanExecuteChanged();
        }
    }
}
