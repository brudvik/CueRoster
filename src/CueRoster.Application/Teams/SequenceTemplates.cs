using CueRoster.Application.Messaging;
using CueRoster.Application.Settings;
using CueRoster.Domain;
using CueRoster.Domain.Teams;

namespace CueRoster.Application.Teams;

/// <summary>
/// A sequence's timing kept on this computer to use again for other entries:
/// the wait, the fades and the transitions by track position. Cue points and
/// beats are left out, since they belong to the music.
/// </summary>
/// <param name="Name">The template's name, such as "Drill – 3 tracks".</param>
/// <param name="StartDelay">The wait after GO.</param>
/// <param name="FadeIn">The fade in of the first track, if any.</param>
/// <param name="FadeOut">The fade at the end, if any.</param>
/// <param name="Curve">The fades' shape.</param>
/// <param name="Transitions">The transitions, by the position of the track they lead into (from 1).</param>
public sealed record SequenceTemplate(
    string Name, TimeSpan StartDelay, TimeSpan? FadeIn, TimeSpan? FadeOut, FadeCurve Curve, IReadOnlyList<TemplateTransition> Transitions)
{
    /// <summary>The most templates kept.</summary>
    public const int MaxTemplates = 50;

    /// <summary>The longest name.</summary>
    public const int MaxNameLength = 60;

    /// <summary>Makes a template of a sequence.</summary>
    /// <param name="name">The template's name.</param>
    /// <param name="sequence">The sequence.</param>
    /// <param name="tracks">The entry's tracks in order, to give each transition its position.</param>
    /// <returns>The template.</returns>
    public static SequenceTemplate From(string name, EntrySequence sequence, IReadOnlyList<TrackId> tracks)
    {
        ArgumentNullException.ThrowIfNull(sequence);
        ArgumentNullException.ThrowIfNull(tracks);
        var transitions = sequence.Transitions
            .Select(t => (Position: tracks.ToList().IndexOf(t.Track), t))
            .Where(x => x.Position >= 1)
            .Select(x => new TemplateTransition(x.Position, x.t.Duration, x.t.Crossfade, x.t.Hold))
            .ToList();
        return new SequenceTemplate(name, sequence.StartDelay, sequence.FadeIn, sequence.FadeOut, sequence.Curve, transitions).Clean();
    }

    /// <summary>The template applied to an entry's tracks (a position beyond the last track is left out).</summary>
    /// <param name="tracks">The entry's tracks in order.</param>
    /// <returns>The sequence, without cue points.</returns>
    public EntrySequence ToSequence(IReadOnlyList<TrackId> tracks)
    {
        ArgumentNullException.ThrowIfNull(tracks);
        return new EntrySequence(
            StartDelay,
            [.. Transitions.Where(t => t.Position >= 1 && t.Position < tracks.Count)
                .Select(t => new TrackTransition(tracks[t.Position], t.Duration, t.Crossfade, t.Hold))],
            FadeOut,
            [])
        {
            FadeIn = FadeIn,
            Curve = Curve,
        };
    }

    /// <summary>The template with every value in range, as read from a file someone may have edited.</summary>
    /// <returns>The tidied template.</returns>
    public SequenceTemplate Clean()
    {
        static TimeSpan Within(TimeSpan value, TimeSpan max) => value < TimeSpan.Zero ? TimeSpan.Zero : value > max ? max : value;
        static TimeSpan? Optional(TimeSpan? value, TimeSpan max) => value is { } v && v > TimeSpan.Zero ? Within(v, max) : null;
        var name = new string((Name ?? string.Empty).Where(c => !char.IsControl(c)).Take(MaxNameLength).ToArray()).Trim();
        return this with
        {
            Name = name.Length > 0 ? name : "?",
            StartDelay = Within(StartDelay, EntrySequence.MaxWait),
            FadeIn = Optional(FadeIn, EntrySequence.MaxFadeIn),
            FadeOut = Optional(FadeOut, EntrySequence.MaxFadeOut),
            Curve = Enum.IsDefined(Curve) ? Curve : FadeCurve.Linear,
            // A crossfade must last more than zero and at most the sequence's longest: otherwise it becomes a pause.
            Transitions = [.. (Transitions ?? []).Where(t => t is not null && t.Position is >= 1 and <= 100)
                .DistinctBy(t => t.Position)
                .Select(t => t.Crossfade && !t.Hold && t.Duration > TimeSpan.Zero
                    ? t with { Duration = Within(t.Duration, EntrySequence.MaxCrossfade) }
                    : t with { Duration = Within(t.Duration, EntrySequence.MaxWait), Crossfade = false })],
        };
    }
}

/// <summary>A transition in a template.</summary>
/// <param name="Position">The position of the track it leads into, from 1 (the second track).</param>
/// <param name="Duration">The pause or the crossfade.</param>
/// <param name="Crossfade">Whether it is a crossfade.</param>
/// <param name="Hold">Whether it is a stop that waits for GO.</param>
public sealed record TemplateTransition(int Position, TimeSpan Duration, bool Crossfade, bool Hold);

/// <summary>Gets this computer's sequence templates, by name.</summary>
public sealed record GetSequenceTemplates : IQuery<IReadOnlyList<SequenceTemplate>>;

/// <summary>Keeps a template on this computer, replacing one with the same name.</summary>
/// <param name="Template">The template.</param>
public sealed record SaveSequenceTemplate(SequenceTemplate Template) : ICommand<Unit>;

/// <summary>Removes a template from this computer.</summary>
/// <param name="Name">Its name.</param>
public sealed record RemoveSequenceTemplate(string Name) : ICommand<Unit>;

/// <summary>Handles the template commands and query, in this computer's settings.</summary>
/// <param name="store">This computer's settings.</param>
public sealed class SequenceTemplateHandler(IMachineSettingsStore store) :
    IQueryHandler<GetSequenceTemplates, IReadOnlyList<SequenceTemplate>>,
    ICommandHandler<SaveSequenceTemplate, Unit>,
    ICommandHandler<RemoveSequenceTemplate, Unit>
{
    /// <inheritdoc />
    public Task<IReadOnlyList<SequenceTemplate>> HandleAsync(GetSequenceTemplates query, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<SequenceTemplate>>([.. store.Load().SequenceTemplates.OrderBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase)]);

    /// <inheritdoc />
    public Task<Unit> HandleAsync(SaveSequenceTemplate command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var template = command.Template.Clean();
        var settings = store.Load();
        var others = settings.SequenceTemplates.Where(t => !Same(t.Name, template.Name)).ToList();
        if (others.Count >= SequenceTemplate.MaxTemplates)
        {
            throw new DomainException($"At most {SequenceTemplate.MaxTemplates} templates can be kept.");
        }

        store.Save(settings with { SequenceTemplates = [.. others, template] });
        return Task.FromResult(Unit.Value);
    }

    /// <inheritdoc />
    public Task<Unit> HandleAsync(RemoveSequenceTemplate command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var settings = store.Load();
        store.Save(settings with { SequenceTemplates = [.. settings.SequenceTemplates.Where(t => !Same(t.Name, command.Name))] });
        return Task.FromResult(Unit.Value);
    }

    private static bool Same(string a, string b) => string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);
}
