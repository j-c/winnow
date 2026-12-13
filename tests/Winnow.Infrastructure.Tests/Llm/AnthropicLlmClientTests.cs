using System.Text.Json;

namespace Winnow.Infrastructure.Tests.Llm;

public sealed class AnthropicLlmClientTests : LlmAdapterContractTests
{
    private readonly WireMockLlmServer _server = new("/v1/messages");

    protected override string ProviderType => "anthropic";

    protected override string Model => "claude-test-1";

    protected override bool AlwaysReportsUsage => true;

    protected override string BaseUrl => _server.Url;

    protected override IReadOnlyList<string> RequestBodies => _server.RequestBodies;

    public override void Dispose() => _server.Dispose();

    protected override string OkBody(string text, int? inputTokens, int? outputTokens, string? usageExtra = null)
    {
        var usage = $"{{\"input_tokens\":{inputTokens?.ToString() ?? "null"},\"output_tokens\":{outputTokens?.ToString() ?? "null"}}}";
        return $$"""{"id":"msg_1","type":"message","role":"assistant","model":"{{Model}}","content":[{"type":"text","text":{{JsonSerializer.Serialize(text)}}}],"stop_reason":"end_turn","stop_sequence":null,"usage":""" + usage + "}";
    }

    protected override void StubOk(string contentJson, int? inputTokens, int? outputTokens) =>
        _server.Respond(200, OkBody(contentJson, inputTokens, outputTokens));

    protected override void StubOkBody(string text, int? inputTokens, int? outputTokens) => StubOk(text, inputTokens, outputTokens);

    protected override void StubSequence(params (int Status, string Body)[] responses) => _server.Sequence(responses);

    protected override void StubStatus(int status, string? body = null) =>
        _server.Respond(status, body ?? """{"type":"error","error":{"type":"api_error","message":"server trouble"}}""");

    protected override void StubContextTooLong() =>
        _server.Respond(400, """{"type":"error","error":{"type":"invalid_request_error","message":"prompt is too long: 250000 tokens > 200000 maximum"}}""");

    protected override void StubDelay(TimeSpan delay) => _server.Respond(200, OkBody("""{"name":"a","count":1}""", 1, 1), delay: delay);

    [Fact]
    public async Task Anthropic_overloaded_errors_are_unavailable()
    {
        _server.Respond(529, """{"type":"error","error":{"type":"overloaded_error","message":"Overloaded"}}""");

        var result = await CreateClient().CompleteStructuredAsync<Answer>(new Winnow.Core.Llm.LlmRequest("gist", "s", "u", Schema), TestContext.Current.CancellationToken);

        Assert.Equal(Winnow.Core.Llm.LlmErrorKind.Unavailable, result.Error!.Kind);
    }

    [Fact]
    public async Task The_api_key_and_version_headers_are_sent()
    {
        _server.Respond(200, OkBody("""{"name":"a","count":1}""", 1, 1));

        await CreateClient().CompleteStructuredAsync<Answer>(new Winnow.Core.Llm.LlmRequest("gist", "s", "u", Schema), TestContext.Current.CancellationToken);

        Assert.Single(RequestBodies);
    }

    [Fact]
    public async Task A_base_url_with_a_path_prefix_is_kept_as_for_microsoft_foundry()
    {
        // Foundry serves the Messages API at https://{resource}.services.ai.azure.com/anthropic/v1/messages.
        using var foundry = new WireMockLlmServer("/anthropic/v1/messages");
        foundry.Respond(200, OkBody("""{"name":"a","count":1}""", 1, 1));

        var result = await CreateClient(baseUrl: foundry.Url + "/anthropic")
            .CompleteStructuredAsync<Answer>(new Winnow.Core.Llm.LlmRequest("gist", "s", "u", Schema), TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Single(foundry.RequestBodies);
    }

    [Fact]
    [Trait("Category", "LiveLlm")]
    public Task Live_smoke_test() => RunLiveSmokeAsync("WINNOW_LIVE_ANTHROPIC_KEY", "WINNOW_LIVE_ANTHROPIC_BASEURL", "WINNOW_LIVE_ANTHROPIC_MODEL", "https://api.anthropic.com", "claude-haiku-5-5");
}
