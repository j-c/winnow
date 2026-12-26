using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Llm;
using Winnow.Core.Taste;
using Winnow.TestSupport;

namespace Winnow.Core.Tests.Taste;

/// <summary>A provider that is briefly unavailable is asked again after a wait, and the owner still has their verdict within 30 seconds (SC-007).</summary>
public class SuggestionRetryTests
{
    private sealed class Catalog : ILlmTaskCatalog
    {
        public LlmTaskInfo Get(string task) => new("main", "model", 100_000, 2_000);
    }

    private sealed class Signal : IProcessingSignal
    {
        public long Version => 0;

        public void Raise()
        {
        }

        public Task WaitAsync(long sinceVersion, TimeSpan? timeout, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class CountingIds : IIdGenerator
    {
        private int _next;

        public string NewId() => $"id{++_next}";
    }

    [Fact]
    public async Task The_waits_between_the_tries_grow_and_stay_under_the_time_a_verdict_may_take()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero));
        var llm = new FakeLlmClient().FailsVerdict(LlmErrorKind.Unavailable, times: 2).ReturnsVerdict("skip");
        var items = new InMemoryItemRepository();
        var taste = new InMemoryTasteRepository();
        var item = RatedItems.FinishedItem("item-1");
        await items.AddAsync(item, default);
        await items.SaveGistAsync(Gist.Create("item-1", "en", "tldr", "who", [new("a", 0, null), new("b", 100, null), new("c", 200, null)], [], [], "p", "m", time.GetUtcNow(), 600), default);
        var service = new SuggestionService(
            items, taste, new AdditionsWriter(llm, new Catalog(), new GistPipelineSettings("en", 15, 3.0), NullLogger<AdditionsWriter>.Instance), new VerdictMaker(llm, new Catalog()),
            new TasteDescriptionService(taste, time), new CountingIds(), new Signal(), new RecordingItemEvents(), new SuggestionSettings(SuggestionSettings.DefaultRetryDelays), time,
            NullLogger<SuggestionService>.Instance);

        var made = service.MakeAsync(item, TestContext.Current.CancellationToken);
        Assert.Single(llm.Requests);
        time.Advance(TimeSpan.FromSeconds(1.9));
        Assert.Single(llm.Requests);
        time.Advance(TimeSpan.FromSeconds(0.1));
        await UntilAsync(2);
        time.Advance(TimeSpan.FromSeconds(7.9));
        Assert.False(made.IsCompleted);
        time.Advance(TimeSpan.FromSeconds(0.1));

        Assert.True(await made);
        Assert.Equal(3, llm.Requests.Count);
        Assert.Equal(Verdict.Skip, Assert.Single(taste.Suggestions).Verdict);

        // The second wait has to have begun before the clock moves on.
        async Task UntilAsync(int calls)
        {
            for (var tries = 0; llm.Requests.Count < calls; tries++)
            {
                Assert.True(tries < 1000, $"Only {llm.Requests.Count} of {calls} calls were made.");
                await Task.Delay(5, TestContext.Current.CancellationToken);
            }

            await Task.Delay(50, TestContext.Current.CancellationToken);
        }
    }
}
