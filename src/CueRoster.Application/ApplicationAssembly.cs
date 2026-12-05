using System.Reflection;

namespace CueRoster.Application;

/// <summary>
/// Gives a stable handle to the <c>CueRoster.Application</c> assembly, the use-case layer: commands, queries and the ports implemented by outer layers. It may only reference Domain.
/// </summary>
/// <remarks>
/// Used by architecture tests (layer rules) and by dependency injection when
/// scanning for implementations, so neither has to name an arbitrary type.
/// </remarks>
public static class ApplicationAssembly
{
    /// <summary>Gets the <c>CueRoster.Application</c> assembly.</summary>
    public static Assembly Assembly => typeof(ApplicationAssembly).Assembly;
}
