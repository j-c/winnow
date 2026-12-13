using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Winnow.Web.Api;

namespace Winnow.Web.Tests.Api;

public sealed class ProblemsTests
{
    public static TheoryData<Func<IResult>, int, string> Cases => new()
    {
        { () => Problems.InvalidUrl(), 400, "invalid_url" },
        { () => Problems.InvalidRequest("bad"), 400, "invalid_request" },
        { () => Problems.Unauthenticated(), 401, "unauthenticated" },
        { () => Problems.CsrfFailed(), 400, "csrf_failed" },
        { () => Problems.NotFound(), 404, "not_found" },
        { () => Problems.NotRetryable(), 409, "not_retryable" },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task Each_problem_has_its_status_and_a_stable_code(Func<IResult> make, int status, string code)
    {
        var context = new DefaultHttpContext { RequestServices = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider() };
        context.Response.Body = new MemoryStream();

        await make().ExecuteAsync(context);

        Assert.Equal(status, context.Response.StatusCode);
        context.Response.Body.Position = 0;
        using var json = await JsonDocument.ParseAsync(context.Response.Body, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(code, json.RootElement.GetProperty("code").GetString());
        Assert.Equal(status, json.RootElement.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrEmpty(json.RootElement.GetProperty("title").GetString()));
        Assert.Equal($"urn:winnow:problem:{code}", json.RootElement.GetProperty("type").GetString());
    }

    [Fact]
    public void Problem_codes_match_the_openapi_contract()
    {
        var yaml = File.ReadAllText(Path.Combine(Winnow.TestSupport.RepoPaths.Root, "specs", "001-youtube-gist", "contracts", "openapi.yaml"));

        foreach (var code in new[] { ProblemCodes.InvalidUrl, ProblemCodes.InvalidRequest, ProblemCodes.Unauthenticated, ProblemCodes.CsrfFailed, ProblemCodes.NotFound, ProblemCodes.NotRetryable })
        {
            Assert.Contains($"- {code} ", yaml);
        }
    }
}
