using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Winnow.E2E.Tests.Adding;

/// <summary>
/// A proxy in front of Winnow with a login of its own, on another website (<c>localhost</c>). Whoever has not been there is led to it, and
/// back to the address that was asked for. As usual, what a form brought is lost on that way.
/// </summary>
public sealed class Gate : IAsyncDisposable
{
    public const string Title = "Who are you?";

    private static readonly string[] NotPassedOn = ["Host", "Connection", "Transfer-Encoding", "Content-Length"];
    private readonly HttpClient _client = new(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false, UseProxy = false });
    private WebApplication? _app;
    private string _winnow = string.Empty;

    public string Address { get; private set; } = string.Empty;

    /// <summary>The website of the login.</summary>
    public string Login { get; private set; } = string.Empty;

    public string To(string winnow)
    {
        _winnow = winnow.TrimEnd('/');
        return Address;
    }

    public async Task StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        _app = builder.Build();
        _app.Run(AnswerAsync);
        await _app.StartAsync();
        Address = _app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First().TrimEnd('/');
        Login = Address.Replace("127.0.0.1", "localhost", StringComparison.Ordinal);
    }

    private async Task AnswerAsync(HttpContext context)
    {
        var request = context.Request;
        var back = request.Query["back"].ToString();
        if (request.Host.Host == "localhost")
        {
            context.Response.ContentType = "text/html";
            await context.Response.WriteAsync(
                $"<!doctype html><title>{Title}</title><form action=\"{Address}/let-in\"><button name=\"back\" value=\"{WebUtility.HtmlEncode(back)}\">Let me in</button></form>");
        }
        else if (request.Path == "/let-in")
        {
            context.Response.Headers.SetCookie = "gate=open; Path=/; HttpOnly; SameSite=Lax";
            context.Response.Redirect(back);
        }
        else if (request.Cookies["gate"] is null)
        {
            context.Response.Redirect($"{Login}/?back={Uri.EscapeDataString(Address + request.Path + request.QueryString)}");
        }
        else
        {
            await PassOnAsync(context);
        }
    }

    private async Task PassOnAsync(HttpContext context)
    {
        using var asked = new HttpRequestMessage(new HttpMethod(context.Request.Method), _winnow + context.Request.Path + context.Request.QueryString);
        if (context.Request.ContentType is not null)
        {
            asked.Content = new StreamContent(context.Request.Body);
        }

        foreach (var (name, values) in context.Request.Headers.Where(h => !NotPassedOn.Contains(h.Key, StringComparer.OrdinalIgnoreCase)))
        {
            if (!asked.Headers.TryAddWithoutValidation(name, values.AsEnumerable()))
            {
                asked.Content?.Headers.TryAddWithoutValidation(name, values.AsEnumerable());
            }
        }

        try
        {
            using var answer = await _client.SendAsync(asked, HttpCompletionOption.ResponseHeadersRead, context.RequestAborted);
            context.Response.StatusCode = (int)answer.StatusCode;
            foreach (var (name, values) in answer.Headers.Concat(answer.Content.Headers).Where(h => !NotPassedOn.Contains(h.Key, StringComparer.OrdinalIgnoreCase)))
            {
                context.Response.Headers[name] = values.ToArray();
            }

            await using var body = await answer.Content.ReadAsStreamAsync(context.RequestAborted);
            var part = new byte[16 * 1024];
            for (int length; (length = await body.ReadAsync(part, context.RequestAborted)) > 0;)
            {
                await context.Response.Body.WriteAsync(part.AsMemory(0, length), context.RequestAborted);
                await context.Response.Body.FlushAsync(context.RequestAborted); // Winnow's live updates come in small parts
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException or HttpRequestException)
        {
            context.Abort(); // the browser has left, or Winnow has stopped
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_app is not null)
        {
            await _app.DisposeAsync();
        }

        _client.Dispose();
    }
}
