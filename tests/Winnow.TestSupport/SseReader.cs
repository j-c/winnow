using System.Text;
using System.Threading.Channels;

namespace Winnow.TestSupport;

/// <summary>One server-sent event, or a comment line block (heartbeat). <see cref="Name"/> is null for comments.</summary>
public sealed record SseMessage(string? Name, string Data, string? Comment);

/// <summary>
/// Reads <c>text/event-stream</c> from an open HTTP response, one message at a time. Lines are pumped on a
/// background task, so a read that times out never interrupts the underlying stream.
/// </summary>
public sealed class SseReader : IDisposable
{
    private readonly HttpResponseMessage _response;
    private readonly StreamReader _reader;
    private readonly Channel<string?> _lines = Channel.CreateUnbounded<string?>();
    private readonly CancellationTokenSource _stop = new();

    private SseReader(HttpResponseMessage response, Stream stream)
    {
        _response = response;
        _reader = new StreamReader(stream, Encoding.UTF8);
        _ = Task.Run(PumpAsync);
    }

    public HttpResponseMessage Response => _response;

    public static async Task<SseReader> ConnectAsync(HttpClient client, string path, CancellationToken cancellationToken)
    {
        var response = await client.GetAsync(path, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        return new SseReader(response, await response.Content.ReadAsStreamAsync(cancellationToken));
    }

    /// <summary>The next message. Throws <see cref="TimeoutException"/> if none arrives in time.</summary>
    public async Task<SseMessage> ReadAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        var deadline = DateTime.UtcNow + timeout;
        string? name = null;
        string? comment = null;
        var data = new List<string>();
        while (true)
        {
            var line = await NextLineAsync(deadline - DateTime.UtcNow, cancellationToken)
                ?? throw new EndOfStreamException("The event stream ended.");
            if (line.Length == 0)
            {
                if (name is not null || comment is not null || data.Count > 0)
                {
                    return new SseMessage(name, string.Join('\n', data), comment);
                }

                continue;
            }

            if (line.StartsWith(':'))
            {
                comment = line[1..].Trim();
            }
            else if (line.StartsWith("event:", StringComparison.Ordinal))
            {
                name = line[6..].Trim();
            }
            else if (line.StartsWith("data:", StringComparison.Ordinal))
            {
                data.Add(line[5..].TrimStart(' '));
            }
        }
    }

    /// <summary>Reads messages until one matches; others are skipped. Throws <see cref="TimeoutException"/> if none does in time.</summary>
    public async Task<SseMessage> ReadUntilAsync(Func<SseMessage, bool> match, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (true)
        {
            var message = await ReadAsync(deadline - DateTime.UtcNow, cancellationToken);
            if (match(message))
            {
                return message;
            }
        }
    }

    public void Dispose()
    {
        _stop.Cancel();
        _response.Dispose();
        _stop.Dispose();
    }

    private async Task<string?> NextLineAsync(TimeSpan remaining, CancellationToken cancellationToken)
    {
        if (remaining <= TimeSpan.Zero && !_lines.Reader.TryPeek(out _))
        {
            throw new TimeoutException("No event arrived in time.");
        }

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(remaining < TimeSpan.Zero ? TimeSpan.Zero : remaining);
        try
        {
            return await _lines.Reader.ReadAsync(cts.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("No event arrived in time.");
        }
        catch (ChannelClosedException)
        {
            return null;
        }
    }

    private async Task PumpAsync()
    {
        try
        {
            while (await _reader.ReadLineAsync(_stop.Token) is { } line)
            {
                await _lines.Writer.WriteAsync(line);
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException or ObjectDisposedException)
        {
            // The stream was closed from our side or the server went away: end of the stream.
        }
        finally
        {
            _lines.Writer.TryComplete();
        }
    }
}
