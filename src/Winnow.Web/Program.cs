using Microsoft.Extensions.Options;
using Winnow.Infrastructure;
using Winnow.Infrastructure.Configuration;
using Winnow.Infrastructure.Persistence;
using Winnow.Web;
using Winnow.Web.Add;
using Winnow.Web.Api;
using Winnow.Web.Auth;
using Winnow.Web.Commands;
using Winnow.Web.Configuration;
using Winnow.Web.Events;
using Winnow.Web.Network;

if (CommandLine.IsCommand(args))
{
    return CommandLine.Run(args, Console.Out, Console.Error, CommandLine.ReadPasswordFromConsole);
}

var builder = WebApplication.CreateBuilder(args);

// Layers: appsettings -> environment -> secret files (last wins).
builder.Configuration.AddWinnowSecrets(builder.Configuration["Winnow:SecretsDirectory"]);

builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole();

// Auth, session key and network settings are read once here: they decide which services and middleware exist.
var auth = builder.Configuration.GetSection(AuthOptions.SectionName).Get<AuthOptions>() ?? new AuthOptions();
var network = builder.Configuration.GetSection(NetworkOptions.SectionName).Get<NetworkOptions>() ?? new NetworkOptions();
var publicBaseUrl = builder.Configuration["Winnow:PublicBaseUrl"];
var dataDirectory = builder.Configuration["Winnow:DataDirectory"] ?? "/data";
var sessionKey = builder.Configuration[DataProtectionSetup.KeyName];
var startupErrors = AuthOptionsValidator.Validate(auth, publicBaseUrl)
    .Concat(network.Validate())
    .Concat(DataProtectionSetup.Validate(sessionKey) is { } keyError ? [keyError] : [])
    .ToList();
if (startupErrors.Count > 0)
{
    throw new OptionsValidationException(Options.DefaultName, typeof(AuthOptions), startupErrors);
}

builder.Services.AddWinnowAuth(auth, publicBaseUrl);
builder.Services.AddWinnowAntiforgery();
builder.Services.AddSingleton<LoginAttempts>();
builder.Services.AddWinnowDataProtection(sessionKey, dataDirectory);
builder.Services.AddWinnowPersistence(builder.Configuration);
builder.Services.AddWinnowIntegrationOptions(builder.Configuration);
builder.Services.AddProblemDetails();
builder.Services.AddWinnowOpenApi();
builder.Services.AddSingleton<InterfaceVersion>();
builder.Services.AddSingleton(sp => Build.From(sp.GetRequiredService<IConfiguration>()));
builder.Services.AddWinnowProcessing();
builder.Services.AddSingleton<ItemViewLoader>();
builder.Services.AddSingleton<RatingsPageLoader>();
builder.Services.AddSingleton<CheckViewLoader>();
builder.Services.AddSingleton<LiveEvents>();
builder.Services.AddRazorPages();

var app = builder.Build();

await app.Services.InitializeDatabaseAsync();

app.Logger.LogInformation("{SessionKey}", DataProtectionSetup.Describe(sessionKey, dataDirectory));
if (auth.Mode == AuthModes.None)
{
    app.Logger.LogWarning("Auth:Mode is 'none': everyone who can reach this instance can use it. Only do this behind something else that protects it.");
}

app.UseWinnowForwardedHeaders(network);
app.UseSecurityPolicy();
app.UseApiAnswerHeaders();
app.UseStatusCodePages();
app.UseInterfaceFiles();
app.UseWinnowAuth(auth);
app.UseApiAntiforgery();
app.MapHealth();
app.MapSession();
app.MapLiveEvents();
app.MapItemsApi();
app.MapSearchApi();
app.MapTaste();
app.MapUnknownApiAddresses();
app.MapOpenApi("/openapi/v1.json");
app.MapRazorPages();
app.MapAdd(auth, publicBaseUrl);
app.MapButtonDownload();
app.MapInterface();
await app.RunAsync();
return 0;

public partial class Program;
