using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Llm;
using Winnow.Core.Taste;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Interface;

/// <summary>US5_S6: the check of the owner's taste, followed as it runs, and its result (003 FR-032 and FR-033).</summary>
public sealed class US5_CheckTests : InterfaceTest
{
    private readonly ManualResetEventSlim _gate = new(false);

    public override async ValueTask DisposeAsync()
    {
        _gate.Set();
        await base.DisposeAsync();
        _gate.Dispose();
    }

    private static ILocator Content(IPage page) => page.GetByRole(AriaRole.Main);

    private static ILocator Heading(IPage page, string name) => page.GetByRole(AriaRole.Heading, new() { Name = name, Exact = true });

    private async Task<List<string>> SeedAsync(int watch, int skip, bool additions = true)
    {
        StartApp();
        List<string> ids = [];
        for (var i = 1; i <= watch + skip; i++)
        {
            ids.Add(await App.SeedGistAsync($"video{i:D6}", $"Video number {i:D2}", additions: additions ? [] : null, cancellationToken: Ct));
            await Api.RateAsync(ids[^1], i <= watch ? "watch" : "skip", Ct);
            App.Time.Advance(TimeSpan.FromSeconds(1));
        }

        // With the owner's ratings everything is a Skip, without them a Watch.
        App.Llm.Recorder = App.Services.GetRequiredService<ILlmCallRecorder>();
        App.Llm.JudgesBy = r => new VerdictOutput("Because.", r.UserContent.StartsWith("Ratings:", StringComparison.Ordinal) ? "skip" : "watch", [], false);
        return ids;
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US5_S6_A_check_is_started_followed_left_and_read(string engine, string screen)
    {
        var ids = await SeedAsync(watch: 3, skip: 9);
        await Api.DeleteGistAsync(ids[1], Ct);
        App.Llm.ReturnsVerdictAfter(_gate, "watch", "Slow.");
        var page = await OpenAsync(engine, screen, "/settings");
        await MarkPageAsync(page);
        await page.GetByRole(AriaRole.Link, new() { Name = "Check", Exact = true }).ClickAsync();
        await Expect(page).ToHaveTitleAsync("Does it help? · Winnow");
        await Expect(Heading(page, "Start a check")).ToBeVisibleAsync();
        await Expect(Content(page)).ToContainTextAsync("It will judge 12 gists twice, with 24 model calls in all.");

        await Button(page, "Start").ClickAsync();
        await Expect(Content(page)).ToContainTextAsync("Checking… 0 of 12");
        await Expect(page.GetByRole(AriaRole.Progressbar)).ToHaveAttributeAsync("max", "12");
        await Expect(Button(page, "Start")).ToHaveCountAsync(0);

        // Leaving does not stop it.
        await page.GetByRole(AriaRole.Banner).GetByRole(AriaRole.Link, new() { Name = "Settings" }).ClickAsync();
        await Expect(page).ToHaveURLAsync(Address + "/settings");
        await page.GetByRole(AriaRole.Link, new() { Name = "Check", Exact = true }).ClickAsync();
        await Expect(Content(page)).ToContainTextAsync("Checking… 0 of 12");
        _gate.Set();

        await Expect(Heading(page, "Result")).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Table).GetByRole(AriaRole.Row)).ToHaveTextAsync(
        [
            "Your verdictDefault tasteYour taste", "All3 of 129 of 12", "Watch3 of 30 of 3", "Skim––", "Skip0 of 99 of 9", "Marked as watched––",
        ]);
        await Expect(Content(page)).ToContainTextAsync("With your taste, 3 gists would be a Skip against your word. 0 of them would have been marked as a close call.");
        await Expect(Content(page)).Not.ToContainTextAsync("Too few ratings");
        var differences = page.Locator(".differences li");
        await Expect(differences).ToHaveCountAsync(3);
        await Expect(differences.First).ToContainTextAsync("You: Watch");
        await Expect(differences.First).ToContainTextAsync("Suggestion: Skip");
        await Expect(differences.Filter(new() { HasText = "Video number 01" }).GetByRole(AriaRole.Link)).ToHaveAttributeAsync("href", $"/items/{ids[0]}");
        await Expect(differences.Filter(new() { HasText = "gist deleted" }).GetByRole(AriaRole.Link)).ToHaveAttributeAsync("href", new Regex("^/taste/ratings/"));
        await Button(page, "Details").ClickAsync();
        await Expect(Content(page)).ToContainTextAsync("Judged by test-model (main), with 2,400 tokens read and 1,200 written.");
        await Expect(Heading(page, "Check again")).ToBeVisibleAsync();
        await AssertNoSidewaysScrollingAsync(page);
        await AssertNotReloadedAsync(page);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US5_S6_A_check_is_stopped_and_started_again(string engine, string screen)
    {
        await SeedAsync(watch: 1, skip: 3);
        App.Llm.ReturnsVerdict("watch").ReturnsVerdict("skip").ReturnsVerdictAfter(_gate, "watch", "Slow.");
        var page = await OpenAsync(engine, screen, "/taste/check");
        await Button(page, "Start").ClickAsync();
        await Expect(Content(page)).ToContainTextAsync("Checking… 1 of 4");
        await Expect(page.GetByRole(AriaRole.Progressbar)).ToHaveAttributeAsync("value", "1");

        await Button(page, "Stop").ClickAsync();
        await Expect(Content(page)).ToContainTextAsync("The last check was stopped after 1 of 4.");
        await Expect(page.GetByRole(AriaRole.Progressbar)).ToHaveCountAsync(0);
        await Button(page, "Start").ClickAsync();

        await Expect(Heading(page, "Result")).ToBeVisibleAsync();
        await Expect(Content(page)).ToContainTextAsync("Too few ratings to conclude anything. From 10 on, the numbers start to mean something.");
        await Expect(Content(page)).Not.ToContainTextAsync("was stopped");
    }

