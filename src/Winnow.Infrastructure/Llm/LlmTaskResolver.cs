using Microsoft.Extensions.Options;
using Winnow.Core.Gists;
using Winnow.Core.Llm;
using Winnow.Core.Tags;
using Winnow.Core.Taste;
using Winnow.Infrastructure.Configuration;

namespace Winnow.Infrastructure.Llm;

/// <summary>Resolves a task name to its configured provider, model and limits (FR-015a, contracts/configuration.md).</summary>
public sealed class LlmTaskResolver(IOptions<LlmOptions> options) : ILlmTaskCatalog
{
    private const string Gist = "gist";

    /// <summary>Tasks that use the settings of <c>gist</c> when they have none of their own.</summary>
    private static readonly string[] Optional = ["section-summary", VerdictMaker.TaskName, AdditionsWriter.TaskName, TagMaker.TaskName];

    /// <summary>The configured task, or <c>gist</c> for an optional one that is not set.</summary>
    public LlmTaskInfo Get(string task)
    {
        var (_, configured) = Resolve(task);
        return new LlmTaskInfo(configured.Provider!, configured.Model!, configured.InputTokenLimit, configured.MaxOutputTokens);
    }

    internal (LlmProviderOptions Provider, LlmTaskOptions Task) Resolve(string task)
    {
        var llm = options.Value;
        if (!llm.Tasks.TryGetValue(task, out var configured))
        {
            if (!Optional.Contains(task) || !llm.Tasks.TryGetValue(Gist, out configured))
            {
                throw new ArgumentException($"LLM task '{task}' is not configured.", nameof(task));
            }
        }

        return (llm.Providers[configured.Provider!], configured);
    }
}
