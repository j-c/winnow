using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Winnow.Core.Llm;

namespace Winnow.Core.Tests.Llm;

/// <summary>A small step that belongs to a gist asks a provider that is briefly away again, and gives up soon.</summary>
public class ProviderRetryTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 27, 12, 0, 0, TimeSpan.Zero));
    private readonly Queue<LlmError?> _answers = new();
    private int _calls;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_temporary_error_is_tried_again_after_two_and_eight_seconds()
    {
        Answers(LlmErrorKind.Unavailable, LlmErrorKind.Unavailable, null);

        var running = RunAsync(Ct);

        Assert.Equal(1, _calls);
        _time.Advance(TimeSpan.FromSeconds(1.9));
        Assert.Equal(1, _calls);
        _time.Advance(TimeSpan.FromSeconds(0.1));
        await UntilWaitingAfterAsync(2);
        _time.Advance(TimeSpan.FromSeconds(7.9));
        Assert.Equal((2, false), (_calls, running.IsCompleted));
        _time.Advance(TimeSpan.FromSeconds(0.1));
        Assert.Null(await running);
        Assert.Equal(3, _calls);
    }

    [Fact]
    public async Task After_the_last_try_the_last_error_is_the_answer()
    {
        var last = new LlmError(LlmErrorKind.Unavailable, "still away");
        _answers.Enqueue(new LlmError(LlmErrorKind.Unavailable, "away"));
        _answers.Enqueue(new LlmError(LlmErrorKind.Unavailable, "away"));
        _answers.Enqueue(last);

        Assert.Same(last, await RunAsync(Ct, TimeSpan.Zero, TimeSpan.Zero));
        Assert.Equal(3, _calls);
    }

    [Theory]
    [InlineData(LlmErrorKind.InvalidOutput)]
    [InlineData(LlmErrorKind.ContextTooLong)]
    public async Task Any_other_error_is_final(LlmErrorKind kind)
    {
        Answers(kind);

        Assert.Equal(kind, (await RunAsync(Ct))!.Kind);
        Assert.Equal(1, _calls);
    }

    [Fact]
    public async Task Cancelling_ends_the_wait()
    {
        Answers(LlmErrorKind.Unavailable);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Ct);

        var running = RunAsync(stop.Token);
        await stop.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => running);
        Assert.Equal(1, _calls);
    }

    private void Answers(params LlmErrorKind?[] kinds)
    {
        foreach (var kind in kinds)
        {
            _answers.Enqueue(kind is { } k ? new LlmError(k, "scripted") : null);
        }
    }

    private async Task<LlmError?> RunAsync(CancellationToken ct, params TimeSpan[] delays)
    {
        var retry = new ProviderRetry(delays.Length == 0 ? ProviderRetry.DefaultDelays : delays, _time, NullLogger.Instance);
        var answer = await retry.RunAsync(
            "item-1", "tags", () => { _calls++; return Task.FromResult(new Answer(_answers.Dequeue())); }, a => a.Error, ct);
        return answer.Error;
    }

    /// <summary>The next wait has to have begun before the clock moves on.</summary>
    private async Task UntilWaitingAfterAsync(int calls)
    {
        for (var tries = 0; _calls < calls; tries++)
        {
            Assert.True(tries < 1000, $"Only {_calls} of {calls} calls were made.");
            await Task.Delay(5, Ct);
        }

        await Task.Delay(50, Ct);
    }

    private sealed record Answer(LlmError? Error);
}
