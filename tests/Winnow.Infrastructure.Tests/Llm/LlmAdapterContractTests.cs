using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Winnow.Core.Abstractions;
using Winnow.Core.Ids;
using Winnow.Core.Llm;
using Winnow.Infrastructure.Configuration;
using Winnow.Infrastructure.Llm;
using Winnow.TestSupport;

namespace Winnow.Infrastructure.Tests.Llm;

public sealed record Answer(string Name, int Count);

public sealed class CapturingRecorder : ILlmCallRecorder
{
    public List<LlmCallRecord> Records { get; } = [];

    public Task RecordAsync(LlmCallRecord record, CancellationToken cancellationToken)
    {
        lock (Records)
        {
            Records.Add(record);
        }

        return Task.CompletedTask;
    }
}

/// <summary>
/// What an adapter must do (contracts/llm-port.md), run against a provider that is faked at the HTTP level.
/// Each adapter's test class supplies its wire format; every rule is asserted once here, for all adapters.
/// With <c>WINNOW_LIVE_LLM=1</c> and credentials, the adapter classes also run a live smoke test (Category=LiveLlm).
/// </summary>
public abstract class LlmAdapterContractTests : IDisposable
{
    protected const string ApiKey = "sk-contract-SECRET-0001";
    protected const string Schema = """
        {"type":"object","additionalProperties":false,"required":["name","count"],
         "properties":{"name":{"type":"string","minLength":1},"count":{"type":"integer"}}}
        """;

    private static readonly LlmRequest Request = new("gist", "SYSTEM-PROMPT-TEXT", "USER-CONTENT-TEXT", Schema, ItemId: "item-9");

    protected CapturingRecorder Recorder { get; } = new();

    protected CapturedLogs Logs { get; } = new();

    protected string Provider => "main";

    protected abstract string ProviderType { get; }

    protected abstract string Model { get; }

    /// <summary>True when the provider API cannot omit token counts, so "absent" cannot be tested on the wire.</summary>
    protected virtual bool AlwaysReportsUsage => false;

    /// <summary>Base URL setting for the fake server.</summary>
    protected abstract string BaseUrl { get; }

    protected abstract void StubOk(string contentJson, int? inputTokens, int? outputTokens);

    protected abstract void StubSequence(params (int Status, string Body)[] responses);

    protected abstract void StubStatus(int status, string? body = null);

    protected abstract void StubContextTooLong();

    protected abstract void StubDelay(TimeSpan delay);

    protected abstract void StubOkBody(string text, int? inputTokens, int? outputTokens);

    protected abstract string OkBody(string text, int? inputTokens, int? outputTokens, string? usageExtra = null);

    protected abstract IReadOnlyList<string> RequestBodies { get; }

    public virtual void Dispose()
    {
    }

    protected ILlmClient CreateClient(int timeoutSeconds = 30, string structuredOutput = "native", string? baseUrl = null, string? apiKey = null, string? model = null)
    {
        var options = new LlmOptions();
        options.Providers[Provider] = new LlmProviderOptions { Type = ProviderType, BaseUrl = baseUrl ?? BaseUrl, ApiKey = apiKey ?? ApiKey, TimeoutSeconds = timeoutSeconds };
        options.Tasks["gist"] = new LlmTaskOptions { Provider = Provider, Model = model ?? Model, InputTokenLimit = 100_000, MaxOutputTokens = 777, StructuredOutput = structuredOutput };
        return new RoutingLlmClient(
            new LlmTaskResolver(Options.Create(options)),
            Recorder,
            new UlidGenerator(TimeProvider.System),
            TimeProvider.System,
            LoggerFactory.Create(b => b.AddProvider(Logs).SetMinimumLevel(LogLevel.Trace)));
    }

    private Task<LlmResult<Answer>> Call(ILlmClient client, CancellationToken? token = null) =>
        client.CompleteStructuredAsync<Answer>(Request, token ?? TestContext.Current.CancellationToken);

    [Fact]
    public async Task A_valid_answer_is_parsed_and_recorded()
    {
        StubOk("""{"name":"alpha","count":3}""", 12, 7);

        var result = await Call(CreateClient());

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(new Answer("alpha", 3), result.Value);
        var call = result.Call;
        Assert.Equal("gist", call.Task);
        Assert.Equal(Provider, call.Provider);
        Assert.Equal(Model, call.Model);
        Assert.Equal("item-9", call.ItemId);
        Assert.Equal(12, call.InputTokens);
        Assert.Equal(7, call.OutputTokens);
        Assert.Equal(19, call.TotalTokens);
        Assert.Equal(LlmCallOutcome.Success, call.Outcome);
        Assert.Null(call.ErrorCode);
        Assert.True(call.LatencyMs >= 0);
        Assert.NotEmpty(call.Id);
        Assert.Same(call, Assert.Single(Recorder.Records));
    }

