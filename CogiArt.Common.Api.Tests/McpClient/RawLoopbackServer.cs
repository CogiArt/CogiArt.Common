// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Sockets;
using System.Text;

namespace CogiArt.Common.Api.Tests.McpClient;

/// <summary>
/// A raw HTTP/1.1 server on a free loopback port that answers every connection with the same bytes: used for answers the SDK host
/// cannot give (a redirect, headers followed by a stalled body). With <see cref="HoldOpen"/> the connection stays open after the answer
/// without another byte until the server is disposed. Counts the requests it read.
/// </summary>
internal sealed class RawLoopbackServer : IAsyncDisposable
{
    private const int ReadBufferBytes = 8192;

    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stop = new();
    private readonly List<TcpClient> _held = [];
    private readonly Lock _gate = new();
    private readonly Task _loop;
    private int _requests;

    internal RawLoopbackServer(string answer, bool holdOpen = false)
    {
        Answer = answer;
        HoldOpen = holdOpen;
        _listener.Start();
        _loop = Task.Run(AcceptAsync);
    }

    internal string Answer { get; }

    internal bool HoldOpen { get; }

    internal int Requests => Volatile.Read(ref _requests);

    internal int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    internal string Url(string path = "/mcp") => $"http://127.0.0.1:{Port}{path}";

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        _listener.Stop();
        lock (_gate)
        {
            _held.ForEach(client => client.Dispose());
        }

        try
        {
            await _loop;
        }
        catch (OperationCanceledException)
        {
        }

        _stop.Dispose();
    }

    private async Task AcceptAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync(_stop.Token);
            }
            catch (Exception exception) when (exception is OperationCanceledException or SocketException or ObjectDisposedException)
            {
                return;
            }

            _ = Task.Run(() => ServeAsync(client));
        }
    }

    private async Task ServeAsync(TcpClient client)
    {
        try
        {
            var stream = client.GetStream();
            var buffer = new byte[ReadBufferBytes];
            await stream.ReadAsync(buffer, _stop.Token);
            Interlocked.Increment(ref _requests);
            await stream.WriteAsync(Encoding.ASCII.GetBytes(Answer), _stop.Token);
            await stream.FlushAsync(_stop.Token);
            if (HoldOpen)
            {
                lock (_gate)
                {
                    _held.Add(client);
                }

                return;
            }
        }
        catch (Exception exception) when (exception is OperationCanceledException or IOException or ObjectDisposedException)
        {
        }

        client.Dispose();
    }
}
