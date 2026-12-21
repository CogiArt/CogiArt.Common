// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Tests.Architecture;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Outbound;

/// <summary>
/// On the wire, through the real named clients of one service provider (the cached handler of a name is where a cookie store would
/// live): a server that sets a cookie on the first answer never gets it back on the next request of the same client.
/// </summary>
[TestFixture]
public class OutboundCookieTests
{
    private const string CookieAnswer =
        "HTTP/1.1 200 OK\r\nSet-Cookie: trap=1; Path=/\r\nContent-Length: 0\r\nConnection: close\r\n\r\n";
    private const string PlainAnswer = "HTTP/1.1 200 OK\r\nContent-Length: 0\r\nConnection: close\r\n\r\n";
    private const string CookieRequestHeader = "\r\nCookie:";
    private const string FirstPath = "first";
    private const string SecondPath = "second";
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(10);

    private static IEnumerable<string> ClientNames() => OutboundPrimaryHandlerGuardTests.LibraryClientNames;

    [TestCaseSource(nameof(ClientNames))]
    public async Task A_cookie_set_by_a_server_is_not_sent_back(string clientName)
    {
        using var server = new LoopbackHttpServer();
        using var services = OutboundPrimaryHandlerGuardTests.LibraryClients().BuildServiceProvider();
        var factory = services.GetRequiredService<IHttpClientFactory>();
        using var timeout = new CancellationTokenSource(TestTimeout);

        var first = server.ServeAsync(CookieAnswer);
        using (var client = factory.CreateClient(clientName))
        {
            using var response = await client.GetAsync(server.BaseUrl + FirstPath, timeout.Token);
        }

        await first.WaitAsync(TestTimeout);
        var second = server.ServeAsync(PlainAnswer);
        using (var client = factory.CreateClient(clientName))
        {
            using var response = await client.GetAsync(server.BaseUrl + SecondPath, timeout.Token);
        }

        var request = await second.WaitAsync(TestTimeout);
        request.ShouldContain(SecondPath);
        request.ShouldNotContain(CookieRequestHeader, Case.Insensitive);
    }
}
