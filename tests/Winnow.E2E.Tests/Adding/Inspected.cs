using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Winnow.E2E.Tests.Adding;

/// <summary>
/// Runs something in a part of an extension, over Chromium's DevTools protocol: Playwright for .NET has no access to its background script,
/// and does not tell of its small window. One call at a time.
/// </summary>
public sealed class Inspected : IDisposable
{
    private static readonly HttpClient Http = new();
    private readonly ClientWebSocket _socket = new();
    private readonly string _list;
    private readonly string _id;
    private int _calls;

    private Inspected(string list, string id)
    {
        _list = list;
        _id = id;
    }

    /// <param name="profile">The folder of the browser's profile, in which Chromium writes the port that it chose.</param>
    /// <param name="file">The file of the extension that is running or shown.</param>
    public static async Task<Inspected> ConnectAsync(string profile, string file, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(TimeSpan.FromSeconds(20));
        while (true)
        {
            var port = Path.Combine(profile, "DevToolsActivePort");
            if (File.Exists(port) && (await File.ReadAllLinesAsync(port, limit.Token)) is [var number, ..])
            {
                var list = $"http://127.0.0.1:{number}/json/list";
                var target = (await TargetsAsync(list, limit.Token)).FirstOrDefault(t => ((string?)t!["url"])!.EndsWith("/" + file, StringComparison.Ordinal));
                if (target is not null)
                {
                    var found = new Inspected(list, (string)target["id"]!);
                    await found._socket.ConnectAsync(new Uri((string)target["webSocketDebuggerUrl"]!), limit.Token);
                    return found;
                }
            }

            await Task.Delay(50, limit.Token);
        }
    }

    public async Task<bool> IsClosedAsync(CancellationToken cancellationToken) =>
        (await TargetsAsync(_list, cancellationToken)).All(t => (string?)t!["id"] != _id);

    /// <summary>Stops it, as the browser does with a background script that has nothing to do.</summary>
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        (await Http.GetAsync(new Uri(_list.Replace("/list", "/close/" + _id, StringComparison.Ordinal)), cancellationToken)).EnsureSuccessStatusCode();
        Dispose();
    }

    private static async Task<JsonArray> TargetsAsync(string list, CancellationToken cancellationToken) =>
        (await Http.GetFromJsonAsync<JsonArray>(list, cancellationToken))!;

    /// <summary>The value of the expression. A promise is waited for.</summary>
    public async Task<JsonElement> RunAsync(string expression, CancellationToken cancellationToken)
    {
        var id = ++_calls;
        var call = JsonSerializer.SerializeToUtf8Bytes(new
        {
            id,
            method = "Runtime.evaluate",
            @params = new { expression, awaitPromise = true, returnByValue = true, userGesture = true },
        });
        await _socket.SendAsync(call, WebSocketMessageType.Text, endOfMessage: true, cancellationToken);
        while (true)
        {
            using var message = new MemoryStream();
            var part = new byte[16 * 1024];
            WebSocketReceiveResult received;
            do
            {
                received = await _socket.ReceiveAsync(part, cancellationToken);
                message.Write(part, 0, received.Count);
            }
            while (!received.EndOfMessage);

            var answer = JsonDocument.Parse(message.ToArray()).RootElement;
            if (!answer.TryGetProperty("id", out var answered) || answered.GetInt32() != id)
            {
                continue; // an event
            }

            var result = answer.GetProperty("result");
            Assert.False(result.TryGetProperty("exceptionDetails", out var fault), $"{expression}: {fault}");
            return result.GetProperty("result").TryGetProperty("value", out var value) ? value : default;
        }
    }

    public void Dispose() => _socket.Dispose();
}
