namespace CueRoster.Application.Playback;

// Audio ports. The application decides what to play and when; the audio
// layer only knows how to make sound. Keeping these interfaces small means
// the show logic can be tested with a fake output and no sound card.

/// <summary>Reads facts about music files without playing them.</summary>
public interface IAudioProbe
{
    /// <summary>Gets the playing time of a music file.</summary>
    /// <param name="path">The file.</param>
    /// <returns>The length of the music.</returns>
    /// <exception cref="AudioException">The file cannot be read as audio.</exception>
    TimeSpan GetDuration(string path);
}

/// <summary>Measures how loud music files are (EBU R128).</summary>
public interface ILoudnessMeter
{
    /// <summary>Measures a file. Slow (it decodes the whole file): call it off the UI thread.</summary>
    /// <param name="path">The file.</param>
    /// <returns>The measurement, or <see langword="null"/> when the file is silent or cannot be read.</returns>
    Domain.Music.Loudness? Measure(string path);
}

/// <summary>Lists the sound outputs of this computer.</summary>
public interface IAudioDevices
{
    /// <summary>Gets the names of the playback devices, in the order used by <see cref="IAudioOutputFactory"/>.</summary>
    /// <returns>The device names; empty when none can be found.</returns>
    IReadOnlyList<string> GetPlaybackDevices();

    /// <summary>Gets which device the system plays to by default.</summary>
    /// <returns>Its position in <see cref="GetPlaybackDevices"/>, or <see langword="null"/> if unknown.</returns>
    int? GetDefaultPlaybackDevice();
}

/// <summary>Opens sound outputs.</summary>
public interface IAudioOutputFactory
{
    /// <summary>Opens a sound output.</summary>
    /// <param name="deviceIndex">
    /// The device's position in <see cref="IAudioDevices.GetPlaybackDevices"/>, or
    /// <see langword="null"/> for the system default.
    /// </param>
    /// <returns>The opened output.</returns>
    /// <exception cref="AudioException">The device cannot be opened.</exception>
    IAudioOutput Open(int? deviceIndex);
}

/// <summary>An open sound output (one device). Dispose to release it.</summary>
public interface IAudioOutput : IDisposable
{
    /// <summary>
    /// Gets whether the device still plays. It turns <see langword="false"/>
    /// when the device stops by itself, for example when a USB sound card is
    /// unplugged; the output must then be disposed and opened again.
    /// </summary>
    bool IsAvailable { get; }

    /// <summary>Sets the equaliser on everything this output plays.</summary>
    /// <param name="equalizer">The bands, already clamped.</param>
    void SetEqualizer(Equalizer equalizer);

    /// <summary>Sets the master volume: 1 is unchanged, 0 silent, at most 2.</summary>
    /// <param name="volume">The volume factor.</param>
    void SetMasterVolume(float volume);

    /// <summary>Reads the output's levels since the last read, after equaliser and volume.</summary>
    /// <returns>The levels.</returns>
    AudioLevels ReadLevels();

    /// <summary>Prepares a music file for playback; it starts stopped at the beginning.</summary>
    /// <param name="path">The file, normally from the media store.</param>
    /// <returns>The prepared clip.</returns>
    /// <exception cref="AudioException">The file cannot be read as audio.</exception>
    IAudioClip Load(string path);
}

/// <summary>One music file ready to play on an output. Dispose to release it.</summary>
public interface IAudioClip : IDisposable
{
    /// <summary>Gets the total length of the file.</summary>
    TimeSpan Length { get; }

    /// <summary>Gets the current play position from the start of the file.</summary>
    TimeSpan Position { get; }

    /// <summary>Gets whether sound is playing right now.</summary>
    bool IsPlaying { get; }

    /// <summary>Gets whether playback has reached the end of the file.</summary>
    bool HasEnded { get; }

    /// <summary>Starts or resumes playback from the current position.</summary>
    void Play();

    /// <summary>Stops playback and keeps the position, so <see cref="Play"/> resumes.</summary>
    void Pause();

    /// <summary>Moves the play position.</summary>
    /// <param name="position">The new position from the start of the file.</param>
    void Seek(TimeSpan position);

    /// <summary>Sets the volume immediately; 1 is unchanged, 0 is silent.</summary>
    /// <param name="volume">The volume factor.</param>
    void SetVolume(float volume);

    /// <summary>
    /// Changes the fade level gradually from where it is, for example to fade
    /// out. The fade level (1 to start with) multiplies the volume, so fades
    /// work from 0 to 1 whatever the volume set for loudness.
    /// </summary>
    /// <param name="volume">The fade level to end at; 0 is silent, 1 the full volume.</param>
    /// <param name="duration">How long the fade takes.</param>
    void FadeTo(float volume, TimeSpan duration);

    /// <summary>Changes the fade level gradually from <paramref name="from"/>, for example 0 to fade in.</summary>
    /// <param name="from">The fade level to start at, at once.</param>
    /// <param name="volume">The fade level to end at.</param>
    /// <param name="duration">How long the fade takes.</param>
    void FadeFrom(float from, float volume, TimeSpan duration);
}

/// <summary>Thrown when an audio operation fails, for example an unreadable file or missing device.</summary>
public sealed class AudioException : Exception
{
    /// <summary>Creates the exception with a default message.</summary>
    public AudioException()
        : base("An audio operation failed.")
    {
    }

    /// <summary>Creates the exception with a message.</summary>
    /// <param name="message">What failed.</param>
    public AudioException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception with a message and cause.</summary>
    /// <param name="message">What failed.</param>
    /// <param name="innerException">The cause.</param>
    public AudioException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
