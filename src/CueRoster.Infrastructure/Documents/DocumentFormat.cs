using System.Text.Json;
using System.Text.Json.Serialization;

namespace CueRoster.Infrastructure.Documents;

/// <summary>
/// Describes the <c>.cueroster</c> file format.
/// </summary>
/// <remarks>
/// A document is a ZIP archive, like a Word <c>.docx</c>:
/// <code>
/// manifest.json          what this file is, format version, when saved
/// event.json             the event (an EventSnapshot), readable JSON
/// media/&lt;hash&gt;.&lt;ext&gt;   each music file once, named by its SHA-256
/// </code>
/// JSON was chosen over an embedded database: an event is small, JSON needs
/// no native libraries on any platform, and the content stays readable when
/// something needs investigating.
/// </remarks>
public static class DocumentFormat
{
    /// <summary>The file extension, including the dot.</summary>
    public const string Extension = ".cueroster";

    /// <summary>The value of <see cref="DocumentManifest.Format"/> that marks a CueRoster document.</summary>
    public const string FormatName = "cueroster";

    /// <summary>The document format version written by this version of CueRoster.</summary>
    public const int CurrentVersion = 1;

    /// <summary>Archive path of the manifest.</summary>
    public const string ManifestEntry = "manifest.json";

    /// <summary>Archive path of the event data.</summary>
    public const string EventEntry = "event.json";

    /// <summary>Archive folder holding the music files, with a trailing slash.</summary>
    public const string MediaFolder = "media/";

    /// <summary>
    /// JSON settings for everything inside a document: camelCase names,
    /// indented for readability, enums written as text.
    /// </summary>
    public static JsonSerializerOptions JsonOptions { get; } = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };
}

/// <summary>The first thing in every document: identifies the file and its format.</summary>
/// <param name="Format">Always <see cref="DocumentFormat.FormatName"/>.</param>
/// <param name="FormatVersion">The document format version.</param>
/// <param name="Application">The application and version that saved the file.</param>
/// <param name="SavedAt">When the file was saved.</param>
public sealed record DocumentManifest(string Format, int FormatVersion, string Application, DateTimeOffset SavedAt);
