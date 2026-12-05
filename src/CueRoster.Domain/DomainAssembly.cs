using System.Reflection;

namespace CueRoster.Domain;

/// <summary>
/// Gives a stable handle to the <c>CueRoster.Domain</c> assembly, the innermost layer: the domain model and its rules. It must not reference any other CueRoster project.
/// </summary>
/// <remarks>
/// Used by architecture tests (layer rules) and by dependency injection when
/// scanning for implementations, so neither has to name an arbitrary type.
/// </remarks>
public static class DomainAssembly
{
    /// <summary>Gets the <c>CueRoster.Domain</c> assembly.</summary>
    public static Assembly Assembly => typeof(DomainAssembly).Assembly;
}
