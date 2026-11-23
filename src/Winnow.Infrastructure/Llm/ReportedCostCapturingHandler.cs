namespace Winnow.Infrastructure.Llm;

/// <summary>
/// Reads the provider-reported cost from a response (body or header) and hands it to <see cref="ReportedCostCapture"/>.
/// Reads only what is there: when nothing is reported, nothing is recorded.
/// </summary>
public sealed class ReportedCostCapturingHandler : DelegatingHandler
{
    private const string LiteLlmCostHeader = "x-litellm-response-cost";

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var response = await base.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return response;
        }

        string? header = response.Headers.TryGetValues(LiteLlmCostHeader, out var values) ? values.FirstOrDefault() : null;
        string? body = null;
        if (response.Content.Headers.ContentType?.MediaType?.Contains("json", StringComparison.OrdinalIgnoreCase) == true)
        {
            await response.Content.LoadIntoBufferAsync(cancellationToken);
            body = await response.Content.ReadAsStringAsync(cancellationToken);
        }

        ReportedCostCapture.ReadFrom(body, header);
        return response;
    }
}
