using System.Net;
using Winnow.Infrastructure.Llm;

namespace Winnow.Infrastructure.Tests.Llm;

/// <summary>What providers and proxies report about cost is stored as reported; anything unusable is ignored, never guessed (FR-018).</summary>
public sealed class ReportedCostCaptureTests
{
    [Theory]
    [InlineData("""{"usage":{"cost":0.5}}""", null, 0.5)]
    [InlineData(null, "0.25", 0.25)]
    [InlineData("", "0.25", 0.25)]
    [InlineData("this is not json", "0.75", 0.75)]
    [InlineData("""{"usage":{"total_tokens":5}}""", "1.5", 1.5)]
    [InlineData("""{"usage":{"cost":"cheap"}}""", "2", 2)]
    [InlineData("""{"usage":{"cost":-1}}""", "3", 3)]
    [InlineData("""["not","an","object"]""", "4", 4)]
    [InlineData("""{"usage":"none"}""", "5", 5)]
    [InlineData("""{"usage":{"cost":0.5}}""", "9", 0.5)]
    public void The_body_cost_is_used_first_then_the_header(string? body, string? header, double expected)
    {
        using var scope = ReportedCostCapture.Begin();

        ReportedCostCapture.ReadFrom(body, header);

        Assert.Equal((decimal)expected, scope.Holder.Cost);
        Assert.Equal("USD", scope.Holder.Currency);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", "")]
    [InlineData("{}", "not a number")]
    [InlineData("""{"usage":{"cost":-2}}""", "-1")]
    public void Nothing_usable_means_no_cost(string? body, string? header)
    {
        using var scope = ReportedCostCapture.Begin();

        ReportedCostCapture.ReadFrom(body, header);

        Assert.Null(scope.Holder.Cost);
        Assert.Null(scope.Holder.Currency);
    }

    [Fact]
    public void A_cost_reported_outside_a_call_is_dropped()
    {
        Assert.Null(Record.Exception(() => ReportedCostCapture.ReadFrom("""{"usage":{"cost":1}}""", null)));
    }

    [Fact]
    public void The_status_comes_from_the_http_exception_the_sdk_property_or_an_inner_exception()
    {
        Assert.Equal(503, StructuredLlmClient.StatusOf(new HttpRequestException("x", null, HttpStatusCode.ServiceUnavailable)));
        Assert.Equal(429, StructuredLlmClient.StatusOf(new WithStatus(429)));
        Assert.Equal(401, StructuredLlmClient.StatusOf(new WithStatusCode(HttpStatusCode.Unauthorized)));
        Assert.Equal(500, StructuredLlmClient.StatusOf(new InvalidOperationException("wrapper", new WithStatus(500))));
        Assert.Null(StructuredLlmClient.StatusOf(new WithTextStatus("OK")));
        Assert.Null(StructuredLlmClient.StatusOf(new InvalidOperationException("no status here")));
    }

    private sealed class WithStatus(int status) : Exception("sdk")
    {
        public int Status { get; } = status;
    }

    private sealed class WithStatusCode(HttpStatusCode code) : Exception("sdk")
    {
        public HttpStatusCode StatusCode { get; } = code;
    }

    private sealed class WithTextStatus(string status) : Exception("sdk")
    {
        public string Status { get; } = status;
    }
}
