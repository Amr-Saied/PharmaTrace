using System.Reflection;

namespace PharmaTrace.Architecture.Tests;

/// <summary>Dependencies must point inward: Api -> Application -> Domain.</summary>
public class LayerTests
{
    private const string Domain = "PharmaTrace.Domain";
    private const string Application = "PharmaTrace.Application";
    private const string Infrastructure = "PharmaTrace.Infrastructure";

    [Fact]
    public void Domain_uses_only_dotnet_itself()
    {
        var notAllowed = ReferencesOf(Domain).Where(name => !name.StartsWith("System.", StringComparison.Ordinal));

        Assert.Empty(notAllowed);
    }

    [Fact]
    public void Application_uses_no_outer_layer()
    {
        Assert.Equal([], OurReferencesOf(Application).Except([Domain]));
    }

    [Fact]
    public void Infrastructure_does_not_use_the_api()
    {
        Assert.Equal([], OurReferencesOf(Infrastructure).Except([Domain, Application]));
    }

    private static IEnumerable<string> OurReferencesOf(string assembly) =>
        ReferencesOf(assembly).Where(name => name.StartsWith("PharmaTrace.", StringComparison.Ordinal));

    private static IEnumerable<string> ReferencesOf(string assembly) =>
        Assembly.Load(assembly).GetReferencedAssemblies().Select(reference => reference.Name!);
}
