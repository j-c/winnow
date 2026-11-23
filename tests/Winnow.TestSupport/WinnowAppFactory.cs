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
        ["Llm:Providers:main:Type"] = "openai-compatible",
        ["Llm:Providers:main:BaseUrl"] = "http://llm.invalid/v1",
        ["Llm:Tasks:gist:Provider"] = "main",
        ["Llm:Tasks:gist:Model"] = "test-model",
        ["Llm:Tasks:gist:InputTokenLimit"] = "100000",
    };

    private static readonly Lock SecretsEnvironmentGate = new();
    private string _secretsDirectory = Path.Combine(Path.GetTempPath(), "winnow-no-secrets");

    public WinnowAppFactory()
    {
        _settings["Winnow:DataDirectory"] = _dataDirectory;
    }

    public FakeTimeProvider Time { get; } = new(new DateTimeOffset(2026, 1, 15, 12, 0, 0, TimeSpan.Zero));

    public FakeLlmClient Llm { get; } = new();

    public FakeCaptionSource Captions { get; } = new();

    public CapturedLogs Logs { get; } = new();

    public string DataDirectory => _dataDirectory;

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

    public WinnowAppFactory WithoutSetting(string key)
    {
        _settings.Remove(key);
        return this;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(_settings));
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Time);
            Llm.Time = Time;
            services.RemoveAll<ILlmClient>();
            services.AddSingleton<ILlmClient>(Llm);
            services.RemoveAll<ICaptionSource>();
            services.AddSingleton<ICaptionSource>(Captions);
            services.AddSingleton<ILoggerProvider>(Logs);
        });
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        lock (SecretsEnvironmentGate)
        {
            var previous = Environment.GetEnvironmentVariable("Winnow__SecretsDirectory");
            Environment.SetEnvironmentVariable("Winnow__SecretsDirectory", _secretsDirectory);
            try
            {
                return base.CreateHost(builder);
            }
            finally
            {
                Environment.SetEnvironmentVariable("Winnow__SecretsDirectory", previous);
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
