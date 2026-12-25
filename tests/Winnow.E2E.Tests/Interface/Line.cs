using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Winnow.E2E.Tests.Interface;

/// <summary>
/// The line between a browser and Winnow. A test can cut it, let it go silent, or have a proxy in it answer that Winnow is not there. What
/// a browser offers for this does not touch a stream that is already open.
/// </summary>
public sealed class Line : IDisposable
{
    private enum State
    {
        Good,
        Cut,
        BadGateway,
    }

    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly ConcurrentDictionary<Guid, Connection> _connections = new();
    private volatile Uri? _server;
    private volatile State _state = State.Good;

    public Line()
    {
        _listener.Start();
        Address = $"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}";
        _ = AcceptAsync();
    }

    public string Address { get; }

    /// <summary>The address of the line can be known before there is a server at its other end.</summary>
    public Line To(string server)
    {
        _server = new Uri(server);
        return this;
    }

    /// <summary>Ends all connections and lets no new one through.</summary>
    public void Cut() => Change(State.Cut);

    /// <summary>Ends all connections, and answers like a proxy that does not find Winnow.</summary>
    public void AnswerBadGateway() => Change(State.BadGateway);

    public void Mend() => _state = State.Good;

    /// <summary>
    /// The connections of now look open, but nothing comes through them any more. Whoever sends something through one learns that it is gone.
    /// New ones work.
    /// </summary>
    public void GoSilent()
    {
        foreach (var connection in _connections.Values)
        {
            connection.IsSilent = true;
        }
    }

    public void Dispose()
    {
        _listener.Dispose();
        Change(State.Cut);
    }

    private void Change(State state)
    {
        _state = state;
        foreach (var connection in _connections.Values)
        {
            connection.Dispose();
        }
    }

    private async Task AcceptAsync()
    {
        try
        {
            while (true)
            {
                _ = ServeAsync(await _listener.AcceptTcpClientAsync());
            }
        }
        catch (Exception e) when (e is ObjectDisposedException or SocketException)
        {
            // The test is over.
        }
    }

    private async Task ServeAsync(TcpClient browser)
    {
        var id = Guid.NewGuid();
        using var connection = new Connection(browser, new TcpClient());
        _connections[id] = connection;
        try
        {
            if (_state == State.BadGateway)
            {
                await browser.GetStream().ReadAtLeastAsync(new byte[1], 1);
                await browser.GetStream().WriteAsync(Encoding.ASCII.GetBytes(
                    "HTTP/1.1 502 Bad Gateway\r\nContent-Type: text/html\r\nContent-Length: 11\r\nConnection: close\r\n\r\nBad Gateway"));
                browser.Client.Shutdown(SocketShutdown.Send);
                await browser.GetStream().CopyToAsync(Stream.Null);
            }
            else if (_state == State.Good && _server is { } server)
            {
                await connection.Server.ConnectAsync(server.Host, server.Port);
                await Task.WhenAny(
                    connection.PassAsync(browser, connection.Server),
                    connection.PassAsync(connection.Server, browser));
            }
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException or SocketException or InvalidOperationException)
        {
            // One side is gone.
        }
        finally
        {
            _connections.TryRemove(id, out _);
        }
    }

    private sealed class Connection(TcpClient browser, TcpClient server) : IDisposable
    {
        private volatile bool _isSilent;

        public TcpClient Server => server;

        public bool IsSilent
        {
            get => _isSilent;
            set => _isSilent = value;
        }

        public async Task PassAsync(TcpClient from, TcpClient to)
        {
            var buffer = new byte[16 * 1024];
            int count;
            while ((count = await from.GetStream().ReadAsync(buffer)) > 0)
            {
                if (!IsSilent)
                {
                    await to.GetStream().WriteAsync(buffer.AsMemory(0, count));
                }
                else if (from == browser)
                {
                    return;
                }
            }
        }

        public void Dispose()
        {
            browser.Dispose();
            server.Dispose();
        }
    }
}
