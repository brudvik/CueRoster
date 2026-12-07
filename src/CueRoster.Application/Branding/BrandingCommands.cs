using CueRoster.Application.Auditing;
using CueRoster.Application.Messaging;
using CueRoster.Application.Persistence;
using CueRoster.Application.Session;
using CueRoster.Domain;
using CueRoster.Domain.Branding;

namespace CueRoster.Application.Branding;

/// <summary>
/// Reads a picture file to check that it can be printed as a logo and to
/// pick its colour. Implemented by the infrastructure layer, which can decode
/// pictures.
/// </summary>
public interface ILogoReader
{
    /// <summary>Checks a picture and picks the colour reports should use with it.</summary>
    /// <param name="path">The picture file.</param>
    /// <returns>The logo's main colour as <c>#RRGGBB</c>, or <see langword="null"/> for a logo without a clear colour.</returns>
    /// <exception cref="DomainException">The file is not a PNG, JPEG or WebP picture, or is too large (<see cref="DomainErrorCode.InvalidImage"/>).</exception>
    string? ReadAccent(string path);

    /// <summary>
    /// Checks, from the file's header only, that a picture is one CueRoster
    /// may decode: a logo that came inside a document never went through
    /// <see cref="ReadAccent"/>, so it is checked again before it is shown or printed.
    /// </summary>
    /// <param name="path">The picture file.</param>
    /// <returns>Whether it is a PNG, JPEG or WebP picture of an allowed size and shape.</returns>
    bool IsUsable(string path);
}

/// <summary>
/// Copies a picture into this computer's media store and returns it as a
/// logo, with its colour. Does not change the event: send
/// <see cref="SetEventLogo"/> with the result (so the change log holds the
/// logo, not a path on this computer).
/// </summary>
/// <param name="FilePath">The picture file.</param>
public sealed record ImportLogo(string FilePath) : ICommand<EventLogo>;

/// <summary>Sets or removes the organiser's logo of the open event.</summary>
/// <param name="Logo">The logo from <see cref="ImportLogo"/>, or <see langword="null"/> to print CueRoster's.</param>
public sealed record SetEventLogo(EventLogo? Logo) : ICommand<Unit>, ISetupChange;

/// <summary>Chooses the colour of the open event's reports, or goes back to the logo's colour.</summary>
/// <param name="Color">A colour like <c>#1425D4</c>, or <see langword="null"/> for the logo's colour.</param>
public sealed record SetEventAccent(string? Color) : ICommand<Unit>, ISetupChange;

/// <summary>Handles <see cref="ImportLogo"/>.</summary>
/// <param name="media">The store the picture is copied into, by content.</param>
/// <param name="reader">Checks the picture and picks its colour.</param>
public sealed class ImportLogoHandler(IMediaStore media, ILogoReader reader) : ICommandHandler<ImportLogo, EventLogo>
{
    /// <summary>Pictures larger than this are refused: a logo never needs it, and a document is sent around.</summary>
    public const long MaxBytes = 10L * 1024 * 1024;

    /// <inheritdoc />
    public async Task<EventLogo> HandleAsync(ImportLogo command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (new FileInfo(command.FilePath).Length > MaxBytes)
        {
            throw new DomainException(DomainErrorCode.InvalidImage, "The picture is larger than 10 MB.");
        }

        // Check the picture before storing it, so a file that is not a
        // picture never lands in the media store.
        var accent = await Task.Run(() => reader.ReadAccent(command.FilePath), cancellationToken).ConfigureAwait(false);

        string hash;
        var source = File.OpenRead(command.FilePath);
        await using (source.ConfigureAwait(false))
        {
            hash = await media.AddAsync(source, Path.GetExtension(command.FilePath), cancellationToken).ConfigureAwait(false);
        }

        return new EventLogo(hash, Path.GetFileName(command.FilePath), accent);
    }
}

/// <summary>Handles <see cref="SetEventLogo"/>.</summary>
/// <param name="session">The session holding the open event.</param>
public sealed class SetEventLogoHandler(IEventSession session) : EventCommandHandler<SetEventLogo, Unit>(session)
{
    /// <inheritdoc />
    protected override Unit Execute(CompetitionEvent evt, SetEventLogo command)
    {
        evt.SetLogo(command.Logo);
        return Unit.Value;
    }
}

/// <summary>Handles <see cref="SetEventAccent"/>.</summary>
/// <param name="session">The session holding the open event.</param>
public sealed class SetEventAccentHandler(IEventSession session) : EventCommandHandler<SetEventAccent, Unit>(session)
{
    /// <inheritdoc />
    protected override Unit Execute(CompetitionEvent evt, SetEventAccent command)
    {
        evt.SetAccentColor(command.Color);
        return Unit.Value;
    }
}

/// <summary>Gets the open event's logo and colours.</summary>
public sealed record GetEventBranding : IQuery<EventBranding>;

/// <summary>The open event's logo and colours.</summary>
/// <param name="LogoPath">Where the logo picture is on this computer, or <see langword="null"/> without a logo (or when it is missing).</param>
/// <param name="LogoFileName">The logo's original file name, if there is a logo.</param>
/// <param name="LogoAccent">The colour picked from the logo, if any.</param>
/// <param name="ChosenAccent">The colour chosen for the event, if any.</param>
/// <param name="Accent">The colour reports use.</param>
public sealed record EventBranding(string? LogoPath, string? LogoFileName, string? LogoAccent, string? ChosenAccent, string Accent)
{
    /// <summary>Gets the branding without an event: CueRoster's logo and blue.</summary>
    public static EventBranding None { get; } = new(null, null, null, null, BrandColor.Default);
}

/// <summary>Handles <see cref="GetEventBranding"/>.</summary>
/// <param name="session">The session holding the open event.</param>
/// <param name="media">Finds the logo picture.</param>
/// <param name="reader">Checks the logo before anyone decodes it.</param>
public sealed class GetEventBrandingHandler(IEventSession session, IMediaStore media, ILogoReader reader)
    : EventQueryHandler<GetEventBranding, EventBranding>(session)
{
    /// <inheritdoc />
    protected override EventBranding Read(CompetitionEvent evt, GetEventBranding query) => Of(evt, media, reader);

    /// <summary>
    /// Gets an event's branding. A logo that is missing or fails the check
    /// has no path, so it is neither previewed nor printed (CueRoster's is).
    /// </summary>
    /// <param name="evt">The event.</param>
    /// <param name="media">Finds the logo picture.</param>
    /// <param name="reader">Checks the logo.</param>
    /// <returns>The branding.</returns>
    internal static EventBranding Of(CompetitionEvent evt, IMediaStore media, ILogoReader reader) =>
        new(
            evt.Logo is { } logo && media.FindPath(logo.ContentHash) is { } path && reader.IsUsable(path) ? path : null,
            evt.Logo?.FileName,
            evt.Logo?.Accent,
            evt.AccentColor,
            evt.EffectiveAccent);
}
