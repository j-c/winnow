using System.Reflection;
using Xunit.Sdk;
using Xunit.v3;

namespace Winnow.E2E.Tests;

/// <summary>
/// The browser engines that the tests of the interface run in: those of Chrome, Firefox and Safari. <c>WINNOW_BROWSERS</c> chooses fewer,
/// for example <c>chromium,webkit</c>.
/// </summary>
public static class Browsers
{
    public const string Chromium = "chromium";
    public const string Firefox = "firefox";
    public const string WebKit = "webkit";

    private static readonly string[] Known = [Chromium, Firefox, WebKit];

    public static IReadOnlyList<string> Chosen { get; } = Choose(Environment.GetEnvironmentVariable("WINNOW_BROWSERS"));

    public static IReadOnlyList<string> Choose(string? setting)
    {
        if (string.IsNullOrWhiteSpace(setting))
        {
            return Known;
        }

        var names = setting.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var unknown = names.Except(Known, StringComparer.Ordinal).ToList();
        return unknown.Count == 0
            ? names
            : throw new InvalidOperationException($"WINNOW_BROWSERS names {string.Join(", ", unknown)}. Known are {string.Join(", ", Known)}.");
    }
}

/// <summary>
/// Runs a theory once in each chosen engine. The engine's name is the first argument, <paramref name="data"/> are the others.
/// Several of these on one test give several rows for each engine.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public sealed class EveryEngineAttribute(params object?[] data) : DataAttribute
{
    /// <summary>Set to run in one engine only, for what the others cannot do.</summary>
    public string? Only { get; set; }

    public override ValueTask<IReadOnlyCollection<ITheoryDataRow>> GetData(MethodInfo testMethod, DisposalTracker disposalTracker) =>
        ValueTask.FromResult(RowsFor(Browsers.Chosen));

    /// <summary>A theory without any row counts as failed, so where the only engine was not chosen, one row says why it does not run.</summary>
    public IReadOnlyCollection<ITheoryDataRow> RowsFor(IReadOnlyList<string> chosen) =>
        Only is null || chosen.Contains(Only)
            ? [.. chosen.Where(e => Only is null || e == Only).Select(Row)]
            : [new TheoryDataRow([Only, .. data]) { Skip = $"Runs only in {Only}, which was not chosen." }];

    private ITheoryDataRow Row(string engine) => ConvertDataRow((object?[])[engine, .. data]);

    public override bool SupportsDiscoveryEnumeration() => true;
}
