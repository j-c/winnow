using System.ClientModel;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using OpenAI;
using Winnow.Core.Abstractions;
using Winnow.Core.Llm;
using Winnow.Infrastructure.Configuration;

namespace Winnow.Infrastructure.Llm;

/// <summary>OpenAI, LiteLLM, OpenRouter, Ollama, vLLM and other gateways that speak the OpenAI chat API.</summary>
public sealed class OpenAiCompatibleLlmClient : StructuredLlmClient, ILlmClient
{
    private readonly IChatClient _chat;
    private readonly LlmProviderOptions _provider;
    private readonly LlmTaskOptions _task;
    private readonly string _providerName;

    public OpenAiCompatibleLlmClient(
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
        _provider = provider;
        _task = task;
        var client = new OpenAIClient(
            new ApiKeyCredential(string.IsNullOrEmpty(provider.ApiKey) ? "not-needed" : provider.ApiKey),
            new OpenAIClientOptions
            {
                Endpoint = new Uri(provider.BaseUrl!),
                Transport = new System.ClientModel.Primitives.HttpClientPipelineTransport(http),
                RetryPolicy = new System.ClientModel.Primitives.ClientRetryPolicy(maxRetries: 0),
            });
        _chat = client.GetChatClient(task.Model).AsIChatClient();
    }

    protected override IChatClient ChatClient => _chat;

    public Task<LlmResult<T>> CompleteStructuredAsync<T>(LlmRequest request, CancellationToken cancellationToken)
        where T : class => CompleteAsync<T>(request, _providerName, _task, cancellationToken);
}
