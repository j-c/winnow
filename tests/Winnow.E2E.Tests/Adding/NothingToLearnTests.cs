using System.Text.Json;
using Microsoft.Playwright;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Adding;

/// <summary>
/// FR-024: another website tries everything that a page can do with an address, and with a button of the browser. Whether a video is in the
/// library, and whether the owner is signed in, must make no difference that it sees.
/// </summary>
public sealed class NothingToLearnTests : ButtonTest, IAsyncLifetime
{
    private readonly ForeignSite _foreign = new();

    public async ValueTask InitializeAsync() => await _foreign.StartAsync();

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _foreign.DisposeAsync();
    }

    /// <summary>Asks for the address in every way, and notes what the browser lets the page see.</summary>
    private const string Ask =
        """
        async addresses => {
          const seen = {}
          const note = async (name, work) => {
            try { seen[name] = await work() } catch (error) { seen[name] = error.name }
          }
          const tries = []
          for (const [i, address] of addresses.entries()) {
            for (const [mode, redirect] of [['cors', 'follow'], ['cors', 'manual'], ['no-cors', 'follow']]) {
              tries.push(note(`${i} fetch ${mode} ${redirect}`, async () => {
                const answer = await fetch(address, { mode, redirect, credentials: 'include' })
                return [answer.type, answer.status, answer.redirected, answer.url === '' || answer.url === address, (await answer.text()).length]
              }))
            }
            tries.push(note(`${i} send`, async () => (await fetch(address, { method: 'POST', mode: 'no-cors', credentials: 'include', body: 'url=x' })).type))
            for (const [tag, name, more] of [['img', 'src'], ['script', 'src'], ['link', 'href', { rel: 'stylesheet' }], ['iframe', 'src']]) {
              tries.push(note(`${i} ${tag}`, () => new Promise(done => {
                const part = Object.assign(document.createElement(tag), more ?? {}, { onload: () => done('loaded'), onerror: () => done('failed') })
                part[name] = address
                document.body.append(part)
                setTimeout(() => done('nothing'), 5000)
              })))
            }
          }
          await Promise.all(tries)
          return JSON.stringify(Object.entries(seen).sort())
        }
        """;

    private async Task<string> LookAsync(IBrowserContext context, string video)
    {
        var add = $"{Address}/add?url={Uri.EscapeDataString("https://youtu.be/" + video)}";
        var page = await context.NewPageAsync();
        await page.GotoAsync(_foreign.Address);
        var seen = await page.EvaluateAsync<string>(Ask, new[] { add, Address + "/api/v1/session", Address + "/api/v1/items", Address + "/" });

        // A window that the website opens is the only place where the session counts.
        var window = await page.RunAndWaitForPopupAsync(() => page.EvaluateAsync("address => { window.opened = open(address) }", add));
        await Expect(window.GetByLabel("Username").Or(Field(window))).ToBeVisibleAsync();
        await window.WaitForLoadStateAsync(LoadState.NetworkIdle);
        const string See =
            """
            () => {
              const seen = [opened.closed, opened.length]
              for (const read of [() => opened.location.href, () => opened.name, () => opened.document.title]) {
                try { seen.push(read()) } catch (error) { seen.push(error.name) }
              }
              return JSON.stringify(seen)
            }
            """;
        seen += await page.EvaluateAsync<string>(See);
        await page.EvaluateAsync("() => { opened.location = location.href + '?back' }");
        await Expect(window).ToHaveTitleAsync("Foreign");
        seen += await page.EvaluateAsync<int>("() => opened.history.length");
        await window.CloseAsync();
        await page.CloseAsync();
        return seen;
    }

    [Theory]
    [EveryEngine]
    public async Task A_website_sees_no_difference(string engine)
    {
        Expected.AddRange([ // the browsers say that they refuse nearly all of it
            "CORS", "Cross-origin", "Access-Control-Allow-Origin", "frame-ancestors", "SameSite", "Failed to load resource", "non CSS MIME types", "Unexpected token '<'"]);
        App.WithFormsSignIn();
        StartApp();
        await App.SeedGistAsync(Video, "A private title", cancellationToken: Ct);
        Dictionary<string, string> seen = [];

        foreach (var isIn in new[] { true, false })
        {
            var context = await NewContextAsync(engine, Screens.Named(Screens.Laptop).Options(engine));
            await context.RouteAsync(_foreign.Address + "**", route => route.ContinueAsync());
            if (isIn)
            {
                var own = await context.NewPageAsync();
                await own.GotoAsync("/");
                await SignInAsync(own);
                await Expect(Rows(own)).ToHaveCountAsync(1);
                await own.CloseAsync();
            }

            foreach (var video in new[] { Video, OtherVideo })
            {
                seen[$"signed {(isIn ? "in" : "out")}, {(video == Video ? "known" : "new")}"] = await LookAsync(context, video);
            }
        }

        Assert.All(seen, one => Assert.Equal(seen.Values.First(), one.Value));
        Assert.Equal([Video], await VideosAsync());
    }

    [Theory]
    [EveryEngine(Only = Browsers.Chromium)]
    public async Task A_website_cannot_even_tell_that_the_button_is_there(string engine)
    {
        _ = engine;
        const string Try =
            """
            async id => {
              const files = ['manifest.json', 'home.json', 'popup.html', 'winnow.js', 'icon-16.png']
              const answers = await Promise.all(files.map(file => fetch(`chrome-extension://${id}/${file}`).then(answer => answer.status, error => error.name)))
              const picture = await new Promise(done => {
                document.body.append(Object.assign(new Image(), { src: `chrome-extension://${id}/icon-16.png`, onload: () => done('loaded'), onerror: () => done('failed') }))
              })
              return JSON.stringify([answers, picture, typeof globalThis.chrome?.runtime?.sendMessage])
            }
            """;
        StartApp();
        await StartBrowserAsync(Address);
        var page = await VisitAsync(OtherPage);
        await ExpectAsync(await ChooseAsync(Link), "Added to Winnow.", "Open");
        var id = (await InButtonAsync("chrome.runtime.id")).GetString()!;

        var seen = await page.EvaluateAsync<string>(Try, id);

        Assert.Equal(await page.EvaluateAsync<string>(Try, new string('a', id.Length)), seen); // where there is none
        Assert.Equal("undefined", JsonSerializer.Deserialize<JsonElement>(seen)[2].GetString());
    }
}
