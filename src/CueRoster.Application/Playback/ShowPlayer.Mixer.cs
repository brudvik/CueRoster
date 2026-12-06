namespace CueRoster.Application.Playback;

// The master bus: equaliser, master volume and levels of the show output.
// They belong to this computer and its hall, so they are machine settings
// and survive a new sound device.
public sealed partial class ShowPlayer
{
    /// <summary>The largest master volume: +6 dB, for a quiet hall system.</summary>
    public const double MaxMasterVolume = 2;

    private Equalizer _equalizer = Equalizer.Flat;
    private double _masterVolume = 1;

    /// <summary>Gets the equaliser on the show output.</summary>
    public Equalizer Equalizer
    {
        get
        {
            lock (_gate)
            {
                return _equalizer;
            }
        }
    }

    /// <summary>Gets the master volume: 1 is unchanged, 0 silent, at most <see cref="MaxMasterVolume"/>.</summary>
    public double MasterVolume
    {
        get
        {
            lock (_gate)
            {
                return _masterVolume;
            }
        }
    }

    /// <summary>Sets the equaliser and master volume; they apply at once, also to what is playing.</summary>
    /// <param name="equalizer">The bands; clamped to ±12 dB.</param>
    /// <param name="masterVolume">The volume; clamped to 0..<see cref="MaxMasterVolume"/>.</param>
    public void SetMixer(Equalizer equalizer, double masterVolume)
    {
        ArgumentNullException.ThrowIfNull(equalizer);
        lock (_gate)
        {
            _equalizer = equalizer.Clamped();
            _masterVolume = double.IsFinite(masterVolume) ? Math.Clamp(masterVolume, 0, MaxMasterVolume) : 1;
            if (_output is { } output)
            {
                ApplyMixer(output);
            }
        }
    }

    // Reading the output's levels starts collecting again, so two readers (the
    // meters and a hall screen) would each see half the music. Reads closer
    // together than this share one reading instead.
    private static readonly TimeSpan LevelShareWindow = TimeSpan.FromMilliseconds(30);

    private (DateTimeOffset At, AudioLevels Levels) _lastLevels = (DateTimeOffset.MinValue, AudioLevels.Silent);

    /// <summary>
    /// Reads the show output's levels since the last reading; silence when no
    /// output is open. Readers asking within a few milliseconds of each other
    /// get the same reading.
    /// </summary>
    /// <returns>The levels.</returns>
    public AudioLevels ReadLevels()
    {
        lock (_gate)
        {
            var now = _clock.GetUtcNow();
            if (now - _lastLevels.At >= LevelShareWindow)
            {
                _lastLevels = (now, _output?.ReadLevels() ?? AudioLevels.Silent);
            }

            return _lastLevels.Levels;
        }
    }

    /// <summary>
    /// Moves the play position of the current track, from its start point.
    /// For rehearsals: finding the part a team wants to practise.
    /// </summary>
    /// <param name="elapsed">The time from the track's start point; kept inside the track.</param>
    public void Seek(TimeSpan elapsed)
    {
        lock (_gate)
        {
            if (_now is not { } playing)
            {
                return;
            }

            var length = playing.End - playing.Start;
            var clamped = TimeSpan.FromTicks(Math.Clamp(elapsed.Ticks, 0, Math.Max(0, length.Ticks - 1)));
            var target = playing.Start + clamped;
            var jump = target - playing.Clip.Position;
            playing.Clip.Seek(target);
            AfterSeek(playing, target);

            // Timecode jumps with the music, so a desk following it stays in step.
            Emit(ShowSignalKind.Seeked, _currentItem, null, null, playing.Title, jump);
        }

        RaiseStateChanged();
    }

    private void ApplyMixer(IAudioOutput output)
    {
        output.SetEqualizer(_equalizer);
        output.SetMasterVolume((float)_masterVolume);
    }
}
