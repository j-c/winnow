using System.Collections.Concurrent;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Winnow.Core.Abstractions;
using Winnow.Core.Llm;
using Winnow.Core.Tags;
using Winnow.Core.Taste;

namespace Winnow.TestSupport;

/// <summary>
/// The whole app, in memory, with its own temporary data directory (a fresh SQLite database per factory),
/// a settable clock, scripted LLM and caption fakes, config overrides and captured logs.
/// Call <c>UseKestrel(0)</c> then <c>StartServer()</c> for a real loopback server (Playwright); the address is <c>ServerAddress</c>.
/// </summary>
public sealed class WinnowAppFactory : WebApplicationFactory<Program>
{
    private readonly string _dataDirectory = Path.Combine(Path.GetTempPath(), "winnow-test-" + Guid.NewGuid().ToString("N"));
    private readonly Dictionary<string, string?> _settings = new()
    {
        ["Auth:Mode"] = "none",
        ["Llm:Providers:main:Type"] = "openai-compatible",
        ["Llm:Providers:main:BaseUrl"] = "http://llm.invalid/v1",
        ["Llm:Tasks:gist:Provider"] = "main",
        ["Llm:Tasks:gist:Model"] = "test-model",
        ["Llm:Tasks:gist:InputTokenLimit"] = "100000",
    };

    private static readonly Lock SecretsEnvironmentGate = new();
    private static readonly Lazy<string> StandIn = new(MakeStandIn);
    private static readonly string BuiltInterface = Path.Combine(RepoPaths.Root, "src", "Winnow.Web", "wwwroot");
    private string? _webRoot;
    private System.Net.IPAddress? _remoteIp;
    private string? _watched;
    private string _secretsDirectory = Path.Combine(Path.GetTempPath(), "winnow-no-secrets");

    /// <summary>
    /// The tests run many hosts at once and each one would hold file watchers, of which Linux allows a user only 128 by default.
    /// No test changes configuration or web files while the app runs.
    /// </summary>
    static WinnowAppFactory()
    {
        Environment.SetEnvironmentVariable("DOTNET_USE_POLLING_FILE_WATCHER", "1");
        Environment.SetEnvironmentVariable("DOTNET_hostBuilder__reloadConfigOnChange", "false");
    }

    public WinnowAppFactory()
    {
        _settings["Winnow:DataDirectory"] = _dataDirectory;
    }

    /// <summary>A script that only the stand-in for the interface has, with a hash in its name like the real one.</summary>
    public const string StandInScript = "/assets/index-StandIn1.js";

    /// <summary>Whether <c>scripts/build-ui.sh</c> has run. Only browser tests need it.</summary>
    public static bool InterfaceIsBuilt => File.Exists(Path.Combine(BuiltInterface, "index.html"));

    public FakeTimeProvider Time { get; } = new(new DateTimeOffset(2026, 1, 15, 12, 0, 0, TimeSpan.Zero));

    public FakeLlmClient Llm { get; } = new();

    public FakeCaptionSource Captions { get; } = new();

    public CapturedLogs Logs { get; } = new();

    public string DataDirectory => _dataDirectory;

    /// <summary>
    /// Cancelled when the app stops. Fakes must use this and never <c>Services</c>: workers start while the host is still being
    /// built, and asking the factory for services at that moment builds a second host on the same database.
    /// </summary>
    public CancellationToken Stopping { get; private set; }

    /// <summary>Base address of the real server, without a trailing slash. Only meaningful after <c>UseKestrel</c> and <c>StartServer</c>.</summary>
    public string ServerAddress => CreateDefaultClient().BaseAddress!.ToString().TrimEnd('/');

    /// <summary>Sets a configuration value (a colon-separated key). Call before the app is first used.</summary>
    public WinnowAppFactory WithSetting(string key, string? value)
    {
        _settings[key] = value;
        return this;
    }

    /// <summary>
    /// Points the app at a directory of secret files (one file per key). Program reads this before test
    /// configuration is applied, so it travels as an environment variable, set only while the host is built.
    /// </summary>
    public WinnowAppFactory WithSecretsDirectory(string directory)
    {
        _secretsDirectory = directory;
        return this;
    }

    /// <summary>Makes every request appear to come from this address (the test server has none), for forwarded-header and rate-limit tests.</summary>
    public WinnowAppFactory WithRemoteIp(string address)
    {
        _remoteIp = System.Net.IPAddress.Parse(address);
        return this;
    }

    /// <summary>What browsers said about where each request to the path of <see cref="WatchOrigins"/> came from, or <c>nothing</c>.</summary>
    public ConcurrentQueue<string> Origins { get; } = new();

    /// <summary>Keeps <c>Sec-Fetch-Site</c> of every request to this path. Playwright does not show that header.</summary>
    public WinnowAppFactory WatchOrigins(string path)
    {
        _watched = path;
        return this;
    }

    /// <summary>Serves the real interface instead of a stand-in that has only its page and its styles.</summary>
    public WinnowAppFactory WithBuiltInterface()
    {
        _webRoot = BuiltInterface;
        return this;
    }