    [Theory]
    [EveryEngine]
    public async Task What_could_not_be_judged_and_a_description_changed_since_are_told(string engine)
    {
        await SeedAsync(watch: 1, skip: 2, additions: false);
        var page = await OpenAsync(engine, Screens.Laptop, "/taste/check");
        await Expect(Content(page)).ToContainTextAsync("3 gists have no list of what watching adds yet. It is written first, and kept.");
        for (var i = 0; i < 2; i++)
        {
            App.Llm.Returns(new AdditionsOutput([])); // the third is not made
        }

        App.Llm.Fails(LlmErrorKind.InvalidOutput);
        await Button(page, "Start").ClickAsync();
        await Expect(Heading(page, "Result")).ToBeVisibleAsync();
        await Expect(Content(page)).ToContainTextAsync("1 gist could not be judged and is not counted.");

        await Api.DescribeAsync("Only proofs.", Ct);
        await page.ReloadAsync();
        await Expect(Content(page)).ToContainTextAsync("Your description has changed since.");
    }

    [Theory]
    [EveryEngine]
    public async Task With_nothing_rated_there_is_nothing_to_start(string engine)
    {
        var page = await OpenAsync(engine, Screens.Laptop, "/taste/check");

        await Expect(Content(page)).ToContainTextAsync("You have not rated anything yet, so there is nothing to compare with.");
        await Expect(Button(page, "Start")).ToHaveCountAsync(0);
    }

    [Theory]
    [EveryEngine]
    public async Task A_check_that_was_interrupted_and_one_that_was_started_elsewhere_are_told(string engine)
    {
        await SeedAsync(watch: 1, skip: 3);
        var checks = App.Services.GetRequiredService<ITasteCheckRepository>();
        await checks.AddAsync(TasteCheck.Start("01KF0000000000000000000000", 4, "fake", "fake-model", "hash", App.Time.GetUtcNow()), Ct);
        await checks.InterruptRunningAsync(App.Time.GetUtcNow(), Ct);
        var page = await OpenAsync(engine, Screens.Laptop, "/taste/check");
        await Expect(Content(page)).ToContainTextAsync("The last check was interrupted after 0 of 4.");

        App.Llm.ReturnsVerdictAfter(_gate, "watch", "Slow.");
        await Api.CallAsync(HttpMethod.Post, "/taste/check", cancellationToken: Ct);
        await Expect(Content(page)).ToContainTextAsync("Checking… 0 of 4");
        _gate.Set();
        await Expect(Heading(page, "Result")).ToBeVisibleAsync();
    }
}
