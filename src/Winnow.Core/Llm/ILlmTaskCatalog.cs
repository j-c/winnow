namespace Winnow.Core.Llm;

/// <summary>How a configured task is wired, as far as feature code needs to know.</summary>
public sealed record LlmTaskInfo(string Provider, string Model, int InputTokenLimit, int MaxOutputTokens);

/// <summary>Read-only view of the configured LLM tasks (FR-015a: limits are per model).</summary>
public interface ILlmTaskCatalog
{
    /// <summary>Resolves a task, falling back as configured (e.g. section-summary to gist).</summary>
    LlmTaskInfo Get(string task);
}
