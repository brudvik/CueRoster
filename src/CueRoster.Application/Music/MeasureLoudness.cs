using CueRoster.Application.Messaging;
using CueRoster.Application.Persistence;
using CueRoster.Application.Playback;
using CueRoster.Application.Session;
using CueRoster.Domain.Music;

namespace CueRoster.Application.Music;

/// <summary>A loudness measurement of one music file.</summary>
/// <param name="ContentHash">The file.</param>
/// <param name="Loudness">The measurement.</param>
public sealed record LoudnessResult(string ContentHash, Loudness Loudness);

/// <summary>
/// Measures the open event's music that has no loudness yet (from files made
/// before CueRoster measured it). Only reads: the results are applied with
/// <see cref="ApplyLoudness"/>, so the event is never changed off the UI thread.
/// </summary>
public sealed record MeasureMissingLoudness : IQuery<IReadOnlyList<LoudnessResult>>;

/// <summary>Records loudness measurements in the open event.</summary>
/// <param name="Results">The measurements.</param>
public sealed record ApplyLoudness(IReadOnlyList<LoudnessResult> Results) : ICommand<int>;

/// <summary>Handles <see cref="MeasureMissingLoudness"/> and <see cref="ApplyLoudness"/>.</summary>
/// <param name="session">The open event.</param>
/// <param name="media">Finds the music files.</param>
/// <param name="meter">Measures them.</param>
public sealed class LoudnessHandler(IEventSession session, IMediaStore media, ILoudnessMeter meter) :
    IQueryHandler<MeasureMissingLoudness, IReadOnlyList<LoudnessResult>>,
    ICommandHandler<ApplyLoudness, int>
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<LoudnessResult>> HandleAsync(
        MeasureMissingLoudness query, CancellationToken cancellationToken)
    {
        // Read the list on the caller's thread; measure on a worker.
        var paths = session.Current?.GetUnmeasuredAudio()
            .Select(hash => (Hash: hash, Path: media.FindPath(hash)))
            .Where(file => file.Path is not null)
            .ToList() ?? [];

        return await Task.Run(
            () =>
            {
                var results = new List<LoudnessResult>();
                foreach (var (hash, path) in paths)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (meter.Measure(path!) is { } loudness)
                    {
                        results.Add(new LoudnessResult(hash, loudness));
                    }
                }

                return (IReadOnlyList<LoudnessResult>)results;
            },
            cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    /// <remarks>
    /// Not a logged change: a measurement is a fact about the file, not a
    /// decision anyone made. The event is marked changed so it is saved.
    /// </remarks>
    public Task<int> HandleAsync(ApplyLoudness command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var evt = session.Current;
        var count = evt is null ? 0 : command.Results.Sum(r => evt.ApplyLoudness(r.ContentHash, r.Loudness));
        if (count > 0)
        {
            session.MarkChanged();
        }

        return Task.FromResult(count);
    }
}
