using CueRoster.Domain;

namespace CueRoster.Application.Persistence;

/// <summary>
/// Stores music files by content, so each file exists once on this computer
/// however many events or teams use it.
/// </summary>
/// <remarks>
/// Files are identified by their SHA-256 content hash. Playback always reads
/// from this local store, never from a USB stick or from inside a document.
/// Implemented by the infrastructure layer.
/// </remarks>
public interface IMediaStore
{
    /// <summary>Gets whether a file with this content is stored.</summary>
    /// <param name="contentHash">The SHA-256 of the file, 64 lower-case hexadecimal characters.</param>
    /// <returns><see langword="true"/> when the file is available.</returns>
    bool Contains(string contentHash);

    /// <summary>Gets the full path of a stored file.</summary>
    /// <param name="contentHash">The SHA-256 of the file.</param>
    /// <returns>The path, or <see langword="null"/> when the file is not stored.</returns>
    string? FindPath(string contentHash);

    /// <summary>Stores a file, computing its hash while copying.</summary>
    /// <param name="content">The file content; read to the end.</param>
    /// <param name="extension">The file extension including the dot, for example <c>.mp3</c>; decoders use it.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The SHA-256 of the stored content.</returns>
    Task<string> AddAsync(Stream content, string extension, CancellationToken cancellationToken);
}

/// <summary>
/// Reads and writes <c>.cueroster</c> documents: one file holding the event
/// and its music.
/// </summary>
public interface IEventDocumentStore
{
    /// <summary>Saves an event and the music it uses to a document.</summary>
    /// <remarks>
    /// The file is written next to the target and then swapped in, so a crash
    /// or full disk never leaves a half-written document behind.
    /// </remarks>
    /// <param name="evt">The event to save.</param>
    /// <param name="path">The document path.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>What was saved, including music that could not be included.</returns>
    Task<SaveResult> SaveAsync(CompetitionEvent evt, string path, CancellationToken cancellationToken);

    /// <summary>Opens a document: restores the event and makes its music available locally.</summary>
    /// <param name="path">The document path.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The restored event.</returns>
    /// <exception cref="EventDocumentException">The file is not a valid CueRoster document.</exception>
    Task<CompetitionEvent> OpenAsync(string path, CancellationToken cancellationToken);
}

/// <summary>The outcome of saving a document.</summary>
/// <param name="Path">Where the document was saved.</param>
/// <param name="MissingAudio">
/// Content hashes of music the event refers to but this computer does not have.
/// The document is saved without them; validation shows the affected tracks.
/// </param>
/// <param name="Size">The size of the saved file in bytes, music included.</param>
public sealed record SaveResult(string Path, IReadOnlyList<string> MissingAudio, long Size);

/// <summary>Thrown when a file cannot be opened as a CueRoster document.</summary>
public sealed class EventDocumentException : Exception
{
    /// <summary>Creates the exception with a default message.</summary>
    public EventDocumentException()
        : base("The file is not a valid CueRoster document.")
    {
    }

    /// <summary>Creates the exception with a message.</summary>
    /// <param name="message">What is wrong with the file.</param>
    public EventDocumentException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception with a message and cause.</summary>
    /// <param name="message">What is wrong with the file.</param>
    /// <param name="innerException">The underlying error.</param>
    public EventDocumentException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
