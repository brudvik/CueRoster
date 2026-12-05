using System.Reflection;

namespace CueRoster.Audio;

/// <summary>
/// Gives a stable handle to the <c>CueRoster.Audio</c> assembly, which implements audio playback for the ports defined in Application.
/// </summary>
/// <remarks>
/// Used by architecture tests (layer rules) and by dependency injection when
/// scanning for implementations, so neither has to name an arbitrary type.
/// </remarks>
public static class AudioAssembly
{
    /// <summary>Gets the <c>CueRoster.Audio</c> assembly.</summary>
    public static Assembly Assembly => typeof(AudioAssembly).Assembly;
}
