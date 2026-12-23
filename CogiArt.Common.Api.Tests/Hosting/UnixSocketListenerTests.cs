// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Sockets;
using System.Text;
using CogiArt.Common.Api.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>
/// The Unix socket listener of the server mode on real Kestrel (Windows 10 and later have Unix domain sockets too, so this runs on the
/// build PC; the 0660 file mode is set on Linux only and is not tested here): with <c>UnixSocketPath</c> the API answers on that socket
/// with no client address (which is how the socket counts as the proxy), a configured TCP endpoint next to it stops the start, and a
/// listener added in code next to it is found after the start and stops it too.
/// </summary>
[TestFixture]
public class UnixSocketListenerTests
{
    private const string PingPath = "/ping";
    private const string NoAddress = "no-address";
    private const int ReadBufferBytes = 4096;

    private const string FolderProblemStart = "The folder of the Unix socket";

    private string _folder = null!;
    private string _socket = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = TestSocketFolder.Create(Path.Combine(Path.GetTempPath(), $"kc-{Guid.NewGuid():N}"));
        _socket = Path.Combine(_folder, "api.sock");
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    [Test]
    public async Task The_api_answers_on_the_socket_with_no_client_address()
    {
        await using var host = await ServerModeHost.StartAsync(
            map: app => app.MapGet(PingPath, (HttpContext context) => context.Connection.RemoteIpAddress?.ToString() ?? NoAddress),
            hosting: hosting => hosting.UnixSocketPath = _socket,
            kestrel: true);

        var answer = await SendOverSocketAsync(_socket, $"GET {PingPath} HTTP/1.1\r\nHost: {ServerModeHost.PublicHost}\r\nConnection: close\r\n\r\n");

        answer.ShouldStartWith("HTTP/1.1 200");
        answer.ShouldContain(NoAddress);
    }

    [Test]
    public async Task A_configured_tcp_endpoint_next_to_the_socket_stops_the_start()
    {
        var failure = await Should.ThrowAsync<InvalidOperationException>(() => ServerModeHost.StartAsync(
            hosting: hosting => hosting.UnixSocketPath = _socket,
            configuration: new() { ["Kestrel:Endpoints:Http:Url"] = "http://127.0.0.1:0" },
            kestrel: true));

        failure.Message.ShouldContain(KcHostingConfigurationCheck.MixedListenersProblem);
        failure.Message.ShouldNotContain(FolderProblemStart);
    }

    [Test]
    public async Task A_listener_added_in_code_next_to_the_socket_stops_the_start()
    {
        var failure = await Should.ThrowAsync<InvalidOperationException>(() => ServerModeHost.StartAsync(
            hosting: hosting => hosting.UnixSocketPath = _socket,
            kestrel: true,
            webHost: web => web.ConfigureKestrel(kestrel => kestrel.Listen(System.Net.IPAddress.Loopback, 0))));

        failure.Message.ShouldContain(KcHostingConfigurationCheck.CodeListenerProblem);
        failure.Message.ShouldNotContain(FolderProblemStart);
    }

    [Test]
    public async Task A_socket_added_in_code_next_to_the_proxy_network_stops_the_start()
    {
        var failure = await Should.ThrowAsync<InvalidOperationException>(() => ServerModeHost.StartAsync(
            hosting: hosting => hosting.TrustedProxyNetwork = "172.30.0.0/24",
            configuration: new() { ["urls"] = "http://127.0.0.1:0" },
            kestrel: true,
            webHost: web => web.ConfigureKestrel(kestrel => kestrel.ListenUnixSocket(_socket))));

        failure.Message.ShouldContain(KcHostingConfigurationCheck.CodeListenerProblem);
        failure.Message.ShouldNotContain(FolderProblemStart);
    }
    private static async Task<string> SendOverSocketAsync(string path, string request)
    {
        using var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        await socket.ConnectAsync(new UnixDomainSocketEndPoint(path));
        await socket.SendAsync(Encoding.ASCII.GetBytes(request), SocketFlags.None);
        var answer = new StringBuilder();
        var buffer = new byte[ReadBufferBytes];
        int read;
        while ((read = await socket.ReceiveAsync(buffer, SocketFlags.None)) > 0)
        {
            answer.Append(Encoding.ASCII.GetString(buffer, 0, read));
        }

        return answer.ToString();
    }
}
