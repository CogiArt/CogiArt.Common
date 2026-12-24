// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Sockets;
using CogiArt.Common.Api.AppLink.Linked;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink;

/// <summary>The real socket of the client that stays on this machine.</summary>
[TestFixture]
public class AppLinkThisMachineDialerTests
{
    private const string Host = "house.example.test";

    [TestCase("::1", null, true)]
    [TestCase("127.0.0.1", "::1", true)]
    [TestCase("2001:db8::7", null, false)]
    [TestCase("::ffff:192.0.2.7", null, false)]
    [TestCase("127.0.0.1", "192.0.2.7", false)]
    [TestCase("::1", "2001:db8::7", false)]
    public async Task Every_address_of_the_name_has_to_be_this_machine(string first, string? second, bool allowed)
    {
        var dialer = new AppLinkThisMachineDialer(new FixedNameResolver
        {
            Address = IPAddress.Parse(first), Other = second is null ? null : IPAddress.Parse(second),
        });

        var call = () => dialer.AddressesAsync(Host, CancellationToken.None);

        if (allowed)
        {
            (await call()).Length.ShouldBe(second is null ? 1 : 2);
        }
        else
        {
            await Should.ThrowAsync<HttpRequestException>(call);
        }
    }

    [TestCase("127.0.0.1", true)]
    [TestCase("192.0.2.7", false)]
    public async Task The_client_dials_only_a_name_that_leads_to_this_machine(string resolved, bool dialled)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        await using var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<AppLinkNameResolver>(new FixedNameResolver { Address = IPAddress.Parse(resolved) })
            .AddAppLinkHttpClient()
            .BuildServiceProvider();
        using var client = new HttpMessageInvoker(
            services.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(AppLinkHttpClientNames.SourceOfThisServer),
            disposeHandler: false);
        using var request = new HttpRequestMessage(
            HttpMethod.Get, "http://" + Host + ":" + ((IPEndPoint)listener.LocalEndpoint).Port + "/");
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        var call = client.SendAsync(request, limit.Token);

        if (dialled)
        {
            using var accepted = await listener.AcceptTcpClientAsync(limit.Token);
            await limit.CancelAsync();
            await Should.ThrowAsync<OperationCanceledException>(() => call);
        }
        else
        {
            await Should.ThrowAsync<HttpRequestException>(() => call);
            listener.Pending().ShouldBeFalse();
        }
    }
}