    [Fact]
    public async Task The_model_and_output_limit_come_from_configuration_not_the_caller()
    {
        StubOk("""{"name":"a","count":1}""", 1, 1);

        await Call(CreateClient());

        var body = Assert.Single(RequestBodies);
        using var json = JsonDocument.Parse(body);
        Assert.Equal(Model, json.RootElement.GetProperty("model").GetString());
        Assert.Contains("777", body);
        Assert.Contains("SYSTEM-PROMPT-TEXT", body);
        Assert.Contains("USER-CONTENT-TEXT", body);
    }

    [Fact]
    public async Task Prompt_mode_puts_the_schema_in_the_instructions()
    {
        StubOk("""{"name":"a","count":1}""", 1, 1);

        var result = await Call(CreateClient(structuredOutput: "prompt"));

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Contains("JSON Schema", Assert.Single(RequestBodies));
    }

    [Fact]
    public async Task Native_mode_does_not_repeat_the_schema_in_the_instructions()
    {
        StubOk("""{"name":"a","count":1}""", 1, 1);

        await Call(CreateClient(structuredOutput: "native"));

        Assert.DoesNotContain("that satisfies this JSON Schema", Assert.Single(RequestBodies));
    }

    [Fact]
    public async Task Tokens_are_recorded_only_when_the_provider_returns_them()
    {
        Assert.SkipWhen(AlwaysReportsUsage, "This provider's API always returns token counts.");
        StubOk("""{"name":"a","count":1}""", null, null);

        var result = await Call(CreateClient());

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Null(result.Call.InputTokens);
        Assert.Null(result.Call.OutputTokens);
        Assert.Null(result.Call.TotalTokens);
    }

    [Fact]
    public async Task Cost_is_null_when_the_provider_reports_none()
    {
        StubOk("""{"name":"a","count":1}""", 5, 5);

        var result = await Call(CreateClient());

        Assert.Null(result.Call.ReportedCost);
        Assert.Null(result.Call.ReportedCostCurrency);
    }

    [Fact]
    public async Task A_json_answer_wrapped_in_a_code_fence_is_accepted()
    {
        StubOkBody("```json\n{\"name\":\"fenced\",\"count\":2}\n```", 1, 1);

        var result = await Call(CreateClient());

        Assert.Equal(new Answer("fenced", 2), result.Value);
    }

    [Fact]
    public async Task An_invalid_answer_gets_one_repair_attempt_that_can_succeed()
    {
        StubSequence((200, OkBody("not json at all", 10, 3)), (200, OkBody("""{"name":"fixed","count":4}""", 11, 4)));

        var result = await Call(CreateClient());

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal("fixed", result.Value!.Name);
        Assert.Equal(2, RequestBodies.Count);
        Assert.Contains("not valid", RequestBodies[1]);
        Assert.Equal(21, result.Call.InputTokens);
        Assert.Equal(7, result.Call.OutputTokens);
        Assert.Single(Recorder.Records);
    }

    [Fact]
    public async Task A_schema_violation_is_repaired_the_same_way()
    {
        StubSequence((200, OkBody("""{"name":"a","count":"many"}""", 1, 1)), (200, OkBody("""{"name":"a","count":5}""", 1, 1)));

        var result = await Call(CreateClient());

        Assert.Equal(5, result.Value!.Count);
        Assert.Equal(2, RequestBodies.Count);
    }

    [Fact]
    public async Task An_answer_that_is_still_invalid_after_the_repair_is_invalid_output()
    {
        StubSequence((200, OkBody("nope", 1, 1)), (200, OkBody("""{"name":"","count":1}""", 1, 1)));

        var result = await Call(CreateClient());

        Assert.False(result.IsSuccess);
        Assert.Equal(LlmErrorKind.InvalidOutput, result.Error!.Kind);
        Assert.Equal(2, RequestBodies.Count);
        Assert.Equal(LlmCallOutcome.InvalidOutput, result.Call.Outcome);
        Assert.Equal("InvalidOutput", result.Call.ErrorCode);
        Assert.Single(Recorder.Records);
    }

    [Theory]
    [InlineData(500)]
    [InlineData(503)]
    [InlineData(429)]
    public async Task Server_errors_and_rate_limits_are_unavailable(int status)
    {
        StubStatus(status);

        var result = await Call(CreateClient());

        Assert.Equal(LlmErrorKind.Unavailable, result.Error!.Kind);
        Assert.Equal(LlmCallOutcome.Error, result.Call.Outcome);
        Assert.Equal("Unavailable", result.Call.ErrorCode);
        Assert.Single(Recorder.Records);
        Assert.Single(RequestBodies);
    }

