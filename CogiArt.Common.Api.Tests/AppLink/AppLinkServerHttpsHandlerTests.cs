// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink;

[TestFixture]
public class AppLinkServerHttpsHandlerTests
{
    [TestCase(KcHostingMode.Server, "http://127.0.0.1:5090/", false)]
    [TestCase(KcHostingMode.Server, "https://house.example.test/", true)]
    [TestCase(KcHostingMode.Local, "http://127.0.0.1:5090/", true)]
    public async Task A_server_reaches_the_source_by_https_only(KcHostingMode mode, string address, bool sent)
    {
        var options = new CogiArtCommonOptions();
        options.Hosting.Mode = mode;
        using var client = new HttpMessageInvoker(new AppLinkServerHttpsHandler(
            Options.Create(options), new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
            new AppLinkNameResolver())
        { InnerHandler = new Answer() });
        using var request = new HttpRequestMessage(HttpMethod.Get, address);

        var call = () => client.SendAsync(request, CancellationToken.None);

        if (sent)
        {
            using var response = await call();
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
        }
        else
        {
            await Should.ThrowAsync<HttpRequestException>(call);
        }
    }

    private sealed class Answer : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
    }
}
