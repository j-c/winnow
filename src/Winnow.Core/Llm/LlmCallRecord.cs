namespace Winnow.Core.Llm;

public enum LlmCallOutcome
{
    Success,
    Error,
    InvalidOutput,
}

/// <summary>
/// One call to an LLM provider (FR-018). Persisted and logged; never holds prompt or response content.
/// <see cref="ReportedCost"/> is only ever what the provider or proxy reported, never computed.
/// </summary>
public sealed record LlmCallRecord
{
    public required string Id { get; init; }

    /// <summary>The item this call served; cleared when the item is deleted so usage history is kept.</summary>
    public string? ItemId { get; init; }

    /// <summary>The check of the owner's taste this call was part of, if any; cleared when the check is deleted.</summary>
    public string? CheckId { get; init; }

    public required string Task { get; init; }

    public required string Provider { get; init; }

    public required string Model { get; init; }

    public int? InputTokens { get; init; }

    public int? OutputTokens { get; init; }

    public int? TotalTokens { get; init; }

    public required int LatencyMs { get; init; }

    public required LlmCallOutcome Outcome { get; init; }

    public string? ErrorCode { get; init; }

    public decimal? ReportedCost { get; init; }

    public string? ReportedCostCurrency { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }
}
