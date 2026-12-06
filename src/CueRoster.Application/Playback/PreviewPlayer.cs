using CueRoster.Application.Persistence;
using CueRoster.Application.Session;
using CueRoster.Domain;
using CueRoster.Domain.Music;
using CueRoster.Domain.Teams;

namespace CueRoster.Application.Playback;

/// <summary>What the preview output is playing.</summary>
/// <param name="IsPlaying">Whether something plays.</param>
/// <param name="Title">What plays.</param>
/// <param name="Position">How far it has come, from its start point.</param>
/// <param name="Length">Its length, from its start to its end point.</param>
public sealed record PreviewStatus(bool IsPlaying, string? Title, TimeSpan Position, TimeSpan Length)
{
    /// <summary>Gets the status when nothing plays.</summary>
    public static PreviewStatus Idle { get; } = new(false, null, TimeSpan.Zero, TimeSpan.Zero);
}

/// <summary>A fade for the preview: the music comes in over its length, and what played goes out over the same (a crossfade).</summary>
/// <param name="Length">How long it takes.</param>
/// <param name="Curve">The shape, as in the sequence.</param>
public sealed record PreviewFade(TimeSpan Length, FadeCurve Curve);

/// <summary>
/// Plays music on a second sound output, such as headphones, so the person at
/// the controls can check a track without the hall hearing it. Independent
/// of the <see cref="ShowPlayer"/>: previewing never touches the show.
/// </summary>
/// <remarks>
/// The preview output must be chosen deliberately and differ from the show's
/// output; falling back to the default device could play into the hall.
/// </remarks>
public sealed class PreviewPlayer : IDisposable
{
    private readonly IMediaStore _media;
    private readonly IAudioOutputFactory _outputs;
    private readonly TimeProvider _clock;
    private readonly CurvedFades _curves;
    private readonly List<(IAudioClip Clip, DateTimeOffset Until)> _fading = [];
    private readonly object _gate = new();
    private ITimer? _timer;
    private int? _device;
    private bool _configured;
    private IAudioOutput? _output;
    private IAudioClip? _clip;
    private string? _title;
    private TimeSpan _start;
    private TimeSpan _end;

    /// <summary>Creates the player; it stops whenever another event is opened or the event closes.</summary>
    /// <param name="session">The open event.</param>
    /// <param name="media">Finds music files.</param>
    /// <param name="outputs">Opens the preview output.</param>
    /// <param name="clock">Times fades.</param>
    public PreviewPlayer(IEventSession session, IMediaStore media, IAudioOutputFactory outputs, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(session);
        _media = media;
        _outputs = outputs;
        _clock = clock;
        _curves = new CurvedFades(clock);
        CompetitionEvent? current = null;
        session.Changed += (_, _) =>
        {
            if (!ReferenceEquals(current, session.Current))
            {
                current = session.Current;
                Stop();
            }
        };
    }

    /// <summary>Gets whether a usable output is chosen, so <see cref="Play"/> can play.</summary>
    public bool IsConfigured
    {
        get
        {
            lock (_gate)
            {
                return _configured;
            }
        }
    }

    /// <summary>Chooses the preview output.</summary>
    /// <param name="deviceIndex">The device number.</param>
    /// <param name="configured">Whether a usable preview output is chosen at all.</param>
    public void Configure(int? deviceIndex, bool configured)
    {
        lock (_gate)
        {
            StopLocked();
            _output?.Dispose();
            _output = null;
            _device = deviceIndex;
            _configured = configured;
        }
    }

