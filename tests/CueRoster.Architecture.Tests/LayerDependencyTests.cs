using System.Reflection;
using CueRoster.Application;
using CueRoster.Audio;
using CueRoster.Domain;
using CueRoster.Infrastructure;

namespace CueRoster.Architecture.Tests;

/// <summary>
/// Enforces the layer rules: dependencies only point inwards.
/// Domain knows nothing; Application knows only Domain; Infrastructure and
/// Audio know Application and Domain, but not each other.
/// </summary>
public sealed class LayerDependencyTests
{
    public static TheoryData<string, string> ForbiddenReferences => new()
    {
        { "CueRoster.Domain", "CueRoster.Application" },
        { "CueRoster.Domain", "CueRoster.Infrastructure" },
        { "CueRoster.Domain", "CueRoster.Audio" },
        { "CueRoster.Domain", "CueRoster" },
        { "CueRoster.Application", "CueRoster.Infrastructure" },
        { "CueRoster.Application", "CueRoster.Audio" },
        { "CueRoster.Application", "CueRoster" },
        { "CueRoster.Infrastructure", "CueRoster.Audio" },
        { "CueRoster.Audio", "CueRoster.Infrastructure" },
    };

    private static readonly Dictionary<string, Assembly> Layers = new()
    {
        ["CueRoster.Domain"] = DomainAssembly.Assembly,
        ["CueRoster.Application"] = ApplicationAssembly.Assembly,
        ["CueRoster.Infrastructure"] = InfrastructureAssembly.Assembly,
        ["CueRoster.Audio"] = AudioAssembly.Assembly,
    };

    [Theory]
    [MemberData(nameof(ForbiddenReferences))]
    public void Layer_does_not_reference_forbidden_layer(string layer, string forbidden)
    {
        var references = Layers[layer].GetReferencedAssemblies().Select(name => name.Name);

        Assert.DoesNotContain(forbidden, references);
    }

    [Fact]
    public void Domain_references_no_other_CueRoster_assembly()
    {
        var cueRosterReferences = DomainAssembly.Assembly.GetReferencedAssemblies()
            .Select(name => name.Name ?? string.Empty)
            .Where(name => name.StartsWith("CueRoster", StringComparison.Ordinal));

        Assert.Empty(cueRosterReferences);
    }
}
