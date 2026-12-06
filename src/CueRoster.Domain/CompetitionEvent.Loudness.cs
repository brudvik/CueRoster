using CueRoster.Domain.Music;

namespace CueRoster.Domain;

// Loudness measurements of the event's music.
public sealed partial class CompetitionEvent
{
    /// <summary>Gets the content hashes of music not measured yet, each once.</summary>
    /// <returns>The hashes.</returns>
    public IReadOnlySet<string> GetUnmeasuredAudio() =>
        Entries.SelectMany(entry => entry.Tracks).Select(track => track.Asset)
            .Concat(_favorites.Select(favorite => favorite.Asset))
            .Where(asset => asset.Loudness is null)
            .Select(asset => asset.ContentHash)
            .ToHashSet(StringComparer.Ordinal);

    /// <summary>
    /// Records the loudness of a music file on every track and favorite that
    /// uses it. The same file always measures the same, so all are updated.
    /// </summary>
    /// <param name="contentHash">The file.</param>
    /// <param name="loudness">The measurement.</param>
    /// <returns>How many tracks and favorites were updated.</returns>
    public int ApplyLoudness(string contentHash, Loudness loudness)
    {
        ArgumentNullException.ThrowIfNull(loudness);
        var count = 0;
        foreach (var track in Entries.SelectMany(entry => entry.Tracks).Where(t => t.Asset.ContentHash == contentHash))
        {
            track.SetLoudness(loudness);
            count++;
        }

        foreach (var favorite in _favorites.Where(f => f.Asset.ContentHash == contentHash))
        {
            favorite.SetLoudness(loudness);
            count++;
        }

        return count;
    }
}
