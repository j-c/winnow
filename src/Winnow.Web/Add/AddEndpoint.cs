using Microsoft.AspNetCore.Http.Features;
using Winnow.Core.Items;
using Winnow.Web.Auth;

namespace Winnow.Web.Add;

/// <summary>
/// <c>/add</c> (008, contracts/adding.md): takes a video from the share menu of a phone, as a form, or from the browser button after a
/// sign-in, as an address. It answers only with redirects, to pages that add nothing when they are loaded again. Without a session it does
/// nothing but lead to the sign-in. What a foreign website sends is never added: the owner sees the link and decides.
/// </summary>
public static class AddEndpoint
{
    private const string Address = "/add";
    private const int MaxLength = 16 * 1024;

    /// <summary>For a form whose length is not said beforehand. Everybody can send one, so it must not cost much.</summary>
    private static readonly FormOptions Limits =
        new() { ValueLengthLimit = MaxLength, ValueCountLimit = 20, KeyLengthLimit = 100, MultipartBodyLengthLimit = MaxLength };

    public static IEndpointRouteBuilder MapAdd(this IEndpointRouteBuilder routes, AuthOptions auth, string? publicBaseUrl)
    {
        var sender = new Sender(publicBaseUrl);
        var hasSignIn = auth.Mode != AuthModes.None;
        routes.MapMethods(
                Address,
                [HttpMethods.Get, HttpMethods.Post],
                (HttpContext context, SubmissionService submissions, CancellationToken ct) => AddAsync(context, sender, hasSignIn, submissions, ct))
            .AllowAnonymous()
            .ExcludeFromDescription();
        return routes;
    }

    private static async Task<IResult> AddAsync(HttpContext context, Sender sender, bool hasSignIn, SubmissionService submissions, CancellationToken ct)
    {
        context.Response.Headers.CacheControl = "no-store";
        if (await ReadAsync(context.Request, ct) is not { } shared)
        {
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        }

        if (shared.FindVideo() is not { } video)
        {
            return SeeOther(context, "/", "novideo", shared.Shown);
        }

        var link = video.WatchUrl();
        var isOwn = sender.IsOwn(context.Request, video);
        var isIn = !hasSignIn || context.User.Identity?.IsAuthenticated == true;
        if (isIn)
        {
            sender.Forget(context);
        }

        if (!isOwn)
        {
            return SeeOther(context, "/", "ask", link);
        }

        if (!isIn)
        {
            sender.Note(context, video);
            return SeeOther(context, AuthenticationSetup.LoginPath, "returnUrl", Address + QueryString.Create("url", link));
        }

        var result = await submissions.SubmitAsync(link, ct);
        return result.Duplicate ? SeeOther(context, $"/items/{result.Item!.Id}") : SeeOther(context, "/", "added", result.Item!.Id);
    }

    /// <summary>The three fields from the address or the form. Something that is no form has none of them. Null when it is too long.</summary>
    private static async Task<SharedText?> ReadAsync(HttpRequest request, CancellationToken ct)
    {
        if (!HttpMethods.IsPost(request.Method))
        {
            return new SharedText(request.Query["title"], request.Query["text"], request.Query["url"]);
        }

        if (!request.HasFormContentType)
        {
            return new SharedText(null, null, null);
        }

        if (request.ContentLength > MaxLength)
        {
            return null;
        }

        try
        {
            var form = await request.ReadFormAsync(Limits, ct);
            return new SharedText(form["title"], form["text"], form["url"]);
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }

    /// <summary>303: whatever was sent, the browser asks for the next page with GET.</summary>
    private static IResult SeeOther(HttpContext context, string path, string? name = null, string value = "")
    {
        context.Response.Headers.Location = path + (name is null ? string.Empty : QueryString.Create(name, value));
        return Results.StatusCode(StatusCodes.Status303SeeOther);
    }
}
