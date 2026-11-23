using Winnow.Infrastructure;
using Winnow.Infrastructure.Configuration;
using Winnow.Infrastructure.Persistence;
using Winnow.Web.Api;
using Winnow.Web.Configuration;
using Winnow.Web.Events;
using Winnow.Web.Rendering;

var builder = WebApplication.CreateBuilder(args);

// Layers: appsettings -> environment -> secret files (last wins).
builder.Configuration.AddWinnowSecrets(builder.Configuration["Winnow:SecretsDirectory"]);

builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole();

builder.Services.AddWinnowPersistence(builder.Configuration);
builder.Services.AddWinnowIntegrationOptions(builder.Configuration);
builder.Services.AddProblemDetails();
builder.Services.AddWinnowProcessing();
builder.Services.AddSingleton<FragmentRenderer>();
builder.Services.AddSingleton<ItemViewLoader>();
builder.Services.AddRazorPages();

var app = builder.Build();

await app.Services.InitializeDatabaseAsync();

app.UseStatusCodePages();
app.UseStaticFiles();
app.MapHealth();
app.MapEvents();
app.MapItemFragments();
app.MapRazorPages();
await app.RunAsync();

public partial class Program;
