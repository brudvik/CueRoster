using CueRoster.Domain;

namespace CueRoster.Domain.Tests;

/// <summary>
/// Placeholder until the domain model arrives: proves the test project is wired
/// to the Domain assembly. Replace with real domain tests in the next step.
/// </summary>
public sealed class DomainAssemblyTests
{
    [Fact]
    public void Domain_assembly_is_named_as_expected()
    {
        Assert.Equal("CueRoster.Domain", DomainAssembly.Assembly.GetName().Name);
    }
}
