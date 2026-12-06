using CueRoster.Application.Messaging;
using CueRoster.Application.Persistence;
using CueRoster.Application.Playback;
using CueRoster.Domain.Music;

namespace CueRoster.Application.Music;

/// <summary>
/// Copies a music file into the local media store and reads its length,
/// giving an <see cref="AudioAsset"/> that can be attached to an entry or
/// used as a favorite.
/// </summary>
/// <remarks>
/// Importing does not change the event (attaching the asset does), so it is
/// not written to the change log. Importing the same file twice stores it once.
/// </remarks>
/// <param name="FilePath">The file to import, for example from a USB stick or an e-mail attachment.</param>
public sealed record ImportAudio(string FilePath) : ICommand<AudioAsset>;

/// <summary>Handles <see cref="ImportAudio"/>.</summary>
/// <param name="media">Stores the file by content.</param>
/// <param name="probe">Reads the length of the stored file.</param>
/// <param name="meter">Measures how loud the music is.</param>
public sealed class ImportAudioHandler(IMediaStore media, IAudioProbe probe, ILoudnessMeter meter) : ICommandHandler<ImportAudio, AudioAsset>
{
    /// <inheritdoc />
    /// <exception cref="AudioException">The file is not audio CueRoster can play.</exception>
    public async Task<AudioAsset> HandleAsync(ImportAudio command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        string hash;
        var source = File.OpenRead(command.FilePath);
        await using (source.ConfigureAwait(false))
        {
            hash = await media.AddAsync(source, Path.GetExtension(command.FilePath), cancellationToken)
                .ConfigureAwait(false);
        }

        // Probe the stored copy: it is what will be played, and it is local.
        var stored = media.FindPath(hash) ?? throw new AudioException("The imported file could not be found in the media store.");
        var duration = probe.GetDuration(stored);

        // Measuring decodes the whole file, which takes a moment: keep it off the UI thread.
        var loudness = await Task.Run(() => meter.Measure(stored), cancellationToken).ConfigureAwait(false);
        return new AudioAsset(hash, Path.GetFileName(command.FilePath), duration) { Loudness = loudness };
    }
}
