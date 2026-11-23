using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace Winnow.Infrastructure.Tests.Llm;

/// <summary>A local fake provider endpoint that records the requests it receives.</summary>
public sealed class WireMockLlmServer : IDisposable
{
    private readonly WireMockServer _server = WireMockServer.Start();
    private readonly string _path;
    private int _scenarioCounter;

    public WireMockLlmServer(string path) => _path = path;

    public string Url => _server.Url!;

    public IReadOnlyList<string> RequestBodies =>
        [.. _server.LogEntries.Where(e => e.RequestMessage?.Path == _path).Select(e => e.RequestMessage?.Body ?? string.Empty)];

    public void Respond(int status, string body, IDictionary<string, string>? headers = null, TimeSpan? delay = null)
    {
        _server.Reset();
        var response = Response.Create().WithStatusCode(status).WithHeader("Content-Type", "application/json").WithBody(body);
        foreach (var (name, value) in headers ?? new Dictionary<string, string>())
        {
            response = response.WithHeader(name, value);
        }

        if (delay is { } d)
        {
            response = response.WithDelay(d);
        }

        _server.Given(Request.Create().WithPath(_path).UsingPost()).RespondWith(response);
    }

    /// <summary>Answers the n-th request with the n-th response; the last one repeats.</summary>
    public void Sequence(params (int Status, string Body)[] responses)
    {
        _server.Reset();
        var scenario = "seq-" + Interlocked.Increment(ref _scenarioCounter);
        for (var i = 0; i < responses.Length; i++)
        {
            var (status, body) = responses[i];
            var builder = _server.Given(Request.Create().WithPath(_path).UsingPost()).InScenario(scenario);
            if (i > 0)
            {
                builder = builder.WhenStateIs("step-" + i);
            }

            if (i < responses.Length - 1)
            {
                builder = builder.WillSetStateTo("step-" + (i + 1));
            }

            builder.RespondWith(Response.Create().WithStatusCode(status).WithHeader("Content-Type", "application/json").WithBody(body));
        }
    }

    public void Dispose() => _server.Dispose();
}
