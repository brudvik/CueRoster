using CueRoster.Domain.Branding;

namespace CueRoster.Domain;

// The organiser's logo and colour, printed on the event's reports.
public sealed partial class CompetitionEvent
{
    /// <summary>Gets the organiser's logo, if one is added.</summary>
    public EventLogo? Logo { get; private set; }

    /// <summary>
    /// Gets the colour chosen for this event (<c>#RRGGBB</c>), or
    /// <see langword="null"/> to use the logo's own colour.
    /// </summary>
    public string? AccentColor { get; private set; }

    /// <summary>
    /// Gets the colour reports use: the chosen colour, else the logo's colour,
    /// else CueRoster's own blue.
    /// </summary>
    public string EffectiveAccent => AccentColor ?? Logo?.Accent ?? BrandColor.Default;

    /// <summary>Sets or removes the logo.</summary>
    /// <param name="logo">The new logo, or <see langword="null"/> to print CueRoster's.</param>
    public void SetLogo(EventLogo? logo) => Logo = logo;

    /// <summary>Chooses a colour for the event, or goes back to the logo's colour.</summary>
    /// <param name="color">A colour like <c>#1425D4</c>, or <see langword="null"/> for the logo's colour.</param>
    /// <exception cref="DomainException">The colour is invalid.</exception>
    public void SetAccentColor(string? color) =>
        AccentColor = string.IsNullOrWhiteSpace(color) ? null : BrandColor.Normalize(color);
}
