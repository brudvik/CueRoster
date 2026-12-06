using CueRoster.Application.Persistence;
using CueRoster.Application.Session;
using CueRoster.Domain;

namespace CueRoster.Application.Playback;

/// <summary>
/// Runs the music of one zone during the show: GO through the program, back
/// and skip, single tracks, favorites, pause, fade and stop.
/// </summary>
/// <remarks>
/// <para>
/// One instance per application. Every public member takes the same lock, so
/// UI commands and the <see cref="PlaybackTicker"/> thread never see half a
/// change. The audio itself runs on the audio library's own thread; a busy UI
/// cannot make it stutter.
/// </para>
/// <para>
/// Favorites and single tracks never move the program cursor, so after break
/// music the next GO continues the program where it was.
/// </para>
/// The class is split by area: this file holds state and life cycle,
/// <c>ShowPlayer.Program.cs</c> the cursor and GO, <c>ShowPlayer.Clips.cs</c>
/// the playing, fading and status.
/// </remarks>
public sealed partial class ShowPlayer : IDisposable
{
    private readonly object _gate = new();
    private readonly IEventSession _session;
    private readonly IMediaStore _media;
    private readonly IAudioOutputFactory _outputs;
    private readonly TimeProvider _clock;

    private IAudioOutput? _output;
    private int? _deviceIndex;
    private CompetitionEvent? _event;
    private ZoneId? _selectedZone;
    private CueCursor _cursor = CueCursor.Start;
    private ProgramItemId? _currentItem;
    private bool _disposed;

    /// <summary>Creates the player. It opens the sound device only when something is first played.</summary>
    /// <param name="session">The open event.</param>
    /// <param name="media">Where music files are stored.</param>
    /// <param name="outputs">Opens the sound device.</param>
    /// <param name="clock">Times fades.</param>
    public ShowPlayer(IEventSession session, IMediaStore media, IAudioOutputFactory outputs, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(session);
        _session = session;
        _media = media;
        _outputs = outputs;
        _clock = clock;
        _session.Changed += OnSessionChanged;
    }

    /// <summary>
    /// Gets or sets whether tracks play at a common loudness (EBU R128) rather
    /// than as loud as they were mastered. Applies from the next track.
    /// </summary>
    public bool NormalizeLoudness { get; set; } = true;

    /// <summary>Raised after the player changed state (outside the lock, on the thread that changed it).</summary>
    public event EventHandler? StateChanged;

    /// <summary>
    /// Chooses the zone whose program GO plays; <see langword="null"/> uses the
    /// operator's zone, or the first zone of the event. Starts at the top,
    /// unless the zone was already chosen: choosing it again keeps the place
    /// (opening a recovered event chooses its zone a second time).
    /// </summary>
    /// <param name="zone">The zone, or <see langword="null"/>.</param>
    public void SelectZone(ZoneId? zone)
    {
        lock (_gate)
        {
            if (zone is not null && zone == _selectedZone)
            {
                return;
            }

            _selectedZone = zone;
            ResetProgram();
        }

        RaiseStateChanged();
    }

    /// <summary>Chooses the sound device; everything playing stops.</summary>
    /// <param name="deviceIndex">The device's index, or <see langword="null"/> for the system default.</param>
    public void SelectDevice(int? deviceIndex)
    {
        lock (_gate)
        {
            StopAll();
            _output?.Dispose();
            _output = null;
            _deviceIndex = deviceIndex;
        }

        RaiseStateChanged();
    }

    /// <summary>Stops all sound and releases the sound device.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _session.Changed -= OnSessionChanged;
            StopAll();
            _output?.Dispose();
            _output = null;
        }
    }

    /// <summary>The zone GO plays, or <see langword="null"/> when the event has no zones.</summary>
    private ZoneId? EffectiveZone(CompetitionEvent evt)
    {
        foreach (var candidate in new[] { _selectedZone, _session.CurrentOperator.Zone })
        {
            if (candidate is { } zone && evt.Zones.Any(z => z.Id == zone))
            {
                return zone;
            }
        }

        return evt.Zones.FirstOrDefault()?.Id;
    }

    /// <summary>Opens the sound device the first time it is needed.</summary>
    private IAudioOutput Output()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return _output ??= _outputs.Open(_deviceIndex);
    }

    /// <summary>Another event was opened or closed: stop and start over.</summary>
    private void OnSessionChanged(object? sender, EventArgs e)
    {
        var changed = false;
        lock (_gate)
        {
            if (!ReferenceEquals(_session.Current, _event) && !_disposed)
            {
                _event = _session.Current;
                _selectedZone = null;
                StopAll();
                ResetProgram();
                changed = true;
            }
        }

        if (changed)
        {
            RaiseStateChanged();
        }
    }

    private void ResetProgram()
    {
        _cursor = CueCursor.Start;
        _currentItem = null;
        DropPreload();
    }

    private void RaiseStateChanged() => StateChanged?.Invoke(this, EventArgs.Empty);
}
