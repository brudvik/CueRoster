using CueRoster.Application.Outputs;
using CueRoster.Application.Playback;
using CueRoster.Audio.Native;

namespace CueRoster.Audio;

/// <summary>
/// Sends linear timecode on the sound output chosen for it, following the
/// show with a <see cref="TimecodeClock"/>. Nothing is sent until a device
/// is chosen: timecode on the hall's speakers would be a loud buzz.
/// </summary>
public sealed class LtcOutput : IShowSignalOutput, IDisposable
{
    // A pause followed at once by a start (one track ending, the next
    // starting) should not make the desk see a gap: a pause waits this long.
    private static readonly TimeSpan PauseDelay = TimeSpan.FromMilliseconds(150);

    private readonly ShowOutputConfig _config;
    private readonly IAudioDevices _devices;
    private readonly TimecodeClock _clock = new();
    private readonly Lock _gate = new();
    private readonly Timer _pauseTimer;
    private EngineHandle? _engine;
    private IntPtr _ltc;
    private TimecodeState? _pendingPause;

    /// <summary>Creates the output.</summary>
    /// <param name="config">The settings in use.</param>
    /// <param name="devices">The sound outputs.</param>
    public LtcOutput(ShowOutputConfig config, IAudioDevices devices)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(devices);
        _config = config;
        _devices = devices;
        _pauseTimer = new Timer(_ => ApplyPause());
        _config.Changed += (_, _) => Close();
    }

    /// <summary>Gets the bits of one frame (one per byte), for tests of the native encoder.</summary>
    /// <param name="fps">24, 25 or 30.</param>
    /// <param name="hours">Hours.</param>
    /// <param name="minutes">Minutes.</param>
    /// <param name="seconds">Seconds.</param>
    /// <param name="frames">Frames.</param>
    /// <returns>The 80 bits.</returns>
    public static unsafe byte[] FrameBits(int fps, int hours, int minutes, int seconds, int frames)
    {
        NativeLibraryResolver.EnsureRegistered();
        var bits = new byte[80];
        fixed (byte* pointer = bits)
        {
            NativeMethods.Check(NativeMethods.LtcFrameBits(fps, hours, minutes, seconds, frames, pointer), "Making a timecode frame");
        }

        return bits;
    }

    /// <inheritdoc />
    public void Send(ShowSignal signal)
    {
        var settings = _config.Current.Ltc;
        if (!settings.Enabled || settings.Device is null || signal.OnlyTarget is not null)
        {
            return;
        }

        lock (_gate)
        {
            if (_clock.Apply(signal, settings.HourPerEntry) is not { } state)
            {
                return;
            }

            if (!state.Running && signal.Kind is ShowSignalKind.TrackEnded)
            {
                _pendingPause = state;
                _pauseTimer.Change(PauseDelay, Timeout.InfiniteTimeSpan);
                return;
            }

            if (state.Running && _pendingPause is not null)
            {
                // The next track started at once: timecode never stopped.
                _pendingPause = null;
                _pauseTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
                return;
            }

            Set(state, settings);
        }
    }

    /// <summary>Stops timecode and closes its sound output.</summary>
    public void Dispose()
    {
        _pauseTimer.Dispose();
        Close();
    }

    private void ApplyPause()
    {
        lock (_gate)
        {
            if (_pendingPause is { } state)
            {
                _pendingPause = null;
                Set(state, _config.Current.Ltc);
            }
        }
    }

    private void Set(TimecodeState state, LtcSettings settings)
    {
        if (Open(settings))
        {
            _ = NativeMethods.LtcSet(_ltc, state.Running ? 1 : 0, state.Frame(settings.Fps));
        }
    }

    /// <summary>Opens the timecode engine on the chosen device, once.</summary>
    private bool Open(LtcSettings settings)
    {
        if (_ltc != IntPtr.Zero)
        {
            return true;
        }

        try
        {
            NativeLibraryResolver.EnsureRegistered();
            var index = _devices.GetPlaybackDevices().ToList().IndexOf(settings.Device!);
            if (index < 0 || NativeMethods.EngineCreate(index, out var engine) < 0)
            {
                return false;
            }

            _engine = new EngineHandle(engine);
            if (NativeMethods.LtcCreate(_engine, settings.Fps, (float)settings.Level, out _ltc) < 0)
            {
                _ltc = IntPtr.Zero;
                _engine.Dispose();
                _engine = null;
                return false;
            }

            return true;
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException)
        {
            return false;   // no sound library (such as in a test): timecode is simply not sent
        }
    }

    private void Close()
    {
        lock (_gate)
        {
            if (_ltc != IntPtr.Zero)
            {
                NativeMethods.LtcDestroy(_ltc);
                _ltc = IntPtr.Zero;
            }

            _engine?.Dispose();
            _engine = null;
        }
    }
}