    /// <summary>Plays music from <paramref name="start"/> to <paramref name="end"/>; what played before stops.</summary>
    /// <param name="asset">The music.</param>
    /// <param name="title">What to show.</param>
    /// <param name="start">Where to start.</param>
    /// <param name="end">Where to stop, or <see langword="null"/> for the end of the file.</param>
    /// <param name="fade">Fades the music in, and what played out, as a rehearsal's crossfade; <see langword="null"/> cuts.</param>
    /// <exception cref="DomainException">No preview output is chosen.</exception>
    /// <exception cref="AudioException">The file or the output cannot be opened.</exception>
    public void Play(AudioAsset asset, string title, TimeSpan start, TimeSpan? end, PreviewFade? fade = null)
    {
        ArgumentNullException.ThrowIfNull(asset);
        lock (_gate)
        {
            if (!_configured)
            {
                throw new DomainException(DomainErrorCode.PreviewOutputNeeded, "No preview output is chosen.");
            }

            var path = _media.FindPath(asset.ContentHash)
                ?? throw new AudioException($"The music file '{asset.FileName}' is missing on this computer.");
            var fading = fade is { Length.Ticks: > 0 } ? fade : null;
            if (fading is null)
            {
                StopLocked();
            }
            else
            {
                FadeAway(fading);
            }

            _output ??= _outputs.Open(_device);
            _clip = _output.Load(path);
            _clip.Seek(start);
            if (fading is not null)
            {
                // Silent before it starts, so the first moment is not heard at full level.
                _curves.Fade(_clip, 0f, 1f, fading.Length, fading.Curve);
                RunTimer();
            }

            _clip.Play();
            (_title, _start, _end) = (title, start, end ?? asset.Duration);
        }
    }

    /// <summary>Fades out what plays, as a sequence's end fade; it stops at its end point as before.</summary>
    /// <param name="fade">The fade.</param>
    public void FadeOut(PreviewFade fade)
    {
        ArgumentNullException.ThrowIfNull(fade);
        lock (_gate)
        {
            if (_clip is { } clip)
            {
                _curves.Fade(clip, 1f, 0f, fade.Length, fade.Curve);
                RunTimer();
            }
        }
    }

    /// <summary>
    /// Steps curved fades on and releases music that has faded out. Called by
    /// the player's own timer while a fade runs; a test can call it by hand.
    /// </summary>
    public void Tick()
    {
        lock (_gate)
        {
            var now = _clock.GetUtcNow();
            _curves.Tick(now);
            foreach (var done in _fading.Where(f => f.Until <= now).ToList())
            {
                Release(done.Clip);
                _fading.Remove(done);
            }

            if (_curves.IsEmpty && _fading.Count == 0)
            {
                _timer?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            }
        }
    }

    /// <summary>Stops the preview.</summary>
    public void Stop()
    {
        lock (_gate)
        {
            StopLocked();
        }
    }

    /// <summary>Gets what plays; stops the preview once it passes its end point.</summary>
    /// <returns>The status.</returns>
    public PreviewStatus GetStatus()
    {
        lock (_gate)
        {
            if (_clip is not { } clip || clip.HasEnded || clip.Position >= _end)
            {
                StopLocked();
                return PreviewStatus.Idle;
            }

            return new PreviewStatus(clip.IsPlaying, _title, clip.Position - _start, _end - _start);
        }
    }

    /// <summary>Stops and releases the preview output.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            StopLocked();
            _timer?.Dispose();
            _timer = null;
            _output?.Dispose();
            _output = null;
        }
    }

    /// <summary>The music playing goes out over the fade; it keeps playing until then.</summary>
    private void FadeAway(PreviewFade fade)
    {
        if (_clip is { IsPlaying: true } clip)
        {
            _curves.Fade(clip, 1f, 0f, fade.Length, fade.Curve);
            _fading.Add((clip, _clock.GetUtcNow() + fade.Length));
        }
        else if (_clip is { } stopped)
        {
            Release(stopped);
        }

        _clip = null;
    }

    private void RunTimer()
    {
        if (_timer is null)
        {
            _timer = _clock.CreateTimer(_ => Tick(), null, PlaybackTicker.Interval, PlaybackTicker.Interval);
        }
        else
        {
            _timer.Change(PlaybackTicker.Interval, PlaybackTicker.Interval);
        }
    }

    private void Release(IAudioClip clip)
    {
        _curves.Drop(clip);
        clip.Dispose();
    }

    private void StopLocked()
    {
        if (_clip is { } clip)
        {
            Release(clip);
        }

        _fading.ForEach(f => Release(f.Clip));
        _fading.Clear();
        _clip = null;
        _title = null;
    }
}
