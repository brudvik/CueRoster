namespace CueRoster.Application.Playback;

// The sound device: opening it by name, noticing when it disappears (a USB
// sound card pulled out mid-show) and taking it back when it returns.
public sealed partial class ShowPlayer
{
    /// <summary>How often a missing device is looked for again.</summary>
    public static readonly TimeSpan ReconnectInterval = TimeSpan.FromSeconds(1);

    private string? _deviceName;
    private bool _outputLost;
    private bool _onFallback;
    private DateTimeOffset _nextReconnect;

    /// <summary>
    /// Chooses the sound device by name and opens it at once, so a device that
    /// is not connected is reported before the show, not at the first GO.
    /// Everything playing stops.
    /// </summary>
    /// <remarks>
    /// A missing device is not replaced by the system default without asking:
    /// the music would come out of the laptop's own speakers instead of the
    /// hall's. The operator chooses that with <see cref="UseFallbackOutput"/>.
    /// </remarks>
    /// <param name="deviceName">The device's name, or <see langword="null"/> for the system default.</param>
    public void SelectDevice(string? deviceName)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _deviceName = deviceName;
            _onFallback = false;
            ReleaseOutput();
            TryOpenOutput();
        }

        RaiseStateChanged();
    }

    /// <summary>
    /// Plays on the system default device while the chosen one is missing. The
    /// player goes back to the chosen device by itself when it returns and
    /// nothing is playing.
    /// </summary>
    public void UseFallbackOutput()
    {
        lock (_gate)
        {
            if (!_outputLost || _deviceName is null)
            {
                return;
            }

            _onFallback = true;
            TryOpenOutput();
        }

        RaiseStateChanged();
    }

    /// <summary>The state of the sound device, for the status.</summary>
    private OutputState CurrentOutputState =>
        _outputLost ? OutputState.Lost : _onFallback ? OutputState.Fallback : OutputState.Ready;

    /// <summary>The open device, opened if needed.</summary>
    private IAudioOutput Output()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_output is null && !TryOpenOutput())
        {
            throw new AudioException($"The sound output '{_deviceName ?? "default"}' is not connected.");
        }

        return _output!;
    }

    /// <summary>
    /// Watches the device, from <see cref="Tick"/>: stops cleanly when it has
    /// gone, looks for it again, and leaves the fallback when it is back.
    /// </summary>
    /// <returns>Whether anything changed.</returns>
    private bool CheckOutput(DateTimeOffset now)
    {
        if (_output is { IsAvailable: false })
        {
            // A program cue that was cut off is GO's next cue again, so the
            // operator can restart the team's music once sound is back.
            if (_now?.Source == PlaybackSource.Program && _cursor.After)
            {
                _cursor = _cursor with { After = false, Fallback = Math.Max(0, _cursor.Fallback - 1) };
            }

            ReleaseOutput();
            _outputLost = true;
            _onFallback = false;
            _nextReconnect = now + ReconnectInterval;
            return true;
        }

        if (now < _nextReconnect)
        {
            return false;
        }

        if (_outputLost)
        {
            _nextReconnect = now + ReconnectInterval;
            return TryOpenOutput();
        }

        // Back to the chosen device, but never in the middle of a track.
        if (_onFallback && _now is null && _fading.Count == 0 && IndexOfChosenDevice() >= 0)
        {
            _onFallback = false;
            ReleaseOutput();
            TryOpenOutput();
            return true;
        }

        return false;
    }

    /// <summary>Opens the chosen device (or the default while on the fallback); records whether it worked.</summary>
    private bool TryOpenOutput()
    {
        ReleaseOutput();
        int? index = null;
        if (!_onFallback && _deviceName is not null)
        {
            // Positions change when devices come and go: look the name up each time.
            index = IndexOfChosenDevice();
            if (index < 0)
            {
                _outputLost = true;
                return false;
            }
        }

        try
        {
            var output = _outputs.Open(index);
            if (!output.IsAvailable)
            {
                output.Dispose();
                _outputLost = true;
                return false;
            }

            _output = output;
            _outputLost = false;
            ApplyMixer(output);
            return true;
        }
        catch (AudioException)
        {
            _outputLost = true;
            return false;
        }
    }

    private int IndexOfChosenDevice() =>
        _deviceName is null ? -1 : _devices.GetPlaybackDevices().ToList().IndexOf(_deviceName);

    /// <summary>Stops everything and releases the device.</summary>
    private void ReleaseOutput()
    {
        StopAll();
        _output?.Dispose();
        _output = null;
    }
}
