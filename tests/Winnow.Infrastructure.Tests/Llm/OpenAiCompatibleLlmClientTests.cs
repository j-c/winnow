using System.Text.Json;
using Winnow.Core.Llm;

namespace Winnow.Infrastructure.Tests.Llm;

public sealed class OpenAiCompatibleLlmClientTests : LlmAdapterContractTests
{
    private readonly WireMockLlmServer _server = new("/v1/chat/completions");

    protected override string ProviderType => "openai-compatible";

    protected override string Model => "gpt-test-1";

    protected override string BaseUrl => _server.Url + "/v1";

    protected override IReadOnlyList<string> RequestBodies => _server.RequestBodies;

    public override void Dispose() => _server.Dispose();

    protected override string OkBody(string text, int? inputTokens, int? outputTokens, string? usageExtra = null)
    {
        var usage = inputTokens is null && outputTokens is null
            ? string.Empty
            : $$""","usage":{"prompt_tokens":{{inputTokens}},"completion_tokens":{{outputTokens}},"total_tokens":{{inputTokens + outputTokens}}{{usageExtra}}}""";
        return $$"""{"id":"chatcmpl-1","object":"chat.completion","created":1,"model":"{{Model}}","choices":[{"index":0,"message":{"role":"assistant","content":{{JsonSerializer.Serialize(text)}}},"finish_reason":"stop"}]{{usage}}}""";
    }

    protected override void StubOk(string contentJson, int? inputTokens, int? outputTokens) =>
        _server.Respond(200, OkBody(contentJson, inputTokens, outputTokens));

    protected override void StubOkBody(string text, int? inputTokens, int? outputTokens) => StubOk(text, inputTokens, outputTokens);

    protected override void StubSequence(params (int Status, string Body)[] responses) => _server.Sequence(responses);

    protected override void StubStatus(int status, string? body = null) =>
        _server.Respond(status, body ?? """{"error":{"message":"server trouble","type":"server_error"}}""");

    protected override void StubContextTooLong() =>
        _server.Respond(400, """{"error":{"message":"This model's maximum context length is 8192 tokens. However, your messages resulted in 9000 tokens.","type":"invalid_request_error","code":"context_length_exceeded"}}""");

    protected override void StubDelay(TimeSpan delay) => _server.Respond(200, OkBody("""{"name":"a","count":1}""", 1, 1), delay: delay);

    [Fact]
    public async Task Cost_reported_in_the_response_body_is_recorded()
    {
        _server.Respond(200, OkBody("""{"name":"a","count":1}""", 10, 5, usageExtra: ""","cost":0.00123"""));

        var result = await CreateClient().CompleteStructuredAsync<Answer>(new LlmRequest("gist", "s", "u", Schema), TestContext.Current.CancellationToken);

        Assert.Equal(0.00123m, result.Call.ReportedCost);
        Assert.Equal("USD", result.Call.ReportedCostCurrency);
        Assert.Equal(0.00123m, Recorder.Records.Single().ReportedCost);
    }

    [Fact]
    public async Task Cost_reported_in_the_litellm_header_is_recorded()
    {
        _server.Respond(200, OkBody("""{"name":"a","count":1}""", 10, 5), new Dictionary<string, string> { ["x-litellm-response-cost"] = "0.0034" });

        var result = await CreateClient().CompleteStructuredAsync<Answer>(new LlmRequest("gist", "s", "u", Schema), TestContext.Current.CancellationToken);

        Assert.Equal(0.0034m, result.Call.ReportedCost);
        Assert.Equal("USD", result.Call.ReportedCostCurrency);
    }

    [Fact]
    public async Task A_body_cost_wins_over_the_header()
    {
        _server.Respond(200, OkBody("""{"name":"a","count":1}""", 10, 5, usageExtra: ""","cost":0.5"""), new Dictionary<string, string> { ["x-litellm-response-cost"] = "9" });

        var result = await CreateClient().CompleteStructuredAsync<Answer>(new LlmRequest("gist", "s", "u", Schema), TestContext.Current.CancellationToken);

        Assert.Equal(0.5m, result.Call.ReportedCost);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("-3")]
    public async Task A_cost_header_that_is_not_a_valid_amount_is_ignored(string header)
    {
        _server.Respond(200, OkBody("""{"name":"a","count":1}""", 10, 5), new Dictionary<string, string> { ["x-litellm-response-cost"] = header });

        var result = await CreateClient().CompleteStructuredAsync<Answer>(new LlmRequest("gist", "s", "u", Schema), TestContext.Current.CancellationToken);

        Assert.Null(result.Call.ReportedCost);
    }

    [Fact]
    public async Task A_repaired_call_reports_the_cost_of_the_last_response()
    {
        _server.Sequence((200, OkBody("junk", 1, 1)), (200, OkBody("""{"name":"a","count":1}""", 1, 1, usageExtra: ""","cost":0.02""")));

        var result = await CreateClient().CompleteStructuredAsync<Answer>(new LlmRequest("gist", "s", "u", Schema), TestContext.Current.CancellationToken);

        Assert.Equal(0.02m, result.Call.ReportedCost);
    }

    [Fact]
    public async Task A_microsoft_foundry_v1_base_url_is_used_as_is()
    {
        // Foundry's OpenAI v1 API: https://{resource}.openai.azure.com/openai/v1/ (no api-version, key as a bearer token).
        using var foundry = new WireMockLlmServer("/openai/v1/chat/completions");
        foundry.Respond(200, OkBody("""{"name":"a","count":1}""", 1, 1));

        var result = await CreateClient(baseUrl: foundry.Url + "/openai/v1/")
            .CompleteStructuredAsync<Answer>(new LlmRequest("gist", "s", "u", Schema), TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Single(foundry.RequestBodies);
    }

    [Fact]
    [Trait("Category", "LiveLlm")]
    public Task Live_smoke_test() => RunLiveSmokeAsync("WINNOW_LIVE_OPENAI_KEY", "WINNOW_LIVE_OPENAI_BASEURL", "WINNOW_LIVE_OPENAI_MODEL", "https://api.openai.com/v1", "gpt-4o-mini");

    [Fact]
    public async Task An_answer_that_fits_the_schema_but_cannot_be_read_into_the_type_is_invalid_output()
    {
        _server.Respond(200, OkBody("""{"name":"a","count":99999999999}""", 1, 1)); // an integer, but too big for an int

        var result = await CreateClient().CompleteStructuredAsync<Answer>(new LlmRequest("gist", "s", "u", Schema), TestContext.Current.CancellationToken);

        Assert.Null(result.Value);
        Assert.Equal(LlmErrorKind.InvalidOutput, result.Error!.Kind);
    }
}
