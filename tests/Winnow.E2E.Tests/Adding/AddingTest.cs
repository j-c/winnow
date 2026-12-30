using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Winnow.Core.Abstractions;
using Winnow.E2E.Tests.Interface;

namespace Winnow.E2E.Tests.Adding;

/// <summary>What the tests of adding a video from elsewhere share (008): sending one as a phone does, and looking at what came of it.</summary>
public abstract class AddingTest : InterfaceTest
{
    protected const string Added = "Added. Its gist is being made.";
    protected const string WhoSentIt = "Winnow does not know who sent this link. Press “Get gist” to add it.";
    protected const string NoVideo = "There is no YouTube video in this.";
    protected const string NothingArrived = "Nothing arrived. Share the video again.";

    // Films of the Blender Foundation, under a free licence.
    protected const string Video = "aqz-KE-bpKQ";
    protected const string OtherVideo = "eRsGyueVLvQ";
    protected const string Link = "https://www.youtube.com/watch?v=" + Video;

    protected AddingTest()
    {
        App.Captions.For(Video, Captions("A shared film")).For(OtherVideo, Captions("Another film"));
        App.Llm.Returns(GistOutput());
        App.WatchOrigins("/add");
    }

    /// <summary>
    /// Shares as a phone does with an installed Winnow: a form that comes from Winnow's own origin and takes the place of the page
    /// (research R2). From the sign-in it comes when there is no session.
    /// </summary>
    protected static Task ShareAsync(IPage page, string text, string title = "") => SendFormAsync(page, "/add", text, title);

    protected static async Task SendFormAsync(IPage page, string address, string text, string title = "")
    {
        await page.EvaluateAsync(
            """
            ([address, title, text]) => {
              const form = Object.assign(document.createElement('form'), { method: 'post', action: address })
              for (const [name, value] of Object.entries({ title, text })) form.append(Object.assign(document.createElement('textarea'), { name, value }))
              document.body.append(form)
              setTimeout(() => form.submit())
            }
            """,
            new[] { address, title, text });
    }

    protected static ILocator Field(IPage page) => page.GetByLabel("Paste a YouTube link");

    /// <summary>The words at the field for a link.</summary>
    protected static ILocator Said(IPage page) => page.Locator(".add-said");

    protected Task ExpectLibraryAsync(IPage page) => Expect(page).ToHaveURLAsync(Address + "/");

    protected static async Task ExpectSignInAsync(IPage page) => await Expect(page).ToHaveURLAsync(new Regex("/login\\?returnUrl="));

    /// <summary>The videos in the library, newest first, whatever protects it.</summary>
    protected async Task<IReadOnlyList<string>> VideosAsync() =>
        [.. (await App.Services.GetRequiredService<IItemRepository>().ListNewestFirstAsync(null, 100, Ct)).Select(i => i.VideoId)];
}
