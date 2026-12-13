using Winnow.Core.Llm;

namespace Winnow.TestSupport;

/// <summary>
/// Scripted <see cref="ILlmClient"/>: each call dequeues the next step. Records every request so tests
/// can assert on prompts, tasks and call counts. The network is never used.
/// </summary>
public sealed class FakeLlmClient : ILlmClient
{
    private readonly Queue<Func<LlmRequest, object>> _script = new();
    private readonly List<LlmRequest> _requests = [];
    private readonly Lock _gate = new();

    public IReadOnlyList<LlmRequest> Requests
    {
        get
        {
            lock (_gate)
            {
                return [.. _requests];
            }
        }
    }

    /// <summary>Provider and model written on the usage records of fake calls.</summary>
    public string Provider { get; set; } = "fake";

    public string Model { get; set; } = "fake-model";

    public TimeProvider Time { get; set; } = TimeProvider.System;

    /// <summary>Returns <paramref name="value"/> for the next call.</summary>
    public FakeLlmClient Returns<T>(T value, int inputTokens = 100, int outputTokens = 50, decimal? reportedCost = null)
        where T : class
    {
        Enqueue(_ => new Step(value, null, inputTokens, outputTokens, reportedCost));
        return this;
    }

    /// <summary>Computes the next response from the request.</summary>
    public FakeLlmClient Returns<T>(Func<LlmRequest, T> respond)
        where T : class
    {
        Enqueue(r => new Step(respond(r), null, 100, 50, null));
        return this;
    }

    public FakeLlmClient Fails(LlmErrorKind kind, string message = "scripted failure")
    {
        Enqueue(_ => new Step(null, new LlmError(kind, message), null, null, null));
        return this;
    }

    public Task<LlmResult<T>> CompleteStructuredAsync<T>(LlmRequest request, CancellationToken cancellationToken)
        where T : class
    {
        Func<LlmRequest, object> next;
        lock (_gate)
        {
            _requests.Add(request);
            if (!_script.TryDequeue(out next!))
            {
                throw new InvalidOperationException($"FakeLlmClient has no scripted response left for call #{_requests.Count} (task '{request.Task}').");
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        var step = (Step)next(request);
        var call = new LlmCallRecord
        {
            Id = Guid.NewGuid().ToString("N"),
            ItemId = request.ItemId,
            Task = request.Task,
            Provider = Provider,
            Model = Model,
            InputTokens = step.InputTokens,
            OutputTokens = step.OutputTokens,
            TotalTokens = step.InputTokens + step.OutputTokens,
            LatencyMs = 1,
            Outcome = step.Error is null ? LlmCallOutcome.Success
                : step.Error.Kind == LlmErrorKind.InvalidOutput ? LlmCallOutcome.InvalidOutput : LlmCallOutcome.Error,
            ErrorCode = step.Error?.Kind.ToString(),
            ReportedCost = step.Cost,
            ReportedCostCurrency = step.Cost is null ? null : "USD",
            CreatedAt = Time.GetUtcNow(),
        };
        return Task.FromResult(new LlmResult<T>(step.Value as T, call, step.Error));
    }

    private void Enqueue(Func<LlmRequest, object> step)
    {
        lock (_gate)
        {
            _script.Enqueue(step);
        }
    }

    private sealed record Step(object? Value, LlmError? Error, int? InputTokens, int? OutputTokens, decimal? Cost);
}
