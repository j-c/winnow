using System.Globalization;
using System.Text.Json;

namespace Winnow.Infrastructure.Llm;

/// <summary>The cost a provider or proxy reported for one call. Never computed by Winnow.</summary>
public sealed class ReportedCostHolder
{
    public decimal? Cost { get; internal set; }

    public string? Currency { get; internal set; }
}

/// <summary>
/// Carries a call's provider-reported cost from the HTTP layer (which sees the raw body and headers) back to the
/// code that made the call. The holder is shared by reference, so values written in the nested async flow are seen.
/// </summary>
public static class ReportedCostCapture
{
    private static readonly AsyncLocal<ReportedCostHolder?> Current = new();

    public static Scope Begin()
    {
        var holder = new ReportedCostHolder();
        Current.Value = holder;
        return new Scope(holder);
    }

    internal static void Report(decimal cost, string currency)
    {
        if (Current.Value is { } holder)
        {
            holder.Cost = cost;
            holder.Currency = currency;
        }
    }

    public readonly struct Scope(ReportedCostHolder holder) : IDisposable
    {
        public ReportedCostHolder Holder => holder;

        public void Dispose() => Current.Value = null;
    }

    /// <summary>OpenRouter puts <c>usage.cost</c> in the body; LiteLLM sends <c>x-litellm-response-cost</c> as a header.</summary>
    internal static void ReadFrom(string? body, string? headerValue)
    {
        if (TryReadBodyCost(body, out var bodyCost))
        {
            Report(bodyCost, "USD");
        }
        else if (decimal.TryParse(headerValue, NumberStyles.Float, CultureInfo.InvariantCulture, out var headerCost) && headerCost >= 0)
        {
            Report(headerCost, "USD");
        }
    }

    private static bool TryReadBodyCost(string? body, out decimal cost)
    {
        cost = 0;
        if (string.IsNullOrEmpty(body))
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("usage", out var usage)
                && usage.ValueKind == JsonValueKind.Object
                && usage.TryGetProperty("cost", out var value)
                && value.ValueKind == JsonValueKind.Number
                && value.TryGetDecimal(out cost)
                && cost >= 0;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
