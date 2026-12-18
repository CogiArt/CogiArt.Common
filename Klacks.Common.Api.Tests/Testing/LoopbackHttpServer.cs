// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Klacks.Common.Api.Tests.Testing;

/// <summary>
/// A raw HTTP/1.1 server on the loopback address for wire tests: each <see cref="ServeAsync"/> accepts one connection, reads the
/// request head (and a body with a <c>Content-Length</c>), writes the given answer and then closes the connection, or, when asked to
/// hold it, keeps it open without sending another byte until the server is disposed (a server that sent its headers and then stalls).
/// </summary>
internal sealed class LoopbackHttpServer : IDisposable
{
    private const int ReadBufferBytes = 4096;
    private const string HeaderEnd = "\r\n\r\n";
    private const string ContentLengthHeader = "content-length:";

    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly List<TcpClient> _held = [];
    private readonly Lock _gate = new();

    internal LoopbackHttpServer() => _listener.Start();

    internal string BaseUrl => $"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}/";

    /// <param name="answer">The raw bytes of the answer (status line, headers and whatever body is sent)</param>
    /// <param name="holdOpen">True: keep the connection open after the answer, so the client waits for more of the body</param>
    /// <returns>The request as text (head and the body read)</returns>
    internal async Task<string> ServeAsync(string answer, bool holdOpen = false)
    {
        var accepted = await _listener.AcceptTcpClientAsync();
        try
        {
            var stream = accepted.GetStream();
            var request = await ReadRequestAsync(stream);
            await stream.WriteAsync(Encoding.ASCII.GetBytes(answer));
            await stream.FlushAsync();
            if (holdOpen)
            {
                lock (_gate)
                {
                    _held.Add(accepted);
                }

                accepted = null;
            }

            return request;
        }
        finally
        {
            accepted?.Dispose();
        }
    }

    public void Dispose()
    {
        _listener.Stop();
        lock (_gate)
        {
            foreach (var client in _held)
            {
                client.Dispose();
            }

            _held.Clear();
        }
    }

    private static async Task<string> ReadRequestAsync(NetworkStream stream)
    {
        var received = new StringBuilder();
        var buffer = new byte[ReadBufferBytes];
        int headEnd;
        while ((headEnd = received.ToString().IndexOf(HeaderEnd, StringComparison.Ordinal)) < 0)
        {
            var read = await stream.ReadAsync(buffer);
            if (read == 0)
            {
                return received.ToString();
            }

            received.Append(Encoding.ASCII.GetString(buffer, 0, read));
        }

        var expected = headEnd + HeaderEnd.Length + ContentLength(received.ToString()[..headEnd]);
        while (received.Length < expected)
        {
            var read = await stream.ReadAsync(buffer);
            if (read == 0)
            {
                break;
            }

            received.Append(Encoding.ASCII.GetString(buffer, 0, read));
        }

        return received.ToString();
    }

    private static int ContentLength(string head) =>
        head.Split("\r\n")
            .Where(line => line.StartsWith(ContentLengthHeader, StringComparison.OrdinalIgnoreCase))
            .Select(line => int.Parse(line[ContentLengthHeader.Length..].Trim(), System.Globalization.CultureInfo.InvariantCulture))
            .FirstOrDefault();
}
