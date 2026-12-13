using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Winnow.Core.Abstractions;
using Winnow.Infrastructure.Configuration;
using Winnow.Infrastructure.YouTube;
using Winnow.TestSupport;

namespace Winnow.Infrastructure.Tests.YouTube;

public sealed class YtDlpVersionLoggerTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("winnow-ytdlp-version-").FullName;
    private readonly CapturedLogs _logs = new();

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private string Script(string body)
    {
        var path = Path.Combine(_dir, "yt-dlp");
        File.WriteAllText(path, "#!/usr/bin/env bash\n" + body + "\n");
        if (OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("These tests run a shell script and need Linux or macOS.");
        }

        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return path;
    }

    private Task RunAsync(string path, ICaptionSource? captions = null)
    {
        using var factory = LoggerFactory.Create(b => b.AddProvider(_logs));
        var captionSource = captions ?? new YtDlpCaptionSource(Options.Create(new YouTubeOptions()), factory.CreateLogger<YtDlpCaptionSource>());
        var logger = new YtDlpVersionLogger(captionSource, Options.Create(new YouTubeOptions { YtDlpPath = path, TimeoutSeconds = 10 }), factory.CreateLogger<YtDlpVersionLogger>());
        return logger.StartAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task The_version_is_logged_at_startup()
    {
        await RunAsync(Script("echo 2099.01.02"));

        Assert.Contains("yt-dlp version 2099.01.02", _logs.All);
    }

    [Fact]
    public async Task A_missing_binary_is_a_warning_not_a_failure()
    {
        await RunAsync(Path.Combine(_dir, "nope"));

        Assert.Contains(_logs.Entries, e => e.StartsWith("Warning", StringComparison.Ordinal) && e.Contains("could not be run", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_binary_that_fails_is_a_warning()
    {
        await RunAsync(Script("exit 3"));

        Assert.Contains("did not report a version (exit code 3)", _logs.All);
    }

    [Fact]
    public async Task Nothing_runs_when_a_fake_caption_source_is_in_use()
    {
        await RunAsync(Path.Combine(_dir, "nope"), new FakeCaptionSource());

        Assert.Empty(_logs.Entries);
    }

    [Fact]
    public async Task Stopping_does_nothing()
    {
        using var factory = LoggerFactory.Create(_ => { });
        var logger = new YtDlpVersionLogger(new FakeCaptionSource(), Options.Create(new YouTubeOptions()), factory.CreateLogger<YtDlpVersionLogger>());

        await logger.StopAsync(TestContext.Current.CancellationToken);
    }
}
