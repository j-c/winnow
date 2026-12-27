using Winnow.Core.Abstractions;
using Winnow.Core.Llm;
using Winnow.Core.Tags;
using Winnow.Core.Taste;

namespace Winnow.TestSupport;

/// <summary>
/// Scripted <see cref="ILlmClient"/>: each call dequeues the next step. Records every request so tests
/// can assert on prompts, tasks and call counts. The network is never used.
/// </summary>
public sealed class FakeLlmClient : ILlmClient
{
    private readonly Queue<Func<LlmRequest, object>> _script = new();
    private readonly Queue<Func<LlmRequest, CancellationToken, object>> _verdicts = new();
    private readonly Queue<Func<LlmRequest, CancellationToken, object>> _tags = new();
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
            _verdicts.Enqueue((_, _) => Verdict(verdict, reason, closeCall, jumpTo));
        }

        return this;
    }

    /// <summary>The next call of the verdict step waits for <paramref name="gate"/> before it answers.</summary>
    public FakeLlmClient ReturnsVerdictAfter(ManualResetEventSlim gate, string verdict, string reason)
    {
        lock (_gate)
        {
            _verdicts.Enqueue((_, ct) =>
            {
                gate.Wait(TimeSpan.FromSeconds(30), ct);
                return Verdict(verdict, reason, false, []);
            });
        }

        return this;
    }

    /// <summary>Answers every call of the verdict step that has no scripted answer; null means a plain "watch" again.</summary>
    public Func<LlmRequest, VerdictOutput>? JudgesBy { get; set; }

    /// <summary>Scripts the next answer of the tag step, which has a script of its own as well: without one, a gist gets no tags.</summary>
    public FakeLlmClient ReturnsTags(params string[] tags) => EnqueueTags((_, _) => new Step(new TagsOutput(tags), null, 100, 50, null));

    /// <summary>
    /// The next call of the tag step waits for <paramref name="gate"/> before it answers. It waits on another thread: the clock of a test runs
    /// what comes after a delay on the test's own, which must not be held up.
    /// </summary>
    public FakeLlmClient ReturnsTagsAfter(ManualResetEventSlim gate, params string[] tags) => EnqueueTags((_, ct) => Task.Run(
        () =>
        {
            gate.Wait(TimeSpan.FromSeconds(30), ct);
            return new Step(new TagsOutput(tags), null, 100, 50, null);
        },
        ct));

    /// <summary>Runs the next call of the tag step as it likes: it can wait, change something meanwhile, or throw.</summary>
    public FakeLlmClient ComputesTags(Func<LlmRequest, CancellationToken, IReadOnlyList<string>> answer) =>
        EnqueueTags((r, ct) => new Step(new TagsOutput(answer(r, ct)), null, 100, 50, null));

    public FakeLlmClient FailsTags(LlmErrorKind kind, int times = 1, string message = "scripted failure")
    {
        for (var i = 0; i < times; i++)
        {
            EnqueueTags((_, _) => new Step(null, new LlmError(kind, message), null, null, null));
        }

        return this;
    }

    /// <summary>Answers every call of the tag step that has no scripted answer; null means no tags again.</summary>
    public Func<LlmRequest, IReadOnlyList<string>>? TagsBy { get; set; }

    /// <summary>Runs before every answer, with the signal that a provider gets when the call is not wanted any more.</summary>
    public Func<LlmRequest, CancellationToken, Task>? Before { get; set; }

    /// <summary>Set to have calls stored like those of a real client.</summary>
    public ILlmCallRecorder? Recorder { get; set; }

    public FakeLlmClient FailsVerdict(LlmErrorKind kind, int times = 1, string message = "scripted failure")
    {
        lock (_gate)
        {
            for (var i = 0; i < times; i++)
            {
                _verdicts.Enqueue((_, _) => new Step(null, new LlmError(kind, message), null, null, null));
            }
        }

        return this;
    }

    private static Step Verdict(string verdict, string reason, bool closeCall, IReadOnlyList<string> jumpTo) =>
        new(new VerdictOutput(reason, verdict, jumpTo, closeCall), null, 100, 50, null);

    public async Task<LlmResult<T>> CompleteStructuredAsync<T>(LlmRequest request, CancellationToken cancellationToken)
        where T : class
    {
        Func<LlmRequest, CancellationToken, object> next;
        lock (_gate)
        {
            _requests.Add(request);
            if (request.Task == VerdictMaker.TaskName)
            {
                next = _verdicts.TryDequeue(out var scripted) ? scripted
                    : JudgesBy is { } judge ? (r, _) => new Step(judge(r), null, 100, 50, null)
                    : (_, _) => Verdict("watch", "Because it is good.", false, []);
            }
            else if (request.Task == TagMaker.TaskName)
            {
                next = _tags.TryDequeue(out var scripted) ? scripted : (r, _) => new Step(new TagsOutput(TagsBy?.Invoke(r) ?? []), null, 100, 50, null);
            }
            else if (_script.TryDequeue(out var step))
            {
                next = (r, _) => step(r);
            }
            else
            {
                throw new InvalidOperationException($"FakeLlmClient has no scripted response left for call #{_requests.Count} (task '{request.Task}').");
            }
        }

        if (Before is { } before)
        {
            await before(request, cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
        var answered = next(request, cancellationToken);
        var answer = answered is Task<Step> later ? await later : (Step)answered;
        var call = new LlmCallRecord
        {
            Id = Guid.NewGuid().ToString("N")[..26],
            ItemId = request.ItemId,
            CheckId = request.CheckId,
            Task = request.Task,
            Provider = Provider,
            Model = Model,
            InputTokens = answer.InputTokens,
            OutputTokens = answer.OutputTokens,
            TotalTokens = answer.InputTokens + answer.OutputTokens,
            LatencyMs = 1,
            Outcome = answer.Error is null ? LlmCallOutcome.Success
                : answer.Error.Kind == LlmErrorKind.InvalidOutput ? LlmCallOutcome.InvalidOutput : LlmCallOutcome.Error,
            ErrorCode = answer.Error?.Kind.ToString(),
            ReportedCost = answer.Cost,
            ReportedCostCurrency = answer.Cost is null ? null : "USD",
            CreatedAt = Time.GetUtcNow(),
        };
        if (Recorder is not null)
        {
            await Recorder.RecordAsync(call, CancellationToken.None);
        }

        return new LlmResult<T>(answer.Value as T, call, answer.Error);
    }

    private FakeLlmClient EnqueueTags(Func<LlmRequest, CancellationToken, object> step)
    {
        lock (_gate)
        {
            _tags.Enqueue(step);
        }

        return this;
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
