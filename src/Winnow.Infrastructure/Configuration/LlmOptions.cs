using Microsoft.Extensions.Options;

namespace Winnow.Infrastructure.Configuration;

/// <summary>LLM providers and tasks (contracts/configuration.md, "LLM providers and tasks").</summary>
public sealed class LlmOptions
{
    public const string SectionName = "Llm";

    public Dictionary<string, LlmProviderOptions> Providers { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, LlmTaskOptions> Tasks { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Conservative estimate, used only for sectioning (FR-015a).</summary>
    public double CharsPerToken { get; set; } = 3.0;

    public override string ToString() =>
        $"Providers=[{string.Join(", ", Providers.Select(p => $"{p.Key}: {p.Value}"))}], Tasks=[{string.Join(", ", Tasks.Keys)}], CharsPerToken={CharsPerToken}";
}

public sealed class LlmProviderOptions
{
    public const string OpenAiCompatible = "openai-compatible";
    public const string Anthropic = "anthropic";

    public string? Type { get; set; }

    public string? BaseUrl { get; set; }

    /// <summary>Secret.</summary>
    public string? ApiKey { get; set; }

    public int TimeoutSeconds { get; set; } = 120;

    public override string ToString() =>
        $"Type={Type}, BaseUrl={BaseUrl}, ApiKey={(string.IsNullOrEmpty(ApiKey) ? "(none)" : "***")}, TimeoutSeconds={TimeoutSeconds}";
}

public sealed class LlmTaskOptions
{
    public string? Provider { get; set; }

    public string? Model { get; set; }

    public int InputTokenLimit { get; set; }

    /// <summary>A gist with what watching adds needs up to about 2,000 (003 research R5).</summary>
    public int MaxOutputTokens { get; set; } = 4000;

    /// <summary><c>native</c> (default) or <c>prompt</c>.</summary>
    public string StructuredOutput { get; set; } = "native";
}

internal sealed class LlmOptionsValidator : IValidateOptions<LlmOptions>
{
    public ValidateOptionsResult Validate(string? name, LlmOptions options)
    {
        List<string> errors = [];
        foreach (var (key, provider) in options.Providers)
        {
            var prefix = $"Llm:Providers:{key}";
            if (provider.Type is not (LlmProviderOptions.OpenAiCompatible or LlmProviderOptions.Anthropic))
            {
                errors.Add($"{prefix}:Type must be 'openai-compatible' or 'anthropic'.");
            }

            if (provider.Type == LlmProviderOptions.OpenAiCompatible
                && !Uri.TryCreate(provider.BaseUrl, UriKind.Absolute, out _))
            {
                errors.Add($"{prefix}:BaseUrl is required for 'openai-compatible' and must be an absolute URL.");
            }

            if (provider.TimeoutSeconds < 1)
            {
                errors.Add($"{prefix}:TimeoutSeconds must be at least 1.");
            }
        }

        if (!options.Tasks.ContainsKey("gist"))
        {
            errors.Add("Llm:Tasks:gist is required (Provider, Model, InputTokenLimit).");
        }

        foreach (var (key, task) in options.Tasks)
        {
            var prefix = $"Llm:Tasks:{key}";
            if (string.IsNullOrWhiteSpace(task.Provider) || !options.Providers.ContainsKey(task.Provider))
            {
                errors.Add($"{prefix}:Provider must name a provider under Llm:Providers.");
            }

            if (string.IsNullOrWhiteSpace(task.Model))
            {
                errors.Add($"{prefix}:Model is required.");
            }

            if (task.InputTokenLimit < 1)
            {
                errors.Add($"{prefix}:InputTokenLimit is required and must be positive.");
            }

            if (task.MaxOutputTokens < 1)
            {
                errors.Add($"{prefix}:MaxOutputTokens must be positive.");
            }

            if (task.StructuredOutput is not ("native" or "prompt"))
            {
                errors.Add($"{prefix}:StructuredOutput must be 'native' or 'prompt'.");
            }
        }

        if (options.CharsPerToken <= 0)
        {
            errors.Add("Llm:CharsPerToken must be positive.");
        }

        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }
}
