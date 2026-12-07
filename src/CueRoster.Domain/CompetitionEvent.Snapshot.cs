using CueRoster.Domain.Music;
using CueRoster.Domain.Snapshots;
using CueRoster.Domain.Teams;

namespace CueRoster.Domain;

// Turning an event into a snapshot (for saving). The opposite direction is in
// CompetitionEvent.Restore.cs.
public sealed partial class CompetitionEvent
{
    /// <summary>Copies the whole event into plain data, ready to be saved.</summary>
    /// <returns>A snapshot of the event as it is now.</returns>
    public EventSnapshot ToSnapshot() =>
        new(
            EventSnapshot.CurrentFormatVersion,
            Id.Value,
            Name,
            Date,
            _halls.Select(hall => new HallSnapshot(
                    hall.Id.Value,
                    hall.Name,
                    hall.Zones.Select(zone => new ZoneSnapshot(zone.Id.Value, zone.Name)).ToList()))
                .ToList(),
            _teams.Select(team => new TeamSnapshot(
                    team.Id.Value,
                    team.Name,
                    team.Club,
                    team.Entries.Select(entry => new EntrySnapshot(
                            entry.Id.Value,
                            entry.Title,
                            entry.Category,
                            entry.MaxDuration,
                            entry.Tracks.Select(track => new TrackSnapshot(
                                    track.Id.Value, track.Title, ToSnapshot(track.Asset), track.Start, track.End))
                                .ToList(),
                            entry.Announcement,
                            ToSnapshot(Current(entry))))
                        .ToList()))
                .ToList(),
            // Run orders follow the display order of zones, so the file reads naturally.
            Zones.Select(zone => GetRunOrder(zone.Id))
                .Select(runOrder => new RunOrderSnapshot(
                    runOrder.ZoneId.Value,
                    runOrder.Items.Select(item => new ProgramItemSnapshot(
                            item.Id.Value, item.Kind, item.EntryId?.Value, item.Label, item.Duration))
                        .ToList(),
                    runOrder.StartTime,
                    runOrder.Changeover))
                .ToList(),
            _favorites.Select(favorite => new FavoriteSnapshot(
                    favorite.Id.Value, favorite.Title, ToSnapshot(favorite.Asset)))
                .ToList(),
            ChangeLog.Entries.Select(entry => new ChangeLogEntrySnapshot(
                    entry.Timestamp, entry.Operator, entry.Machine, entry.Zone?.Value, entry.Action, entry.Details))
                .ToList(),
            IsSetupLocked,
            Logo is null && AccentColor is null
                ? null
                : new BrandingSnapshot(Logo?.ContentHash, Logo?.FileName, Logo?.Accent, AccentColor));

    /// <summary>Gets the content hashes of every music file the event refers to.</summary>
    /// <returns>Each hash once, for tracks and favorites.</returns>
    public IReadOnlySet<string> GetReferencedAudio() =>
        Entries.SelectMany(entry => entry.Tracks).Select(track => track.Asset.ContentHash)
            .Concat(_favorites.Select(favorite => favorite.Asset.ContentHash))
            .ToHashSet(StringComparer.Ordinal);

    /// <summary>Gets the content hashes of every file the document must carry: music and the logo.</summary>
    /// <returns>Each hash once.</returns>
    public IReadOnlySet<string> GetReferencedMedia()
    {
        var hashes = new HashSet<string>(GetReferencedAudio(), StringComparer.Ordinal);
        if (Logo is not null)
        {
            hashes.Add(Logo.ContentHash);
        }

        return hashes;
    }

    private static AudioAssetSnapshot ToSnapshot(AudioAsset asset) =>
        new(asset.ContentHash, asset.FileName, asset.Duration, asset.Loudness?.Integrated, asset.Loudness?.Peak,
            asset.Loudness?.LeadingSilence, asset.Loudness?.TrailingSilence);

    private static SequenceSnapshot? ToSnapshot(EntrySequence? sequence) =>
        sequence is null ? null : new SequenceSnapshot(
            sequence.StartDelay,
            [.. sequence.Transitions.Select(t => new TransitionSnapshot(t.Track.Value, t.Duration, t.Crossfade, t.Hold))],
            sequence.FadeOut,
            [.. sequence.CuePoints.Select(c => new CuePointSnapshot(c.Id, c.Track.Value, c.At, c.Name, c.Kind, c.Value))],
            sequence.FadeIn,
            sequence.Curve,
            [.. sequence.Beats.Select(b => new BeatSnapshot(b.Track.Value, b.Bpm, b.FirstBeat))]);
}
