using Winnow.Core.Llm;
using Winnow.Core.Taste;

namespace Winnow.TestSupport;

/// <summary>
/// Scripted <see cref="ILlmClient"/>: each call dequeues the next step. Records every request so tests
/// can assert on prompts, tasks and call counts. The network is never used.
/// </summary>
public sealed class FakeLlmClient : ILlmClient
{
    private readonly Queue<Func<LlmRequest, object>> _script = new();
    private readonly Queue<Func<LlmRequest, object>> _verdicts = new();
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

    /// <summary>
    /// Scripts the next answer of the verdict step. It has a script of its own, so that a test about gists needs no word about verdicts:
    /// without one, the answer is a plain "watch".
    /// </summary>
    public FakeLlmClient ReturnsVerdict(string verdict, string reason = "Because it is good.", bool closeCall = false, params string[] jumpTo)
    {
        lock (_gate)
        {
            _verdicts.Enqueue(_ => Verdict(verdict, reason, closeCall, jumpTo));
        }

        return this;
    }

    /// <summary>The next call of the verdict step waits for <paramref name="gate"/> before it answers.</summary>
    public FakeLlmClient ReturnsVerdictAfter(ManualResetEventSlim gate, string verdict, string reason)
    {
        lock (_gate)
        {
            _verdicts.Enqueue(_ =>
            {
                gate.Wait(TimeSpan.FromSeconds(30));
                return Verdict(verdict, reason, false, []);
            });
        }

        return this;
    }

    public FakeLlmClient FailsVerdict(LlmErrorKind kind, int times = 1, string message = "scripted failure")
    {
        lock (_gate)
        {
            for (var i = 0; i < times; i++)
            {
                _verdicts.Enqueue(_ => new Step(null, new LlmError(kind, message), null, null, null));
            }
        }

        return this;
    }

    private static Step Verdict(string verdict, string reason, bool closeCall, IReadOnlyList<string> jumpTo) =>
        new(new VerdictOutput(reason, verdict, jumpTo, closeCall), null, 100, 50, null);

    public Task<LlmResult<T>> CompleteStructuredAsync<T>(LlmRequest request, CancellationToken cancellationToken)
        where T : class
    {
        Func<LlmRequest, object> next;
        lock (_gate)
        {
            _requests.Add(request);
            if (request.Task == VerdictMaker.TaskName)
            {
                next = _verdicts.TryDequeue(out var scripted) ? scripted : _ => Verdict("watch", "Because it is good.", false, []);
            }
            else if (!_script.TryDequeue(out next!))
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
