using Microsoft.Extensions.DependencyInjection;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.TestSupport;
using Addition = Winnow.Core.Gists.Addition;

namespace Winnow.Web.Tests.Stories.Taste;

/// <summary>Spec 003 US2: see what watching would add. How a page shows it is tested in Winnow.E2E.Tests/Interface/US1_ReadTests.cs.</summary>
public sealed class US2_WhatWatchingAddsTests : IDisposable
{
    private static readonly IReadOnlyList<Addition> Additions =
        [new(20, "greeting and <sponsor>", AdditionKind.Filler), new(125, "a worked example", AdditionKind.Substance), new(300, "how it is measured", AdditionKind.Substance)];

    private readonly WinnowAppFactory _app = new();
    private readonly HttpClient _browser;

    public US2_WhatWatchingAddsTests() => _browser = _app.CreateBrowser();

    public void Dispose()
    {
        _browser.Dispose();
        _app.Dispose();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<Winnow.Web.Api.Contracts.Gist> GistAsync(string id) => (await _browser.GetItemAsync(id, Ct)).Gist!;

    [Fact]
    public async Task US2_S1_The_parts_come_in_order_with_time_text_and_kind()
    {
        var id = await _app.SeedGistAsync("aaaaaaaaaaa", additions: Additions, cancellationToken: Ct);

        var gist = await GistAsync(id);

        Assert.Equal(
            [(20, "greeting and <sponsor>", "filler"), (125, "a worked example", "substance"), (300, "how it is measured", "substance")],
            gist.Additions!.Select(a => (a.StartSeconds, a.What, a.Kind)));
    }

    [Fact]
    public async Task US2_S2_The_time_of_a_part_opens_the_video_there()
    {
        var id = await _app.SeedGistAsync("aaaaaaaaaaa", additions: Additions, cancellationToken: Ct);

        Assert.Equal("https://www.youtube.com/watch?v=aaaaaaaaaaa&t=125s", (await GistAsync(id)).Additions![1].VideoUrl);
    }

    [Fact]
    public async Task US2_S3_When_the_gist_carries_everything_it_says_so()
    {
        var id = await _app.SeedGistAsync("aaaaaaaaaaa", additions: [], cancellationToken: Ct);

        Assert.Empty((await GistAsync(id)).Additions!);
    }

    [Fact]
    public async Task US2_S4_A_gist_from_before_has_no_list_and_claims_nothing_until_a_new_suggestion_writes_one()
    {
        var id = await _app.SeedGistAsync("aaaaaaaaaaa", additions: null, cancellationToken: Ct);
        Assert.Null((await GistAsync(id)).Additions);
        _app.Llm.Returns(new AdditionsOutput([new(300, "a late example", "substance")]));

        await _browser.SuggestAgainAsync(id, Ct);
        await _app.WaitForItemAsync(id, i => i.SuggestionState == SuggestionState.Ready, Ct);

        Assert.Equal("a late example", Assert.Single((await GistAsync(id)).Additions!).What);
    }

    [Fact]
    public async Task US2_S5_A_partial_gist_still_names_what_is_missing()
    {
        var id = await _app.SeedGistAsync("aaaaaaaaaaa", additions: Additions, cancellationToken: Ct);
        var items = _app.Services.GetRequiredService<IItemRepository>();
        await items.SaveGistAsync(
            Gist.Create(id, "en", "Partial.", "All.", [new("a", 0, null), new("b", 100, null), new("c", 200, null)], [new TimeRange(360, 600)], Additions, "p", "m", _app.Time.GetUtcNow(), 600), Ct);

        var gist = await GistAsync(id);

        Assert.Equal("a worked example", gist.Additions![1].What);
        Assert.Equal("partial", gist.Completeness);
        Assert.Equal([new Winnow.Web.Api.Contracts.UncoveredRange(360, 600)], gist.UncoveredRanges);
    }

    [Fact]
    public async Task US3_S8_A_skim_can_also_mark_parts_worth_jumping_to()
    {
        var id = await _app.SeedGistAsync("aaaaaaaaaaa", additions: Additions, verdict: "skim", marks: ["K1", "A3"], cancellationToken: Ct);

        var gist = await GistAsync(id);

        Assert.Equal([false, false, true], gist.Additions!.Select(a => a.WorthJumpingTo));
        Assert.Equal([true, false, false], gist.KeyPoints.Select(k => k.WorthJumpingTo));
    }
}
