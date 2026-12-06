using CueRoster.Application.Auditing;
using CueRoster.Application.Messaging;
using CueRoster.Application.Session;
using CueRoster.Domain;

namespace CueRoster.Application.Teams;

/// <summary>Registers a team.</summary>
/// <param name="Name">The team name; unique within the event.</param>
/// <param name="Club">The club or organisation, if different from the name.</param>
public sealed record RegisterTeam(string Name, string? Club) : ICommand<TeamId>, ISetupChange;

/// <summary>Changes a team's name and club.</summary>
/// <param name="Team">The team.</param>
/// <param name="Name">The new name.</param>
/// <param name="Club">The new club, or <see langword="null"/> for none.</param>
public sealed record UpdateTeam(TeamId Team, string Name, string? Club) : ICommand<Unit>, ISetupChange;

/// <summary>Removes a team and its entries, also from every run order.</summary>
/// <param name="Team">The team.</param>
public sealed record RemoveTeam(TeamId Team) : ICommand<Unit>, ISetupChange;

/// <summary>Adds an entry (a performance) to a team.</summary>
/// <param name="Team">The team that performs.</param>
/// <param name="Title">The entry title.</param>
/// <param name="Category">The category or class, if any.</param>
/// <param name="MaxDuration">The maximum allowed time, if one is given.</param>
public sealed record AddEntry(TeamId Team, string Title, string? Category, TimeSpan? MaxDuration)
    : ICommand<EntryId>, ISetupChange;

/// <summary>Changes an entry's title, category and maximum time.</summary>
/// <param name="Entry">The entry.</param>
/// <param name="Title">The new title.</param>
/// <param name="Category">The new category, or <see langword="null"/> for none.</param>
/// <param name="MaxDuration">The new maximum time, or <see langword="null"/> for none.</param>
public sealed record UpdateEntry(EntryId Entry, string Title, string? Category, TimeSpan? MaxDuration)
    : ICommand<Unit>, ISetupChange;

/// <summary>Removes an entry, also from any run order.</summary>
/// <param name="Entry">The entry.</param>
public sealed record RemoveEntry(EntryId Entry) : ICommand<Unit>, ISetupChange;

/// <summary>Handles <see cref="RegisterTeam"/>.</summary>
/// <param name="session">The session holding the open event.</param>
public sealed class RegisterTeamHandler(IEventSession session) : EventCommandHandler<RegisterTeam, TeamId>(session)
{
    /// <inheritdoc />
    protected override TeamId Execute(CompetitionEvent evt, RegisterTeam command) =>
        evt.RegisterTeam(command.Name, command.Club);
}

/// <summary>Handles <see cref="UpdateTeam"/>.</summary>
/// <param name="session">The session holding the open event.</param>
public sealed class UpdateTeamHandler(IEventSession session) : EventCommandHandler<UpdateTeam, Unit>(session)
{
    /// <inheritdoc />
    protected override Unit Execute(CompetitionEvent evt, UpdateTeam command)
    {
        evt.UpdateTeam(command.Team, command.Name, command.Club);
        return Unit.Value;
    }
}

/// <summary>Handles <see cref="RemoveTeam"/>.</summary>
/// <param name="session">The session holding the open event.</param>
public sealed class RemoveTeamHandler(IEventSession session) : EventCommandHandler<RemoveTeam, Unit>(session)
{
    /// <inheritdoc />
    protected override Unit Execute(CompetitionEvent evt, RemoveTeam command)
    {
        evt.RemoveTeam(command.Team);
        return Unit.Value;
    }
}

/// <summary>Handles <see cref="AddEntry"/>.</summary>
/// <param name="session">The session holding the open event.</param>
public sealed class AddEntryHandler(IEventSession session) : EventCommandHandler<AddEntry, EntryId>(session)
{
    /// <inheritdoc />
    protected override EntryId Execute(CompetitionEvent evt, AddEntry command) =>
        evt.AddEntry(command.Team, command.Title, command.Category, command.MaxDuration);
}

/// <summary>Handles <see cref="UpdateEntry"/>.</summary>
/// <param name="session">The session holding the open event.</param>
public sealed class UpdateEntryHandler(IEventSession session) : EventCommandHandler<UpdateEntry, Unit>(session)
{
    /// <inheritdoc />
    protected override Unit Execute(CompetitionEvent evt, UpdateEntry command)
    {
        evt.UpdateEntry(command.Entry, command.Title, command.Category, command.MaxDuration);
        return Unit.Value;
    }
}

/// <summary>Handles <see cref="RemoveEntry"/>.</summary>
/// <param name="session">The session holding the open event.</param>
public sealed class RemoveEntryHandler(IEventSession session) : EventCommandHandler<RemoveEntry, Unit>(session)
{
    /// <inheritdoc />
    protected override Unit Execute(CompetitionEvent evt, RemoveEntry command)
    {
        evt.RemoveEntry(command.Entry);
        return Unit.Value;
    }
}
