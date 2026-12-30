using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Adding;

/// <summary>US2 of 008: a video is added on the computer, and YouTube is not left.</summary>
public sealed class US2_ButtonTests : ButtonTest
{
    [Theory]
    [EveryEngine(Only = Browsers.Chromium)]
    public async Task US2_S1_S3_A_video_from_a_list_is_added_and_opened_with_one_press(string engine)
    {
        _ = engine;
        StartApp();
        await StartBrowserAsync(Address);
        var youTube = await VisitAsync(OtherPage);

        var window = await ChooseAsync($"https://www.youtube.com/watch?v={Video}&pp=tracking");

        await ExpectAsync(window, "Added to Winnow.", "Open");
        await Expect(youTube).ToHaveURLAsync(OtherPage);
        Assert.Equal([Video], await VideosAsync());
        Assert.Equal(1, Asked);

        var gist = await OpenFromAsync(window, "Open");
        await Expect(gist).ToHaveURLAsync($"{Address}/items/{(await Api.GetLibraryAsync(Ct))[0].Id}");
    }

    [Theory]
    [EveryEngine(Only = Browsers.Chromium)]
    public async Task US2_S2_A_press_adds_the_video_of_the_open_page(string engine)
    {
        _ = engine;
        StartApp();
        await StartBrowserAsync(Address);
        var youTube = await VisitAsync(VideoPage + "&t=42s");
        await youTube.EvaluateAsync("document.body.dataset.still = 'here'");

        await ExpectAsync(await PressAsync(), "Added to Winnow.", "Open");

        Assert.Equal([Video], await VideosAsync());
        Assert.Equal("here", await youTube.EvaluateAsync<string>("document.body.dataset.still"));
    }

    [Theory]
    [EveryEngine(Only = Browsers.Chromium)]
    public async Task US2_S4_A_known_video_is_said_to_be_there(string engine)
    {
        _ = engine;
        StartApp();
        var id = await App.SeedGistAsync(Video, "Known", cancellationToken: Ct);
        await StartBrowserAsync(Address);
        await VisitAsync(VideoPage);

        var window = await PressAsync();

        await ExpectAsync(window, "Already in Winnow.", "Open");
        var gist = await OpenFromAsync(window, "Open");
        await Expect(gist).ToHaveURLAsync($"{Address}/items/{id}");
        Assert.Empty(App.Captions.Fetched);
    }

    /// <summary>FR-014: nobody is told which page that was.</summary>
    [Theory]
    [EveryEngine(Only = Browsers.Chromium)]
    public async Task US2_S5_On_a_page_without_a_video_it_says_so_and_asks_nobody(string engine)
    {
        _ = engine;
        StartApp();
        await StartBrowserAsync(Address);
        await VisitAsync(OtherPage);

        var window = await PressAsync();

        await ExpectAsync(window, "There is no YouTube video here.");
        Assert.Equal(0, Asked);
        Assert.Empty(await VideosAsync());
    }

    [Theory]
    [EveryEngine(Only = Browsers.Chromium)]
    public async Task US2_S6_Without_Winnow_it_says_that_nothing_was_added_and_why(string engine)
    {
        _ = engine;
        const string Nobody = "http://127.0.0.1:9";
        await StartBrowserAsync(Nobody);
        await VisitAsync(OtherPage);

        var window = await ChooseAsync(Link);

        await ExpectAsync(window, $"Not added. Winnow cannot be reached at {Nobody}.", "Try again", "Change the address");
        await LookForWinnowAtAsync(Address);
        await PressAsync(window, "Try again");
        await ExpectAsync(window, "Added to Winnow.", "Open");
        Assert.Equal([Video], await VideosAsync());
    }

    [Theory]
    [EveryEngine(Only = Browsers.Chromium)]
    public async Task Videos_one_after_the_other_are_all_added(string engine)
    {
        _ = engine;
        App.Captions.For("R6MlUcmOul8", Captions("A third film"));
        App.Llm.Returns(GistOutput()).Returns(GistOutput());
        StartApp();
        await StartBrowserAsync(Address);
        await VisitAsync(OtherPage);

        foreach (var video in new[] { Video, OtherVideo, "R6MlUcmOul8" })
        {
            var window = await ChooseAsync("https://www.youtube.com/watch?v=" + video);
            await ExpectAsync(window, "Added to Winnow.", "Open");
            await LeaveAsync(window);
        }

        Assert.Equal(["R6MlUcmOul8", OtherVideo, Video], await VideosAsync());
        await UntilAsync(async () => await SignAsync() == string.Empty, "nothing was left to tell");
    }
}
