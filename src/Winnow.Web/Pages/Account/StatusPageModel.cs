using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Winnow.Web.Pages.Account;

/// <summary>Model for the small static account pages (access denied, sign-in problem, signed out); open to everyone.</summary>
[AllowAnonymous]
public sealed class StatusPageModel : PageModel;
