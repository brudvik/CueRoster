using System.Globalization;

namespace CueRoster.Desktop.ViewModels.Infrastructure;

/// <summary>
/// Shows and reads playing times as <c>m:ss</c>, the way drill and dance
/// rules state them (for example "max 4:30").
/// </summary>
public static class TimeText
{
    /// <summary>Formats a time as <c>m:ss</c>, or <c>h:mm:ss</c> from one hour.</summary>
    /// <param name="time">The time; negative values show as 0:00.</param>
    /// <returns>The text.</returns>
    public static string Format(TimeSpan time)
    {
        if (time < TimeSpan.Zero)
        {
            time = TimeSpan.Zero;
        }

        return time.TotalHours >= 1
            ? time.ToString(@"h\:mm\:ss", CultureInfo.InvariantCulture)
            : string.Create(CultureInfo.InvariantCulture, $"{(int)time.TotalMinutes}:{time.Seconds:00}");
    }

    /// <summary>Formats an optional time; empty when there is none.</summary>
    /// <param name="time">The time.</param>
    /// <returns>The text, or an empty string.</returns>
    public static string Format(TimeSpan? time) => time is { } t ? Format(t) : string.Empty;

    /// <summary>
    /// Reads <c>m:ss</c>, <c>m:ss.f</c> or plain seconds. Empty text means "no time".
    /// </summary>
    /// <param name="text">The text typed by the user.</param>
    /// <param name="time">The time read, or <see langword="null"/> for empty text.</param>
    /// <returns><see langword="false"/> when the text is not a time.</returns>
    public static bool TryParse(string? text, out TimeSpan? time)
    {
        time = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        var parts = text.Trim().Replace(',', '.').Split(':');
        if (parts.Length > 2
            || !double.TryParse(parts[^1], NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds)
            || seconds < 0)
        {
            return false;
        }

        var minutes = 0;
        if (parts.Length == 2 && (!int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out minutes)))
        {
            return false;
        }

        time = TimeSpan.FromMinutes(minutes) + TimeSpan.FromSeconds(seconds);
        return true;
    }
}