    public WinnowAppFactory WithoutSetting(string key)
    {
        _settings.Remove(key);
        return this;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseWebRoot(_webRoot ?? StandIn.Value);
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(_settings));
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Time);
            Llm.Time = Time;
            services.RemoveAll<ILlmClient>();
            services.AddSingleton<ILlmClient>(Llm);
            services.RemoveAll<SuggestionSettings>();
            services.AddSingleton(sp => new SuggestionSettings([TimeSpan.Zero, TimeSpan.Zero], sp.GetRequiredService<Winnow.Infrastructure.Configuration.WinnowOptions>().RatingLimit)); // the clock stands still in tests
            services.RemoveAll<TagSettings>();
            services.AddSingleton(new TagSettings([TimeSpan.Zero, TimeSpan.Zero]));
            services.RemoveAll<ICaptionSource>();
            services.AddSingleton<ICaptionSource>(Captions);
            services.AddSingleton<ILoggerProvider>(Logs);

            // First in the list, so it runs before the workers start.
            services.Insert(0, ServiceDescriptor.Singleton<IHostedService>(sp =>
            {
                Stopping = sp.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping;
                return new NothingToHost();
            }));
            if (_remoteIp is not null)
            {
                services.AddSingleton<Microsoft.AspNetCore.Hosting.IStartupFilter>(new RemoteIpStartupFilter(_remoteIp));
            }

            if (_watched is not null)
            {
                services.AddSingleton<Microsoft.AspNetCore.Hosting.IStartupFilter>(new OriginsStartupFilter(_watched, Origins));
            }
        });
    }

    /// <summary>The page, its styles and its other files from <c>ui/</c> as they are written, and a script that does nothing.</summary>
    private static string MakeStandIn()
    {
        var source = Path.Combine(RepoPaths.Root, "ui");
        var folder = Path.Combine(AppContext.BaseDirectory, "stand-in-interface");
        Directory.CreateDirectory(Path.Combine(folder, "assets"));
        Directory.CreateDirectory(Path.Combine(folder, "css"));
        File.Copy(Path.Combine(source, "index.html"), Path.Combine(folder, "index.html"), overwrite: true);
        foreach (var file in Directory.GetFiles(Path.Combine(source, "public")))
        {
            File.Copy(file, Path.Combine(folder, Path.GetFileName(file)), overwrite: true);
        }

        File.WriteAllText(Path.Combine(folder, StandInScript.TrimStart('/')), "// Stands in for the interface.\n");
        foreach (var style in Directory.GetFiles(Path.Combine(source, "public", "css")))
        {
            File.Copy(style, Path.Combine(folder, "css", Path.GetFileName(style)), overwrite: true);
        }

        return folder;
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        lock (SecretsEnvironmentGate)
        {
            // Program reads some settings (auth mode, session key, network) before test configuration is applied,
            // so every setting also travels as an environment variable, set only while the host is built.
            var variables = _settings.Where(s => s.Value is not null).ToDictionary(s => s.Key.Replace(":", "__"), s => s.Value);
            variables["Winnow__SecretsDirectory"] = _secretsDirectory;
            var previous = variables.Keys.ToDictionary(k => k, Environment.GetEnvironmentVariable);
            foreach (var (name, value) in variables)
            {
                Environment.SetEnvironmentVariable(name, value);
            }

            try
            {
                return base.CreateHost(builder);
            }
            finally
            {
                foreach (var (name, value) in previous)
                {
                    Environment.SetEnvironmentVariable(name, value);
                }
            }
        }
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            try
            {
                Directory.Delete(_dataDirectory, recursive: true);
            }
            catch (IOException)
            {
                // Best effort: a lingering SQLite handle must not fail the test run.
            }
        }
    }
}

internal sealed class NothingToHost : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

internal sealed class OriginsStartupFilter(string path, ConcurrentQueue<string> origins) : Microsoft.AspNetCore.Hosting.IStartupFilter
{
    public Action<Microsoft.AspNetCore.Builder.IApplicationBuilder> Configure(Action<Microsoft.AspNetCore.Builder.IApplicationBuilder> next) =>
        app =>
        {
            app.Use((context, nextMiddleware) =>
            {
                if (context.Request.Path == path)
                {
                    origins.Enqueue(context.Request.Headers.TryGetValue("Sec-Fetch-Site", out var site) ? site.ToString() : "nothing");
                }

                return nextMiddleware(context);
            });
            next(app);
        };
}

internal sealed class RemoteIpStartupFilter(System.Net.IPAddress address) : Microsoft.AspNetCore.Hosting.IStartupFilter
{
    public Action<Microsoft.AspNetCore.Builder.IApplicationBuilder> Configure(Action<Microsoft.AspNetCore.Builder.IApplicationBuilder> next) =>
        app =>
        {
            app.Use((context, nextMiddleware) =>
            {
                context.Connection.RemoteIpAddress = address;
                return nextMiddleware(context);
            });
            next(app);
        };
}
