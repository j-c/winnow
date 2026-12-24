namespace Winnow.Core.Llm;

/// <summary>
/// The single way Winnow calls an LLM (Principle III). Callers name a <see cref="Task"/>; the
/// provider, model and limits come from configuration, never from feature code.
/// </summary>
public interface ILlmClient
{
    Task<LlmResult<T>> CompleteStructuredAsync<T>(LlmRequest request, CancellationToken cancellationToken)
        where T : class;
}

/// <param name="Task">Configured task name, e.g. <c>gist</c> or <c>section-summary</c>.</param>
/// <param name="ItemId">The item being processed, for the usage record.</param>
/// <param name="OutputSchemaJson">JSON Schema the output must satisfy.</param>
/// <param name="CheckId">The check of the owner's taste that needs the call, for the usage record.</param>
public sealed record LlmRequest(
    string Task,
    string SystemPrompt,
    string UserContent,
    string OutputSchemaJson,
    string? ItemId = null,
    int? MaxOutputTokens = null,
    string? CheckId = null);

public enum LlmErrorKind
{
    /// <summary>Transport error, 5xx, 429 or timeout: likely temporary.</summary>
    Unavailable,

    /// <summary>The output did not satisfy the schema, even after one repair attempt.</summary>
    InvalidOutput,

    /// <summary>The input did not fit the model's context window.</summary>
    ContextTooLong,

    Cancelled,
}

public sealed record LlmError(LlmErrorKind Kind, string Message);

/// <summary>Always carries a <see cref="LlmCallRecord"/>, including for failures.</summary>
public sealed record LlmResult<T>(T? Value, LlmCallRecord Call, LlmError? Error)
    where T : class
{
    public bool IsSuccess => Error is null && Value is not null;
}
