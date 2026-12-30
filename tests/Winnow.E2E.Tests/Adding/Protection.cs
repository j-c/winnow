using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Winnow.E2E.Tests.Interface;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Adding;

/// <summary>The ways to sign in to Winnow (008, US3). A provider is another website, and what it does decides what the browser says after it.</summary>
public sealed class Protection : IAsyncDisposable
{
    public const string Form = "a username and password";
    public const string Asks = "a provider that asks";
    public const string Knows = "a provider that knows the owner";

    private readonly FakeOidcProvider _provider = new() { Host = "localhost" };
    private readonly Line _line = new();

    /// <summary>A provider has to be told Winnow's address before there is a Winnow.</summary>
    public string Through(string address) => _line.To(address).Address;

    public async Task ProtectAsync(WinnowAppFactory app, string how)
    {
        if (how == Form)
        {
            app.WithFormsSignIn();
            return;
        }

        _provider.Asks = how == Asks;
        await _provider.StartAsync();
        app.WithProvider(_provider, _line.Address);
    }

    public Task LetThroughAsync(IBrowserContext context) =>
        _provider.Authority.Length == 0 ? Task.CompletedTask : context.RouteAsync(_provider.Authority + "/**", route => route.ContinueAsync());

    /// <summary>Waits until the browser asks who the owner is.</summary>
    public static async Task ExpectQuestionAsync(IPage page, string how)
    {
        if (how == Form)
        {
            await Assertions.Expect(page).ToHaveURLAsync(new Regex("/login\\?returnUrl="));
        }
        else
        {
            await Assertions.Expect(page).ToHaveTitleAsync("Provider");
        }
    }

    public static async Task SignInAsync(IPage page, string how)
    {
        if (how == Knows)
        {
            return; // it leads back at once
        }

        await ExpectQuestionAsync(page, how);
        if (how == Form)
        {
            await InterfaceTest.SignInAsync(page);
        }
        else
        {
            await page.GetByRole(AriaRole.Button, new() { Name = "Continue" }).ClickAsync();
        }
    }

    public async ValueTask DisposeAsync()
    {
        _line.Dispose();
        await _provider.DisposeAsync();
    }
}
