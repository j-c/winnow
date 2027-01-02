using Microsoft.Playwright;
using Winnow.Web;

namespace Winnow.E2E.Tests.Interface;

/// <summary>
/// The end of the list of the settings says which Winnow this is (specs/004-interface-rearchitecture/contracts/ui.md, "/settings"; since spec 010
/// the end of the list of groups on a phone, and elsewhere the end of the settings, under the open group).
/// </summary>
public sealed class VersionTests : InterfaceTest
{
    private static ILocator Last(IPage page) => page.Locator(":is(.settings-home, .settings.beside) > :last-child");

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Wide)]
    public async Task The_version_stands_at_the_end_of_the_settings(string engine, string screen)
    {
        App.WithSetting(Build.VersionVariable, "v1.2.3").WithSetting(Build.CommitVariable, "1a2b3c4d5e6f7a8b9c0d1a2b3c4d5e6f7a8b9c0d");
        var page = await OpenAsync(engine, screen, "/settings");

        await Expect(Last(page)).ToHaveTextAsync("Winnow v1.2.3");
        await AssertNoSidewaysScrollingAsync(page);
    }

    [Theory]
    [EveryEngine]
    public async Task An_image_without_a_version_names_its_commit(string engine)
    {
        App.WithSetting(Build.CommitVariable, "1a2b3c4d5e6f7a8b9c0d1a2b3c4d5e6f7a8b9c0d");
        var page = await OpenAsync(engine, Screens.Phone, "/settings");

        await Expect(Last(page)).ToHaveTextAsync("Winnow, build 1a2b3c4");
    }

    [Theory]
    [EveryEngine]
    public async Task Without_an_image_nothing_stands_there(string engine)
    {
        var page = await OpenAsync(engine, Screens.Phone, "/settings");

        await Expect(Last(page)).ToContainTextAsync("Integrations"); // the list of groups
        await Expect(page.GetByText("Winnow, build")).ToHaveCountAsync(0);
    }
}
