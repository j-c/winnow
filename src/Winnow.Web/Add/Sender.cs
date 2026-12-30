using Winnow.Core.Items;

namespace Winnow.Web.Add;

/// <summary>
/// Who sent a video to <c>/add</c>: the owner, or a website that led the owner's browser there (008, contracts/adding.md, "Who sent it").
/// The browser says where a request comes from, but a sign-in in between makes that wrong in both directions (research R2). So a video of
/// the owner's is noted in a cookie before the sign-in, and only that one is the owner's after it.
/// </summary>
public sealed class Sender(string? publicBaseUrl)
{
    private readonly bool _isSecure = publicBaseUrl?.StartsWith("https://", StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>Browsers take a cookie with <c>__Host-</c> in its name only from this very host, and not from another one of its domain.</summary>
    private string NoteName => _isSecure ? "__Host-winnow.add" : "winnow.add";

    private CookieOptions NoteOptions => new()
    {
        Path = "/",
        HttpOnly = true,
        SameSite = SameSiteMode.Lax,
        Secure = _isSecure,
    };

    public bool IsOwn(HttpRequest request, YouTubeVideoId video)
    {
        if (IsAheadOfTime(request))
        {
            return false;
        }

        var site = request.Headers["Sec-Fetch-Site"].ToString(); // two of them make one that is unknown

        // A foreign website cannot send a form that says "same-origin". An address that says it may have come from one, by way of the sign-in.
        var isOwn = site == "none" || (HttpMethods.IsPost(request.Method) && site == "same-origin");
        return isOwn || request.Cookies[NoteName] == video.Value;
    }

    /// <summary>Keeps in mind that the owner sent this video, until they have signed in.</summary>
    public void Note(HttpContext context, YouTubeVideoId video)
    {
        var options = NoteOptions;
        options.MaxAge = TimeSpan.FromMinutes(15);
        context.Response.Cookies.Append(NoteName, video.ToString(), options);
    }

    /// <summary>The sign-in is over, so the note has served.</summary>
    public void Forget(HttpContext context)
    {
        if (context.Request.Cookies.ContainsKey(NoteName) && !IsAheadOfTime(context.Request))
        {
            context.Response.Cookies.Delete(NoteName, NoteOptions);
        }
    }

    private static bool IsAheadOfTime(HttpRequest request) => request.Headers.ContainsKey("Sec-Purpose");
}
