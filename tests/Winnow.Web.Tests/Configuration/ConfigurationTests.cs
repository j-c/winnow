using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Winnow.Core.Llm;
using Winnow.Infrastructure.Configuration;
using Winnow.Infrastructure.Persistence;
using Winnow.TestSupport;
using Winnow.Web.Configuration;

namespace Winnow.Web.Tests.Configuration;

public sealed class ConfigurationTests : IDisposable
{
    private const string SecretKey = "sk-test-SECRET-1234567890";
    private readonly string _secrets = Path.Combine(Path.GetTempPath(), "winnow-secrets-" + Guid.NewGuid().ToString("N"));

    public ConfigurationTests() => Directory.CreateDirectory(_secrets);

    public void Dispose() => Directory.Delete(_secrets, recursive: true);

    private void WriteSecret(string name, string value) => File.WriteAllText(Path.Combine(_secrets, name), value);

    [Fact]
    public void Secret_files_override_environment_and_appsettings()
    {
        WriteSecret("Llm__Providers__main__ApiKey", "from-file");
        var appsettings = Path.Combine(_secrets, "..", "winnow-appsettings-" + Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(appsettings, """{ "Llm": { "Providers": { "main": { "ApiKey": "from-json", "BaseUrl": "http://json/v1" } } } }""");
        try
        {
            var config = new ConfigurationBuilder()
                .AddJsonFile(appsettings)
                .AddInMemoryCollection(new Dictionary<string, string?> { ["Llm:Providers:main:ApiKey"] = "from-env" })
                .AddWinnowSecrets(_secrets)
                .Build();

            Assert.Equal("from-file", config["Llm:Providers:main:ApiKey"]);
            Assert.Equal("http://json/v1", config["Llm:Providers:main:BaseUrl"]);
        }
        finally
        {
            File.Delete(appsettings);
        }
    }

    [Fact]
    public void A_missing_secrets_directory_is_not_an_error()
    {
        var config = new ConfigurationBuilder().AddWinnowSecrets(Path.Combine(_secrets, "does-not-exist")).Build();

        Assert.Empty(config.AsEnumerable());
    }

    [Fact]
    public void The_running_app_reads_secret_files()
    {
        WriteSecret("Llm__Providers__main__ApiKey", SecretKey);
        using var app = new WinnowAppFactory().WithSecretsDirectory(_secrets);

        var llm = app.Services.GetRequiredService<IOptions<LlmOptions>>().Value;

        Assert.Equal(SecretKey, llm.Providers["main"].ApiKey);
    }

    [Theory]
    [InlineData("Database:Provider", "oracle", "Database:Provider")]
    [InlineData("Database:SqliteJournalMode", "turbo", "Database:SqliteJournalMode")]
    [InlineData("Winnow:Workers", "0", "Winnow:Workers")]
    [InlineData("Winnow:PublicBaseUrl", "not a url", "Winnow:PublicBaseUrl")]
    [InlineData("Llm:Providers:main:Type", "cobol", "Llm:Providers:main:Type")]
    [InlineData("Llm:Providers:main:TimeoutSeconds", "0", "Llm:Providers:main:TimeoutSeconds")]
    [InlineData("Llm:Tasks:gist:Provider", "nope", "Llm:Tasks:gist:Provider")]
    [InlineData("Llm:Tasks:gist:InputTokenLimit", "0", "Llm:Tasks:gist:InputTokenLimit")]
    [InlineData("Llm:Tasks:gist:StructuredOutput", "magic", "Llm:Tasks:gist:StructuredOutput")]
    [InlineData("Llm:CharsPerToken", "0", "Llm:CharsPerToken")]
    [InlineData("YouTube:TimeoutSeconds", "0", "YouTube:TimeoutSeconds")]
    [InlineData("YouTube:YtDlpPath", "", "YouTube:YtDlpPath")]
    [InlineData("Winnow:DataDirectory", "", "Winnow:DataDirectory")]
    [InlineData("Winnow:GistLanguage", "", "Winnow:GistLanguage")]
    [InlineData("Winnow:TimestampToleranceSeconds", "-1", "Winnow:TimestampToleranceSeconds")]
    [InlineData("Winnow:EventHeartbeatSeconds", "0", "Winnow:EventHeartbeatSeconds")]
    [InlineData("Winnow:MinimumSpokenWords", "-1", "Winnow:MinimumSpokenWords")]
    [InlineData("Winnow:LeaseMinutes", "0", "Winnow:LeaseMinutes")]
    [InlineData("Llm:Tasks:gist:Model", "", "Llm:Tasks:gist:Model")]
    [InlineData("Llm:Tasks:gist:MaxOutputTokens", "0", "Llm:Tasks:gist:MaxOutputTokens")]
    [InlineData("Winnow:RatingLimit", "0", "Winnow:RatingLimit")]
    [InlineData("Winnow:RatingLimit", "101", "Winnow:RatingLimit")]
    [InlineData("Winnow:WatchedAfterSeconds", "-1", "Winnow:WatchedAfterSeconds must be from 0 to 3600.")]
    [InlineData("Winnow:WatchedAfterSeconds", "3601", "Winnow:WatchedAfterSeconds must be from 0 to 3600.")]
    [InlineData("Winnow:WatchedAfterSeconds", "soon", "Winnow:WatchedAfterSeconds")]
    public void An_invalid_setting_fails_startup_and_names_the_key(string key, string value, string expectedInMessage)
    {
        using var app = new WinnowAppFactory().WithSetting(key, value);

        var ex = Assert.ThrowsAny<Exception>(() => app.CreateClient());

        Assert.Contains(expectedInMessage, Flatten(ex));
    }

    [Theory]
    [InlineData(null, 3)]
    [InlineData("0", 0)]
    [InlineData("3600", 3600)]
    public void A_video_counts_as_watched_after_as_many_seconds_as_the_deployer_wants(string? value, int expected)
    {
        using var app = value is null ? new WinnowAppFactory() : new WinnowAppFactory().WithSetting("Winnow:WatchedAfterSeconds", value);

        Assert.Equal(expected, app.Services.GetRequiredService<IOptions<WinnowOptions>>().Value.WatchedAfterSeconds);
    }

    [Fact]
    public void Postgres_without_a_connection_string_fails_startup()
    {
        using var app = new WinnowAppFactory().WithSetting("Database:Provider", "postgres");

        var ex = Assert.ThrowsAny<Exception>(() => app.CreateClient());

        Assert.Contains("Database:ConnectionString", Flatten(ex));
    }

    [Fact]
    public void A_missing_gist_task_fails_startup()
    {
        using var app = new WinnowAppFactory()
            .WithoutSetting("Llm:Tasks:gist:Provider")
            .WithoutSetting("Llm:Tasks:gist:Model")
            .WithoutSetting("Llm:Tasks:gist:InputTokenLimit");

        var ex = Assert.ThrowsAny<Exception>(() => app.CreateClient());

        Assert.Contains("Llm:Tasks:gist", Flatten(ex));
    }

    [Fact]
    public void Tags_are_made_by_the_task_of_the_gist_unless_they_have_one_of_their_own()
    {
        using var app = new WinnowAppFactory();
        using var own = new WinnowAppFactory()
            .WithSetting("Llm:Tasks:tags:Provider", "main")
            .WithSetting("Llm:Tasks:tags:Model", "small-model")
            .WithSetting("Llm:Tasks:tags:InputTokenLimit", "9000");

        Assert.Equal(TaskOf(app, "gist"), TaskOf(app, "tags"));
        Assert.Equal(("small-model", 9000), (TaskOf(own, "tags").Model, TaskOf(own, "tags").InputTokenLimit));
        Assert.NotEqual("small-model", TaskOf(own, "gist").Model);

        static LlmTaskInfo TaskOf(WinnowAppFactory app, string task) => app.Services.GetRequiredService<ILlmTaskCatalog>().Get(task);
    }

    [Fact]
    public void An_openai_compatible_provider_without_a_base_url_fails_startup()
    {
        using var app = new WinnowAppFactory().WithoutSetting("Llm:Providers:main:BaseUrl");

        var ex = Assert.ThrowsAny<Exception>(() => app.CreateClient());

        Assert.Contains("Llm:Providers:main:BaseUrl", Flatten(ex));
    }

    [Fact]
    public void Secret_values_never_appear_in_logs_or_exception_text()
    {
        WriteSecret("Llm__Providers__main__ApiKey", SecretKey);
        WriteSecret("Database__ConnectionString", "Host=db;Password=" + SecretKey);
        using var app = new WinnowAppFactory()
            .WithSecretsDirectory(_secrets)
            .WithSetting("YouTube:TimeoutSeconds", "0"); // force a startup failure that reports on the options

        var ex = Assert.ThrowsAny<Exception>(() => app.CreateClient());

        Assert.DoesNotContain(SecretKey, Flatten(ex));
        Assert.DoesNotContain(SecretKey, app.Logs.All);
    }

    [Fact]
    public async Task Secret_values_do_not_appear_in_logs_while_running()
    {
        WriteSecret("Llm__Providers__main__ApiKey", SecretKey);
        using var app = new WinnowAppFactory().WithSecretsDirectory(_secrets);
        using var client = app.CreateClient();

        await client.GetAsync("/healthz", TestContext.Current.CancellationToken);

        Assert.DoesNotContain(SecretKey, app.Logs.All);
    }

    [Fact]
    public void Options_redact_secrets_in_ToString()
    {
        var llm = new LlmOptions();
        llm.Providers["main"] = new LlmProviderOptions { Type = "anthropic", ApiKey = SecretKey };
        var database = new DatabaseOptions { Provider = "postgres", ConnectionString = "Host=db;Password=" + SecretKey };

        Assert.DoesNotContain(SecretKey, llm.ToString());
        Assert.DoesNotContain(SecretKey, llm.Providers["main"].ToString());
        Assert.DoesNotContain(SecretKey, database.ToString());
        Assert.Contains("***", llm.Providers["main"].ToString());
        Assert.Contains("***", database.ToString());
        Assert.Contains("(none)", new DatabaseOptions().ToString());
        Assert.Contains("(none)", new LlmProviderOptions().ToString());
    }

    private static string Flatten(Exception ex)
    {
        var parts = new List<string>();
        for (Exception? e = ex; e is not null; e = e.InnerException)
        {
            parts.Add(e is OptionsValidationException ov ? string.Join("; ", ov.Failures) : e.Message);
        }

        return string.Join(" | ", parts);
    }
}
