using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Winnow.Core.Ids;
using Winnow.Core.Llm;
using Winnow.Infrastructure.Configuration;
using Winnow.Infrastructure.Llm;

namespace Winnow.Infrastructure.Tests.Llm;

public sealed class RoutingLlmClientTests
{
    private static RoutingLlmClient Client(string providerType)
    {
        var options = new LlmOptions();
        options.Providers["main"] = new LlmProviderOptions { Type = providerType, BaseUrl = "http://llm.invalid/v1" };
        options.Tasks["gist"] = new LlmTaskOptions { Provider = "main", Model = "m", InputTokenLimit = 1000, MaxOutputTokens = 100 };
        return new RoutingLlmClient(new LlmTaskResolver(Options.Create(options)), new CapturingRecorder(), new UlidGenerator(TimeProvider.System), TimeProvider.System, NullLoggerFactory.Instance);
    }

    [Fact]
    public async Task A_provider_type_the_app_does_not_know_is_an_error_even_if_validation_was_skipped()
    {
        using var client = Client("cobol");

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            client.CompleteStructuredAsync<object>(new LlmRequest("gist", "s", "u", """{"type":"object"}"""), TestContext.Current.CancellationToken));

        Assert.Contains("cobol", ex.Message);
    }

    [Fact]
    public void Disposing_a_client_that_never_made_a_call_is_fine() => Client("openai-compatible").Dispose();
}
