using Microsoft.Playwright;
using Winnow.Core.Gists;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Search;

/// <summary>009 US1: finding a gist by words that the owner remembers.</summary>
public sealed class US1_WordsTests : SearchTest
{
    private static KeyPointDraft[] Points(string text) => [new(text, 0, null), new("Two", 200, null), new("Three", 400, null)];

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US1_S1_While_I_type_the_list_gets_shorter_until_only_what_has_the_word_is_there(string engine, string screen)
    {
        await StoreAsync([new("Lighthouses of the north"), .. Others(), new("Light in small rooms"), new("How a lighthouse is built")]);
        var page = await OpenSearchAsync(engine, screen);
        await Expect(Rows(page)).ToHaveCountAsync(50); // the oldest one is on a page that was not loaded

        await Field(page).PressSequentiallyAsync("light");
        await ExpectTitlesAsync(page, "How a lighthouse is built", "Light in small rooms", "Lighthouses of the north");
        await Expect(Number(page)).ToHaveTextAsync("3 gists");

        await Field(page).PressSequentiallyAsync("h");
        await ExpectTitlesAsync(page, "How a lighthouse is built", "Lighthouses of the north");
        await Expect(Number(page)).ToHaveTextAsync("2 gists");
        await Field(page).PressSequentiallyAsync("ouses");
        await ExpectTitlesAsync(page, "Lighthouses of the north");
        await Expect(Number(page)).ToHaveTextAsync("1 gist");
        await Expect(Rows(page)).ToBeInViewportAsync();
        await AssertNoSidewaysScrollingAsync(page);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US1_S2_A_word_is_found_in_the_channel_the_tags_the_summary_and_the_key_points_as_well(string engine, string screen)
    {
        await StoreAsync(
            new("First", Channel: "Harbour Radio"),
            new("Second", Tags: ["clockwork"]),
            new("Third", Tldr: "Why glaciers sing."),
            new("Fourth", KeyPoints: Points("Moss needs no roots.")),
            new("Fifth"));
        var page = await OpenSearchAsync(engine, screen);

        foreach (var (word, title) in new[] { ("harbour", "First"), ("clockwork", "Second"), ("glaciers", "Third"), ("moss", "Fourth") })
        {
            await TypeAsync(page, word);
            await ExpectTitlesAsync(page, title);
        }
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public Task US1_S3_Full_stops_make_no_difference_on_either_side(string engine, string screen) =>
        BothAreFoundAsync(engine, screen, "How the B.B.C. recorded trains", "What the BBC keeps in its cellar", "bbc", "b.b.c.");

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public Task US1_S4_Accents_make_no_difference_on_either_side(string engine, string screen) =>
        BothAreFoundAsync(engine, screen, "Crème brûlée in three ways", "A creme brulee without an oven", "creme brulee", "crème brûlée");

    private async Task BothAreFoundAsync(string engine, string screen, string one, string other, params string[] typed)
    {
        await StoreAsync(new(one), new("Something else"), new(other));
        var page = await OpenSearchAsync(engine, screen);

        foreach (var words in typed)
        {
            await TypeAsync(page, words);
            await ExpectTitlesAsync(page, other, one);
        }
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US1_S5_Two_words_have_to_be_there_both_wherever_and_in_any_order(string engine, string screen)
    {
        await StoreAsync(new("Sourdough for beginners"), new("Baking at high altitude"), new("Sourdough on a mountain", Tldr: "The altitude changes everything."));
        var page = await OpenSearchAsync(engine, screen);

        foreach (var words in new[] { "sourdough altitude", "altitude sourdough" })
        {
            await TypeAsync(page, words);
            await ExpectTitlesAsync(page, "Sourdough on a mountain");
        }
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US1_S6_The_beginning_of_a_word_is_enough(string engine, string screen)
    {
        await StoreAsync(new("Telescopes in winter"), new("The horoscope business"));
        var page = await OpenSearchAsync(engine, screen);

        await TypeAsync(page, "tele");
        await ExpectTitlesAsync(page, "Telescopes in winter");
        await TypeAsync(page, "scope"); // the end is not
        await ExpectTitlesAsync(page);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US1_S7_When_nothing_fits_the_list_says_so_and_one_press_clears_the_search(string engine, string screen)
    {
        await StoreAsync(new("Tides"), new("Pottery"));
        var page = await OpenSearchAsync(engine, screen);

        await TypeAsync(page, "zeppelin");
        await Expect(page.GetByText("No gist fits this search.").First).ToBeVisibleAsync();
        await Expect(Number(page)).ToHaveTextAsync("0 gists");
        await Expect(page.GetByText("Nothing here yet.")).ToHaveCountAsync(0);
        await ExpectTitlesAsync(page);

        await Button(page, "Clear the search").ClickAsync();
        await ExpectTitlesAsync(page, "Pottery", "Tides");
        await Expect(Field(page)).ToHaveValueAsync(string.Empty);
        await Expect(page.Locator(".nothing-found, .search-set")).ToHaveCountAsync(0);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US1_S8_After_clearing_the_whole_library_is_there_again_with_the_newest_first(string engine, string screen)
    {
        await StoreAsync([new("Tides"), .. Others(), new("Pottery")]);
        var page = await OpenSearchAsync(engine, screen);

        await TypeAsync(page, "tides");
        await ExpectTitlesAsync(page, "Tides");
        await Button(Region(page), "Clear").ClickAsync();
        await Expect(Rows(page)).ToHaveCountAsync(50);
        await Expect(Rows(page).First).ToContainTextAsync("Pottery");
        await Expect(Rows(page).First).ToBeInViewportAsync();

        // The × only empties the field, and the owner goes on typing.
        await TypeAsync(page, "tides");
        await ExpectTitlesAsync(page, "Tides");
        await Button(Region(page), "Empty the field").ClickAsync();
        await Expect(Rows(page)).ToHaveCountAsync(50);
        await Expect(Field(page)).ToBeFocusedAsync();
        await Expect(Button(Region(page), "Empty the field")).ToHaveCountAsync(0);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task Older_results_follow_while_scrolling_and_another_search_starts_at_the_top(string engine, string screen)
    {
        await StoreAsync([.. Others(120), new("Pottery")]);
        var page = await OpenSearchAsync(engine, screen);

        await TypeAsync(page, "another");
        await Expect(Number(page)).ToHaveTextAsync("120 gists");
        foreach (var count in new[] { 100, 120 })
        {
            await Rows(page).Last.ScrollIntoViewIfNeededAsync();
            await Expect(Rows(page)).ToHaveCountAsync(count);
        }

        var titles = await Rows(page).Locator(".row-link").AllTextContentsAsync();
        Assert.Equal(Enumerable.Range(1, 120).Reverse().Select(n => $"Another one, number {n}"), titles);

        // The keyboard still writes into the field, although that is out of sight.
        await Field(page).PressSequentiallyAsync(" number");
        await Expect(Rows(page)).ToHaveCountAsync(50);
        await StaysAsync(WholeList(page), 0);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task FR016_There_is_no_search_as_long_as_the_library_is_empty(string engine, string screen)
    {
        var page = await OpenAsync(engine, screen);
        await Expect(page.GetByText("Nothing here yet.")).ToBeVisibleAsync();
        await Expect(page.GetByRole(AriaRole.Search)).ToHaveCountAsync(0);

        App.Captions.For("aaaaaaaaaaa", Captions());
        App.Llm.Returns(GistOutput());
        await AddAsync(page, "https://youtu.be/aaaaaaaaaaa");
        await Expect(Rows(page)).ToHaveCountAsync(1);
        await Expect(Field(page)).ToBeVisibleAsync();
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task A_link_that_is_pasted_here_is_searched_for_and_its_video_is_not_added(string engine, string screen)
    {
        await StoreAsync(new("Tides"), new("Pottery"));
        var page = await OpenSearchAsync(engine, screen);
        List<string> sent = [];
        page.Request += (_, request) =>
        {
            if (request.Method != "GET")
            {
                sent.Add(new Uri(request.Url).AbsolutePath);
            }
        };

        await Field(page).FillAsync("https://www.youtube.com/watch?v=aaaaaaaaaaa");
        await Field(page).PressAsync("Enter");

        await Expect(Number(page)).ToHaveTextAsync("0 gists");
        Assert.All(sent, path => Assert.Equal("/api/v1/items/search", path));
        Assert.Equal(2, (await Api.GetLibraryAsync(Ct)).Count);
    }
}
