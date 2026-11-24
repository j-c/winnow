using System.Diagnostics;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Winnow.Core.Abstractions;
using Winnow.Infrastructure.Configuration;

namespace Winnow.Infrastructure.YouTube;

/// <summary>
/// Logs the <c>yt-dlp</c> version once at startup, so a broken YouTube fix can be traced to the binary in the image.
/// A missing binary is a warning, not a failure: the app still serves the library.
/// Does nothing when another caption source (a test fake) is registered.
/// </summary>
public sealed class YtDlpVersionLogger(
    ICaptionSource captions,
    IOptions<YouTubeOptions> options,
    ILogger<YtDlpVersionLogger> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (captions is not YtDlpCaptionSource)
        {
            return;
        }

        var path = options.Value.YtDlpPath;
        try
        {
            using var process = Process.Start(new ProcessStartInfo(path, "--version")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            })!;
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(options.Value.TimeoutSeconds));
            var version = (await process.StandardOutput.ReadToEndAsync(timeout.Token)).Trim();
            await process.WaitForExitAsync(timeout.Token);
            if (process.ExitCode == 0 && version.Length > 0)
            {
                logger.LogInformation("yt-dlp version {YtDlpVersion}", version);
            }
            else
            {
                logger.LogWarning("yt-dlp at {YtDlpPath} did not report a version (exit code {ExitCode})", path, process.ExitCode);
            }
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or OperationCanceledException or InvalidOperationException)
        {
            logger.LogWarning("yt-dlp could not be run from {YtDlpPath}: {Reason}", path, ex.Message);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
