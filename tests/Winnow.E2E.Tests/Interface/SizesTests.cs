using Microsoft.Playwright;

namespace Winnow.E2E.Tests.Interface;

/// <summary>SC-002: nothing scrolls sideways and nothing is too small to be touched, at any width and in any state, and the colours follow the system.</summary>
public sealed class SizesTests : EveryStateTest
{
    private static readonly (int Width, string Layout)[] Widths =
    [
        (320, "phone"), (360, "phone"), (767, "phone"), (768, "tablet"), (1279, "tablet"), (1280, "desktop"), (2399, "desktop"), (2400, "wide"), (3440, "wide"),
    ];

    /// <summary>What is wrong with the page as it is now.</summary>
    private const string Look =
        """
        () => {
          const wrong = []
          // Rows out of sight are not laid out, and Firefox then answers with where they stood in the window before, so all are laid out to be measured.
          const all = new CSSStyleSheet()
          all.replaceSync('* { content-visibility: visible !important }')
          const own = [...document.adoptedStyleSheets]
          document.adoptedStyleSheets = [...own, all]
          const root = document.documentElement
          for (const part of [root, ...document.querySelectorAll('main, [data-scrolls], dialog')]) {
            const over = part.scrollWidth - part.clientWidth
            if (part.getClientRects().length > 0 && over > 0) wrong.push(`${part.tagName}.${part.className} scrolls ${over} px sideways`)
          }
          const inText = (link) => getComputedStyle(link).display === 'inline'
            && [...link.parentNode.childNodes].some((n) => n !== link && n.nodeType === Node.TEXT_NODE && n.textContent.trim() !== '')
          const top = document.querySelector('dialog[open]') ?? document
          for (const control of top.querySelectorAll('a[href], button, input, textarea, select, summary')) {
            if (control.getClientRects().length === 0 || (control.matches('.skip-link') && control !== document.activeElement)) continue
            if (control.matches('a') && inText(control)) continue
            const target = control.matches('.row-link') ? control.closest('.row') : (control.closest('label') ?? control)
            const { width, height, left, right } = target.getBoundingClientRect()
            // The search is as small as it looks where there is only a mouse (009 FR-024).
            const isForMouse = control.closest('.search') && /desktop|wide/.test(root.dataset.layout) && !matchMedia('(any-pointer: coarse)').matches
            const least = isForMouse ? 31.9 : 43.9
            if (width < least || height < least) wrong.push(`${Math.round(width)} x ${Math.round(height)}: ${control.outerHTML.slice(0, 120)}`)
            if (left < -0.5 || right > innerWidth + 0.5) wrong.push(`outside, ${Math.round(left)} to ${Math.round(right)}: ${control.outerHTML.slice(0, 120)}`)
          }
          document.adoptedStyleSheets = own
          return wrong
        }
        """;

    private readonly List<string> _wrong = [];

    [Theory]
    [EveryEngine]
    public async Task Every_page_and_state_fits_at_every_width(string engine)
    {
        await WalkAsync(engine, Screens.Window(1280, "desktop"), LookAtEveryWidthAsync);
        Assert.True(_wrong.Count == 0, string.Join(Environment.NewLine, _wrong));
    }

    [Theory]
    [EveryEngine]
    public async Task Every_page_and_state_of_a_protected_copy_fits_at_every_width(string engine)
    {
        await WalkProtectedAsync(engine, Screens.Window(1280, "desktop"), LookAtEveryWidthAsync);
        Assert.True(_wrong.Count == 0, string.Join(Environment.NewLine, _wrong));
    }

    [Theory]
    [EveryEngine]
    public async Task Every_page_and_state_fits_on_phones_that_are_held_sideways(string engine)
    {
        Screen[] phones = [Screens.Named(Screens.LargePhoneOnItsSide), Screens.Named(Screens.PhoneOnItsSide)];
        await WalkAsync(engine, phones[^1], async (page, state) =>
        {
            foreach (var phone in phones)
            {
                await ResizeAsync(page, phone.Width, phone.Layout, phone.Height);
                await LookAsync(page, $"{state}, {phone}");

                // At least two thirds of the height are left to what is read, also after scrolling.
                await page.EvaluateAsync("scrollTo(0, 200)");
                var free = await page.EvaluateAsync<double>(
                    "() => { const fixed = [...document.querySelectorAll('.bar, .signed-out')].map(e => e.getBoundingClientRect()); return innerHeight - fixed.reduce((sum, r) => sum + Math.max(0, Math.min(r.bottom, innerHeight) - Math.max(r.top, 0)), 0) }");
                if (free < phone.Height * 2 / 3.0)
                {
                    _wrong.Add($"{state}, {phone}: only {free} of {phone.Height} px are left");
                }

                await page.EvaluateAsync("scrollTo(0, 0)");
            }

            await RestsAsync(page);
        });
        Assert.True(_wrong.Count == 0, string.Join(Environment.NewLine, _wrong));
    }

    [Theory]
    [EveryEngine]
    public async Task The_strip_of_a_tablet_and_its_list_fit(string engine)
    {
        await WalkStripAsync(engine, LookAsync);
        Assert.True(_wrong.Count == 0, string.Join(Environment.NewLine, _wrong));
    }

    private async Task LookAtEveryWidthAsync(IPage page, string state)
    {
        foreach (var (width, layout) in Widths)
        {
            await ResizeAsync(page, width, layout);
            await LookAsync(page, $"{state}, {width} px");
        }

        await ResizeAsync(page, 1280, "desktop");
    }

    /// <summary>The pages of the server have no layout of their own.</summary>
    private static async Task ResizeAsync(IPage page, int width, string layout, int height = 900)
    {
        await page.SetViewportSizeAsync(width, height);
        await UntilAsync(
            () => page.EvaluateAsync<bool>("([width, layout]) => innerWidth === width && [layout, undefined].includes(document.documentElement.dataset.layout)", new object[] { width, layout }),
            $"the page had the layout for {width} px");
    }

    /// <summary>
    /// Waits until the page stands still. After a turn Winnow brings back what was read, which takes some frames, and what the walk does next
    /// would meet a page that still moves.
    /// </summary>
    private static Task RestsAsync(IPage page) => page.EvaluateAsync(
        """
        async () => {
          let [last, calm] = [NaN, 0]
          for (let n = 0; n < 60 && calm < 6; n++) {
            await new Promise((done) => requestAnimationFrame(done))
            const now = document.scrollingElement.scrollTop
            calm = now === last ? calm + 1 : 0
            last = now
          }
        }
        """);

    private async Task LookAsync(IPage page, string where)
    {
        _wrong.AddRange((await page.EvaluateAsync<string[]>(Look)).Select(w => $"{where}: {w}"));
        List<string> colours = [];
        foreach (var scheme in new[] { ColorScheme.Dark, ColorScheme.Light })
        {
            await page.EmulateMediaAsync(new() { ColorScheme = scheme });
            colours.Add(await page.EvaluateAsync<string>("(() => { const s = getComputedStyle(document.body); return s.backgroundColor + ' ' + s.color })()"));
        }

        if (colours[0] == colours[1])
        {
            _wrong.Add($"{where}: the colours do not follow the system");
        }
    }
}
