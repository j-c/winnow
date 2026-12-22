namespace Winnow.Web.Api;

/// <summary>Stable machine-readable error codes (contracts/openapi.yaml, <c>Problem.code</c>).</summary>
public static class ProblemCodes
{
    public const string InvalidUrl = "invalid_url";
    public const string InvalidRequest = "invalid_request";
    public const string Unauthenticated = "unauthenticated";
    public const string CsrfFailed = "csrf_failed";
    public const string NotFound = "not_found";
    public const string NotRetryable = "not_retryable";
    public const string NotFinished = "not_finished";
    public const string CheckRunning = "check_running";
    public const string NothingRated = "nothing_rated";
}

public static class Problems
{
    public static IResult Create(int status, string code, string title, string? detail = null) =>
        Results.Problem(
            statusCode: status,
            title: title,
            detail: detail,
            type: $"urn:winnow:problem:{code}",
            extensions: new Dictionary<string, object?> { ["code"] = code });

    public static IResult InvalidUrl(string? detail = null) =>
        Create(StatusCodes.Status400BadRequest, ProblemCodes.InvalidUrl, "Not a YouTube video link", detail);

    public static IResult InvalidRequest(string? detail = null) =>
        Create(StatusCodes.Status400BadRequest, ProblemCodes.InvalidRequest, "Invalid request", detail);

    public static IResult Unauthenticated() =>
        Create(StatusCodes.Status401Unauthorized, ProblemCodes.Unauthenticated, "Sign in required");

    public static IResult CsrfFailed() =>
        Create(StatusCodes.Status400BadRequest, ProblemCodes.CsrfFailed, "Missing or invalid antiforgery token");

    public static IResult NotFound() =>
        Create(StatusCodes.Status404NotFound, ProblemCodes.NotFound, "Not found");

    public static IResult NotRetryable() =>
        Create(StatusCodes.Status409Conflict, ProblemCodes.NotRetryable, "Only a failed item can be retried");

    public static IResult NotFinished() =>
        Create(StatusCodes.Status409Conflict, ProblemCodes.NotFinished, "The item is not finished yet");

    public static IResult CheckRunning() =>
        Create(StatusCodes.Status409Conflict, ProblemCodes.CheckRunning, "A check is running already");

    public static IResult NothingRated() =>
        Create(StatusCodes.Status409Conflict, ProblemCodes.NothingRated, "Nothing has been rated yet");
}
