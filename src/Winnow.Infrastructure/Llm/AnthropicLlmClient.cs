using Anthropic;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Winnow.Core.Abstractions;
using Winnow.Core.Llm;
using Winnow.Infrastructure.Configuration;

namespace Winnow.Infrastructure.Llm;

/// <summary>The Anthropic Messages API, through the official SDK.</summary>
public sealed class AnthropicLlmClient : StructuredLlmClient, ILlmClient
{
    private readonly IChatClient _chat;
    private readonly LlmTaskOptions _task;
    private readonly string _providerName;

    public AnthropicLlmClient(
        string providerName,
        LlmProviderOptions provider,
        LlmTaskOptions task,
        HttpClient http,
        ILlmCallRecorder recorder,
        IIdGenerator ids,
        TimeProvider time,
        ILogger logger)
        : base(recorder, ids, time, logger)
    {
        _providerName = providerName;
        _task = task;
        IAnthropicClient client = new AnthropicClient
        {
            ApiKey = provider.ApiKey ?? string.Empty,
            HttpClient = http,
            MaxRetries = 0,
        };
        if (!string.IsNullOrWhiteSpace(provider.BaseUrl))
        {
            client = client.WithOptions(o => o with { BaseUrl = provider.BaseUrl });
        }

        _chat = client.AsIChatClient(task.Model);
    }

    protected override IChatClient ChatClient => _chat;

    public Task<LlmResult<T>> CompleteStructuredAsync<T>(LlmRequest request, CancellationToken cancellationToken)
        where T : class => CompleteAsync<T>(request, _providerName, _task, cancellationToken);
}
