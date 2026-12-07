using CueRoster.Application.Messaging;
using CueRoster.Application.Session;

namespace CueRoster.Application.Settings;

// The names this computer has seen in events it saved or opened, offered
// again as the operator types: the same clubs and halls come back every
// season. They stay on this computer, are not part of any event and can be
// cleared from the settings. Not IEventChange: nothing here is logged.

/// <summary>Names remembered on this computer, most recently used first.</summary>
/// <param name="Teams">Team and soloist names.</param>
/// <param name="Clubs">Club names.</param>
/// <param name="Halls">Hall names.</param>
/// <param name="Categories">Classes, such as "Junior team".</param>
public sealed record RememberedNames(
    IReadOnlyList<string> Teams, IReadOnlyList<string> Clubs, IReadOnlyList<string> Halls, IReadOnlyList<string> Categories)
{
    /// <summary>The most names kept of each kind; older ones are forgotten first.</summary>
    public const int MaxPerKind = 400;

    /// <summary>Gets a memory with no names.</summary>
    public static RememberedNames None { get; } = new([], [], [], []);

    /// <summary>Gets whether no names are remembered.</summary>
    public bool IsEmpty => Teams.Count + Clubs.Count + Halls.Count + Categories.Count == 0;

    /// <summary>
    /// Puts <paramref name="recent"/> first and keeps the older names after
    /// them, once each (case ignored), up to <see cref="MaxPerKind"/>.
    /// </summary>
    /// <param name="recent">The names just seen.</param>
    /// <param name="older">The names remembered before.</param>
    /// <returns>The merged list.</returns>
    public static IReadOnlyList<string> Merge(IEnumerable<string?> recent, IEnumerable<string> older) =>
        [.. recent.Concat(older)
            .Select(n => n?.Trim())
            .Where(n => !string.IsNullOrEmpty(n))
            .Select(n => n!)
            .Distinct(StringComparer.CurrentCultureIgnoreCase)
            .Take(MaxPerKind)];
}

/// <summary>Keeps <see cref="RememberedNames"/> on this computer.</summary>
public interface INameMemoryStore
{
    /// <summary>Reads the names; none when nothing is kept or the file is damaged.</summary>
    /// <returns>The names.</returns>
    RememberedNames Load();

    /// <summary>Keeps the names, replacing what was kept.</summary>
    /// <param name="names">The names.</param>
    void Save(RememberedNames names);
}

/// <summary>Reads the names remembered on this computer.</summary>
public sealed record GetRememberedNames : IQuery<RememberedNames>;

/// <summary>Remembers the names in the open event: its teams, clubs, halls and classes.</summary>
public sealed record RememberEventNames : ICommand<Unit>;

/// <summary>Forgets every remembered name.</summary>
public sealed record ForgetRememberedNames : ICommand<Unit>;

/// <summary>Handles the name memory's commands and query.</summary>
/// <param name="store">Where the names are kept.</param>
/// <param name="session">The open event, whose names are remembered.</param>
public sealed class NameMemoryHandler(INameMemoryStore store, IEventSession session) :
    IQueryHandler<GetRememberedNames, RememberedNames>,
    ICommandHandler<RememberEventNames, Unit>,
    ICommandHandler<ForgetRememberedNames, Unit>
{
    /// <inheritdoc />
    public Task<RememberedNames> HandleAsync(GetRememberedNames query, CancellationToken cancellationToken) =>
        Task.FromResult(store.Load());

    /// <inheritdoc />
    public Task<Unit> HandleAsync(RememberEventNames command, CancellationToken cancellationToken)
    {
        if (session.Current is not { } evt)
        {
            return Task.FromResult(Unit.Value);
        }

        var old = store.Load();
        store.Save(new RememberedNames(
            RememberedNames.Merge(evt.Teams.Select(t => t.Name), old.Teams),
            RememberedNames.Merge(evt.Teams.Select(t => t.Club), old.Clubs),
            RememberedNames.Merge(evt.Halls.Select(h => h.Name), old.Halls),
            RememberedNames.Merge(evt.Teams.SelectMany(t => t.Entries).Select(e => e.Category), old.Categories)));
        return Task.FromResult(Unit.Value);
    }

    /// <inheritdoc />
    public Task<Unit> HandleAsync(ForgetRememberedNames command, CancellationToken cancellationToken)
    {
        store.Save(RememberedNames.None);
        return Task.FromResult(Unit.Value);
    }
}