    [Fact]
    public async Task A_context_length_error_is_reported_so_the_caller_can_split_the_input()
    {
        StubContextTooLong();

        var result = await Call(CreateClient());

        Assert.Equal(LlmErrorKind.ContextTooLong, result.Error!.Kind);
        Assert.Single(RequestBodies);
    }

    [Fact]
    public async Task A_rejected_request_is_not_retried_or_treated_as_temporary()
    {
        StubStatus(401, """{"error":{"message":"bad key","type":"authentication_error"},"type":"error"}""");

        var result = await Call(CreateClient());

        Assert.False(result.IsSuccess);
        Assert.NotEqual(LlmErrorKind.Unavailable, result.Error!.Kind);
        Assert.Single(RequestBodies);
    }

    [Fact]
    public async Task A_provider_that_cannot_be_reached_is_unavailable()
    {
        Dispose(); // stop the fake server

        var result = await Call(CreateClient(timeoutSeconds: 5));

        Assert.Equal(LlmErrorKind.Unavailable, result.Error!.Kind);
        Assert.Single(Recorder.Records);
    }

    [Fact]
    public async Task A_slow_provider_times_out_as_unavailable()
    {
        StubDelay(TimeSpan.FromSeconds(10));

        var result = await Call(CreateClient(timeoutSeconds: 1));

        Assert.Equal(LlmErrorKind.Unavailable, result.Error!.Kind);
    }

    [Fact]
    public async Task Cancellation_is_honoured_promptly_and_reported()
    {
        StubDelay(TimeSpan.FromSeconds(10));
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));
        var started = DateTime.UtcNow;

        var result = await Call(CreateClient(), cts.Token);

        Assert.Equal(LlmErrorKind.Cancelled, result.Error!.Kind);
        Assert.True(DateTime.UtcNow - started < TimeSpan.FromSeconds(8));
        Assert.Single(Recorder.Records);
    }

    [Fact]
    public async Task Prompts_content_and_keys_are_never_logged_at_information_or_above()
    {
        StubSequence((200, OkBody("garbage USER-CONTENT-TEXT", 1, 1)), (500, "{}"));
        await Call(CreateClient());
        StubStatus(500);
        await Call(CreateClient());
        StubOk("""{"name":"a","count":1}""", 1, 1);
        await Call(CreateClient());

        var visible = Logs.Entries.Where(e => !e.StartsWith("Trace", StringComparison.Ordinal) && !e.StartsWith("Debug", StringComparison.Ordinal));
        Assert.All(visible, e =>
        {
            Assert.DoesNotContain(ApiKey, e);
            Assert.DoesNotContain("SYSTEM-PROMPT-TEXT", e);
            Assert.DoesNotContain("USER-CONTENT-TEXT", e);
        });
    }

    /// <summary>Runs the happy path against a real provider (never in the default suite).</summary>
    protected async Task RunLiveSmokeAsync(string keyVariable, string baseUrlVariable, string modelVariable, string defaultBaseUrl, string defaultModel)
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable("WINNOW_LIVE_LLM") == "1", "Set WINNOW_LIVE_LLM=1 to run live provider tests.");
        var key = Environment.GetEnvironmentVariable(keyVariable);
        Assert.SkipWhen(string.IsNullOrEmpty(key), $"Set {keyVariable} to run this live test.");
        var client = CreateClient(
            timeoutSeconds: 120,
            baseUrl: Environment.GetEnvironmentVariable(baseUrlVariable) ?? defaultBaseUrl,
            apiKey: key,
            model: Environment.GetEnvironmentVariable(modelVariable) ?? defaultModel);
        var request = new LlmRequest("gist", "Answer with the name 'live' and the count 2.", "Go.", Schema);

        var result = await client.CompleteStructuredAsync<Answer>(request, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.True(result.Call.TotalTokens > 0);
    }

    [Fact]
    public async Task A_schema_with_an_id_can_be_used_for_more_than_one_call()
    {
        // The real gist schema has an $id, which JsonSchema.Net registers globally unless told otherwise.
        var schema = Schema.Replace("{\"type\":\"object\",\"additional", $"{{\"$id\":\"https://winnow.example.com/schemas/{Guid.NewGuid()}.json\",\"type\":\"object\",\"additional", StringComparison.Ordinal);
        Assert.Contains("$id", schema);
        StubOk("""{"name":"a","count":1}""", 1, 1);
        var client = CreateClient();

        for (var i = 0; i < 2; i++)
        {
            var result = await client.CompleteStructuredAsync<Answer>(Request with { OutputSchemaJson = schema }, TestContext.Current.CancellationToken);
            Assert.True(result.IsSuccess, result.Error?.Message);
        }
    }

    [Fact]
    public async Task An_unconfigured_task_is_a_configuration_error_not_a_provider_error()
    {
        var client = CreateClient();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            client.CompleteStructuredAsync<Answer>(Request with { Task = "nonsense" }, TestContext.Current.CancellationToken));
    }
}
