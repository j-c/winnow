using System.Reflection;
using System.Xml.Linq;
using Winnow.TestSupport;

namespace Winnow.Core.Tests;

/// <summary>
/// Principle III: feature code depends only on Winnow-owned ports. Provider SDKs, HTTP, EF Core and
/// ASP.NET stay out of <c>Winnow.Core</c>, and the web host never touches provider SDK types.
/// </summary>
public class ArchitectureTests
{
    private static readonly string[] ForbiddenInCore =
    [
        "Microsoft.EntityFrameworkCore",
        "Microsoft.AspNetCore",
        "Microsoft.Extensions.AI",
        "Microsoft.Extensions.Http",
        "System.Net.Http",
        "Npgsql",
        "Anthropic",
        "OpenAI",
        "Azure.AI",
    ];

    private static readonly string[] ProviderSdks =
    [
        "Microsoft.Extensions.AI",
        "Npgsql",
        "Anthropic",
        "OpenAI",
        "Azure.AI",
    ];

    private static string[] ReferencedAssemblyNames(string assemblyName) =>
        Assembly.Load(assemblyName).GetReferencedAssemblies().Select(a => a.Name!).ToArray();

    [Fact]
    public void Core_assembly_references_no_infrastructure_or_provider_assemblies()
    {
        var offenders = ReferencedAssemblyNames("Winnow.Core")
            .Where(name => ForbiddenInCore.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)))
            .ToArray();

        Assert.Empty(offenders);
    }

    [Fact]
    public void Core_project_file_references_only_logging_abstractions()
    {
        var csproj = XDocument.Load(Path.Combine(RepoPaths.Root, "src", "Winnow.Core", "Winnow.Core.csproj"));

        var packages = csproj.Descendants("PackageReference").Select(e => (string?)e.Attribute("Include")).ToArray();
        var projects = csproj.Descendants("ProjectReference").ToArray();

        Assert.Equal(["Microsoft.Extensions.Logging.Abstractions"], packages);
        Assert.Empty(projects);
    }

    [Fact]
    public void Web_assembly_never_uses_provider_sdk_types_directly()
    {
        var offenders = ReferencedAssemblyNames("Winnow.Web")
            .Where(name => ProviderSdks.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)))
            .ToArray();

        Assert.Empty(offenders);
    }

    [Fact]
    public void Infrastructure_project_references_only_core()
    {
        var csproj = XDocument.Load(Path.Combine(RepoPaths.Root, "src", "Winnow.Infrastructure", "Winnow.Infrastructure.csproj"));

        var projects = csproj.Descendants("ProjectReference").Select(e => (string?)e.Attribute("Include")).ToArray();

        Assert.Equal([@"..\Winnow.Core\Winnow.Core.csproj"], projects);
    }
}
