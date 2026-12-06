using CueRoster.Application.Auditing;
using CueRoster.Application.Messaging;
using CueRoster.Application.Session;
using CueRoster.Domain;
using CueRoster.Domain.Music;

namespace CueRoster.Application.Teams;

/// <summary>Adds a music track to an entry.</summary>
/// <param name="Entry">The entry.</param>
/// <param name="Title">The track title, for example "Entrance".</param>
/// <param name="Asset">The music file, already imported and hashed.</param>
/// <param name="Index">Where to insert it, or <see langword="null"/> to add it last.</param>
public sealed record AttachTrack(EntryId Entry, string Title, AudioAsset Asset, int? Index)
    : ICommand<TrackId>, ISetupChange;

/// <summary>Renames a track.</summary>
/// <param name="Entry">The entry the track belongs to.</param>
/// <param name="Track">The track.</param>
/// <param name="Title">The new title.</param>
public sealed record RenameTrack(EntryId Entry, TrackId Track, string Title) : ICommand<Unit>, ISetupChange;

/// <summary>Sets where a track starts and stops within its file.</summary>
/// <param name="Entry">The entry the track belongs to.</param>
/// <param name="Track">The track.</param>
/// <param name="Start">Where playback starts.</param>
/// <param name="End">Where playback stops, or <see langword="null"/> for the end of the file.</param>
public sealed record TrimTrack(EntryId Entry, TrackId Track, TimeSpan Start, TimeSpan? End)
    : ICommand<Unit>, ISetupChange;

/// <summary>Trims noticeable silence at the start and end of a track. Returns whether anything was trimmed.</summary>
/// <param name="Entry">The entry the track belongs to.</param>
/// <param name="Track">The track.</param>
public sealed record TrimSilence(EntryId Entry, TrackId Track) : ICommand<bool>, ISetupChange;

/// <summary>Moves a track within its entry.</summary>
/// <param name="Entry">The entry the track belongs to.</param>
/// <param name="Track">The track.</param>
/// <param name="NewIndex">The position after the move.</param>
public sealed record MoveTrack(EntryId Entry, TrackId Track, int NewIndex) : ICommand<Unit>, ISetupChange;

/// <summary>Removes a track from an entry.</summary>
/// <param name="Entry">The entry the track belongs to.</param>
/// <param name="Track">The track.</param>
public sealed record RemoveTrack(EntryId Entry, TrackId Track) : ICommand<Unit>, ISetupChange;

/// <summary>Handles <see cref="AttachTrack"/>.</summary>
/// <param name="session">The session holding the open event.</param>
public sealed class AttachTrackHandler(IEventSession session) : EventCommandHandler<AttachTrack, TrackId>(session)
{
    /// <inheritdoc />
    protected override TrackId Execute(CompetitionEvent evt, AttachTrack command) =>
        evt.AttachTrack(command.Entry, command.Title, command.Asset, command.Index);
}

/// <summary>Handles <see cref="RenameTrack"/>.</summary>
/// <param name="session">The session holding the open event.</param>
public sealed class RenameTrackHandler(IEventSession session) : EventCommandHandler<RenameTrack, Unit>(session)
{
    /// <inheritdoc />
    protected override Unit Execute(CompetitionEvent evt, RenameTrack command)
    {
        evt.RenameTrack(command.Entry, command.Track, command.Title);
        return Unit.Value;
    }
}

/// <summary>Handles <see cref="TrimTrack"/>.</summary>
/// <param name="session">The session holding the open event.</param>
public sealed class TrimTrackHandler(IEventSession session) : EventCommandHandler<TrimTrack, Unit>(session)
{
    /// <inheritdoc />
    protected override Unit Execute(CompetitionEvent evt, TrimTrack command)
    {
        evt.TrimTrack(command.Entry, command.Track, command.Start, command.End);
        return Unit.Value;
    }
}

/// <summary>Handles <see cref="TrimSilence"/>.</summary>
/// <param name="session">The session holding the open event.</param>
public sealed class TrimSilenceHandler(IEventSession session) : EventCommandHandler<TrimSilence, bool>(session)
{
    /// <inheritdoc />
    protected override bool Execute(CompetitionEvent evt, TrimSilence command) =>
        evt.TrimSilence(command.Entry, command.Track);
}

/// <summary>Handles <see cref="MoveTrack"/>.</summary>
/// <param name="session">The session holding the open event.</param>
public sealed class MoveTrackHandler(IEventSession session) : EventCommandHandler<MoveTrack, Unit>(session)
{
    /// <inheritdoc />
    protected override Unit Execute(CompetitionEvent evt, MoveTrack command)
    {
        evt.MoveTrack(command.Entry, command.Track, command.NewIndex);
        return Unit.Value;
    }
}

/// <summary>Handles <see cref="RemoveTrack"/>.</summary>
/// <param name="session">The session holding the open event.</param>
public sealed class RemoveTrackHandler(IEventSession session) : EventCommandHandler<RemoveTrack, Unit>(session)
{
    /// <inheritdoc />
    protected override Unit Execute(CompetitionEvent evt, RemoveTrack command)
    {
        evt.RemoveTrack(command.Entry, command.Track);
        return Unit.Value;
    }
}
