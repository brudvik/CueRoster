using System.Collections.Concurrent;
using CueRoster.Application.Messaging;
using CueRoster.Application.Persistence;
using CueRoster.Application.Settings;

namespace CueRoster.Application.Playback;

// The player's extras: levels, waveforms, seeking and the mixer settings.

/// <summary>Reads the show output's levels since the last read. The meters ask about 25 times a second.</summary>
public sealed record GetOutputLevels : IQuery<AudioLevels>;

/// <summary>Reads the waveform of a music file in the media store.</summary>
/// <param name="ContentHash">The file.</param>
public sealed record GetWaveform(string ContentHash) : IQuery<float[]?>;

/// <summary>Moves the play position of the current track (for rehearsals).</summary>
/// <param name="Elapsed">The time from the track's start point.</param>
public sealed record SeekPlayback(TimeSpan Elapsed) : ICommand<Unit>;

/// <summary>Sets the equaliser and master volume of this computer's show output, and saves them.</summary>
/// <param name="Equalizer">The bands.</param>
/// <param name="MasterVolume">The volume: 1 is unchanged, 0 silent, at most 2.</param>
public sealed record SetMixer(Equalizer Equalizer, double MasterVolume) : ICommand<Unit>;

/// <summary>Handles <see cref="GetOutputLevels"/>.</summary>
/// <param name="player">The player.</param>
public sealed class GetOutputLevelsHandler(ShowPlayer player) : IQueryHandler<GetOutputLevels, AudioLevels>
{
    /// <inheritdoc />
    public Task<AudioLevels> HandleAsync(GetOutputLevels query, CancellationToken cancellationToken) =>
        Task.FromResult(player.ReadLevels());
}

/// <summary>Handles <see cref="SeekPlayback"/>.</summary>
/// <param name="player">The player.</param>
public sealed class SeekPlaybackHandler(ShowPlayer player) : PlaybackHandler<SeekPlayback, Unit>(player)
{
    /// <inheritdoc />
    protected override Unit Execute(ShowPlayer player, SeekPlayback command)
    {
        player.Seek(command.Elapsed);
        return Unit.Value;
    }
}

/// <summary>Handles <see cref="SetMixer"/>: the player follows at once, and the settings are saved.</summary>
/// <param name="store">Where the settings are kept.</param>
/// <param name="player">The player.</param>
public sealed class SetMixerHandler(IMachineSettingsStore store, ShowPlayer player) : ICommandHandler<SetMixer, Unit>
{
    /// <inheritdoc />
    public Task<Unit> HandleAsync(SetMixer command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        player.SetMixer(command.Equalizer, command.MasterVolume);
        store.Save(store.Load() with { Equalizer = player.Equalizer, MasterVolume = player.MasterVolume });
        return Task.FromResult(Unit.Value);
    }
}

/// <summary>
/// Remembers waveforms while the application runs: a file is decoded once,
/// however often its track plays. A file never changes (it is named by its
/// content), so a remembered waveform is never out of date.
/// </summary>
public sealed class WaveformCache
{
    /// <summary>How many slices a waveform has; enough for a wide panel.</summary>
    public const int Buckets = 600;

    private const int MaxFiles = 200;   // about 0.5 MB: a whole event's music
    private readonly ConcurrentDictionary<string, Lazy<float[]?>> _waveforms = new(StringComparer.Ordinal);

    /// <summary>Gets a waveform, reading it the first time.</summary>
    /// <param name="contentHash">The file.</param>
    /// <param name="read">Reads the waveform; called at most once per file at a time.</param>
    /// <returns>The waveform, or <see langword="null"/> when the file cannot be read.</returns>
    public float[]? Get(string contentHash, Func<float[]?> read)
    {
        if (_waveforms.Count >= MaxFiles)
        {
            _waveforms.Clear();
        }

        return _waveforms.GetOrAdd(contentHash, _ => new Lazy<float[]?>(read)).Value;
    }
}

/// <summary>Handles <see cref="GetWaveform"/>; the file is decoded on a worker thread.</summary>
/// <param name="media">Finds the file.</param>
/// <param name="reader">Decodes it.</param>
/// <param name="cache">Remembers waveforms.</param>
public sealed class GetWaveformHandler(IMediaStore media, IWaveformReader reader, WaveformCache cache) : IQueryHandler<GetWaveform, float[]?>
{
    /// <inheritdoc />
    public Task<float[]?> HandleAsync(GetWaveform query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (media.FindPath(query.ContentHash) is not { } path)
        {
            return Task.FromResult<float[]?>(null);
        }

        return Task.Run(() => cache.Get(query.ContentHash, () => reader.Read(path, WaveformCache.Buckets)), cancellationToken);
    }
}
