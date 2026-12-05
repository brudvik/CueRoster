using System.Reflection;

namespace CueRoster.Infrastructure;

/// <summary>
/// Gives a stable handle to the <c>CueRoster.Infrastructure</c> assembly, which implements persistence and file handling for the ports defined in Application.
/// </summary>
/// <remarks>
/// Used by architecture tests (layer rules) and by dependency injection when
/// scanning for implementations, so neither has to name an arbitrary type.
/// </remarks>
public static class InfrastructureAssembly
{
    /// <summary>Gets the <c>CueRoster.Infrastructure</c> assembly.</summary>
    public static Assembly Assembly => typeof(InfrastructureAssembly).Assembly;
}
