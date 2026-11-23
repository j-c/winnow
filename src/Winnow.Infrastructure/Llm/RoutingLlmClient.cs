using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Winnow.Core.Abstractions;
using Winnow.Core.Llm;
using Winnow.Infrastructure.Configuration;

namespace Winnow.Infrastructure.Llm;

/// <summary>
/// The app's single <see cref="ILlmClient"/>: looks up the task in configuration and hands the call to the adapter for that
/// task's provider type. Callers never name a provider or model (Principle III).
/// </summary>
public sealed class RoutingLlmClient(
    LlmTaskResolver resolver,
    ILlmCallRecorder recorder,
    IIdGenerator ids,
    TimeProvider time,
    ILoggerFactory loggers) : ILlmClient, IDisposable
{
    private readonly ConcurrentDictionary<string, ILlmClient> _adapters = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, HttpClient> _http = new(StringComparer.OrdinalIgnoreCase);

    public Task<LlmResult<T>> CompleteStructuredAsync<T>(LlmRequest request, CancellationToken cancellationToken)
        where T : class
    {
        var adapter = _adapters.GetOrAdd(request.Task, Create);
        return adapter.CompleteStructuredAsync<T>(request, cancellationToken);
    }

    public void Dispose()
    {
        foreach (var http in _http.Values)
        {
            http.Dispose();
        }
    }

    private ILlmClient Create(string task)
    {
        var (provider, configured) = resolver.Resolve(task);
        var name = configured.Provider!;
        var http = _http.GetOrAdd(name, _ => new HttpClient(new ReportedCostCapturingHandler { InnerHandler = new SocketsHttpHandler() })
        {
            Timeout = TimeSpan.FromSeconds(provider.TimeoutSeconds),
        });
        var logger = loggers.CreateLogger($"Winnow.Llm.{name}");
        return provider.Type switch
        {
            LlmProviderOptions.OpenAiCompatible => new OpenAiCompatibleLlmClient(name, provider, configured, http, recorder, ids, time, logger),
            LlmProviderOptions.Anthropic => new AnthropicLlmClient(name, provider, configured, http, recorder, ids, time, logger),
            _ => throw new InvalidOperationException($"LLM provider '{name}' has unsupported type '{provider.Type}'."),
        };
    }
}

public static class LlmServiceCollectionExtensions
{
    /// <summary>Registers the task catalog and the routing <see cref="ILlmClient"/>.</summary>
    public static IServiceCollection AddWinnowLlm(this IServiceCollection services)
    {
        services.AddSingleton<LlmTaskResolver>();
        services.AddSingleton<ILlmTaskCatalog>(sp => sp.GetRequiredService<LlmTaskResolver>());
        services.AddSingleton<ILlmClient, RoutingLlmClient>();
        return services;
    }
}
