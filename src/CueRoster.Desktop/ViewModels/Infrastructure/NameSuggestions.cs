namespace CueRoster.Desktop.ViewModels.Infrastructure;

/// <summary>
/// Puts together the names offered as the operator types: the open event's
/// own names first (the club typed a minute ago is the likeliest), then the
/// names this computer remembers from earlier events.
/// </summary>
public static class NameSuggestions
{
    /// <summary>Combines names, once each with case ignored, leaving out <paramref name="exclude"/>.</summary>
    /// <param name="current">The open event's names.</param>
    /// <param name="remembered">Names remembered from earlier events.</param>
    /// <param name="exclude">Names not to offer, such as teams already in the event.</param>
    /// <returns>The names, current first.</returns>
    public static IReadOnlyList<string> Combine(
        IEnumerable<string?> current, IEnumerable<string> remembered, IEnumerable<string?>? exclude = null)
    {
        var skip = new HashSet<string>(
            (exclude ?? []).OfType<string>().Select(n => n.Trim()), StringComparer.CurrentCultureIgnoreCase);
        return [.. current.Concat(remembered)
            .Select(n => n?.Trim())
            .OfType<string>()
            .Where(n => n.Length > 0 && !skip.Contains(n))
            .Distinct(StringComparer.CurrentCultureIgnoreCase)];
    }
}
