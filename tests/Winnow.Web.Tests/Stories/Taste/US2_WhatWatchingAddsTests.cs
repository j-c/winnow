using Microsoft.Extensions.DependencyInjection;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.TestSupport;

namespace Winnow.Web.Tests.Stories.Taste;

/// <summary>Spec 003 US2: see what watching would add.</summary>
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

    private static string Part(string html, int number)
    {
        var start = html.IndexOf($"id=\"add-{number}\"", StringComparison.Ordinal);
        return html[start..html.IndexOf("</li>", start, StringComparison.Ordinal)];
    }

    [Fact]
    public async Task US2_S1_The_parts_come_after_the_key_points_in_order_with_time_text_and_kind()
    {
        var id = await _app.SeedGistAsync("aaaaaaaaaaa", additions: Additions, cancellationToken: Ct);

        var raw = await _browser.GetStringAsync($"/items/{id}", Ct);

        Assert.True(raw.IndexOf("id=\"kp-3\"", StringComparison.Ordinal) < raw.IndexOf("What watching adds", StringComparison.Ordinal));
        Assert.Contains(">0:20</a>", Part(raw, 1));
        Assert.Contains("greeting and &lt;sponsor&gt;", Part(raw, 1));
        Assert.Contains(">filler<", Part(raw, 1));
        Assert.Contains(">2:05</a>", Part(raw, 2));
        Assert.Contains("a worked example", Part(raw, 2));
        Assert.DoesNotContain("filler", Part(raw, 2));
        Assert.Contains(">5:00</a>", Part(raw, 3));
    }

    [Fact]
    public async Task US2_S2_The_time_of_a_part_opens_the_video_there()
    {
        var id = await _app.SeedGistAsync("aaaaaaaaaaa", additions: Additions, cancellationToken: Ct);

        var part = Part(await _browser.PageAsync($"/items/{id}", Ct), 2);

        Assert.Contains("href=\"https://www.youtube.com/watch?v=aaaaaaaaaaa&t=125s\"", part);
        Assert.Contains($"data-opens=\"{id}\"", part);
    }

    [Fact]
    public async Task US2_S3_When_the_gist_carries_everything_it_says_so()
    {
        var id = await _app.SeedGistAsync("aaaaaaaaaaa", additions: [], cancellationToken: Ct);

        Assert.Contains("Watching adds nothing beyond this gist.", await _browser.PageAsync($"/items/{id}", Ct));
    }

    [Fact]
    public async Task US2_S4_A_gist_from_before_has_no_list_and_claims_nothing_until_a_new_suggestion_writes_one()
    {
        var id = await _app.SeedGistAsync("aaaaaaaaaaa", additions: null, cancellationToken: Ct);
        Assert.DoesNotContain("class=\"additions\"", await _browser.PageAsync($"/items/{id}", Ct));
        _app.Llm.Returns(new AdditionsOutput([new(300, "a late example", "substance")]));

        await _browser.TapAsync($"/items/{id}/suggestion", Ct);
        await _app.WaitForItemAsync(id, i => i.SuggestionState == SuggestionState.Ready, Ct);

        Assert.Contains("a late example", Part(await _browser.PageAsync($"/items/{id}", Ct), 1));
    }

    [Fact]
    public async Task US2_S5_A_partial_gist_still_names_what_is_missing()
    {
        var id = await _app.SeedGistAsync("aaaaaaaaaaa", additions: Additions, cancellationToken: Ct);
        var items = _app.Services.GetRequiredService<IItemRepository>();
        await items.SaveGistAsync(
            Gist.Create(id, "en", "Partial.", "All.", [new("a", 0, null), new("b", 100, null), new("c", 200, null)], [new TimeRange(360, 600)], Additions, "p", "m", _app.Time.GetUtcNow(), 600), Ct);

        var html = await _browser.PageAsync($"/items/{id}", Ct);

        Assert.Contains("a worked example", html);
        Assert.Contains("This gist does not cover the whole video. Missing:", html);
        Assert.Contains("6:00–10:00", html);
    }

    [Fact]
    public async Task US3_S8_A_skim_can_also_mark_parts_worth_jumping_to()
    {
        var id = await _app.SeedGistAsync("aaaaaaaaaaa", additions: Additions, verdict: "skim", marks: ["K1", "A3"], cancellationToken: Ct);

        var html = await _browser.PageAsync($"/items/{id}", Ct);

        Assert.Contains("worth jumping to", Part(html, 3));
        Assert.DoesNotContain("worth jumping to", Part(html, 1) + Part(html, 2));
        Assert.Equal(2, html.Split("worth jumping to").Length - 1);
    }
}
