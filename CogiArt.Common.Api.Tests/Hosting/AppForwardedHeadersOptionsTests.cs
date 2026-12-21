// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>
/// The app's own <c>ForwardedHeadersOptions</c> in the server mode: a registration that applies forwarded headers with both known-proxy
/// lists emptied trusts every caller (the usual container recipe) and stops the start; the framework defaults (only loopback known, see the
/// fact test), a proxy of its own or no forwarded header at all start.
/// </summary>
[TestFixture]
public class AppForwardedHeadersOptionsTests
{
    [Test]
    public void Fact_the_framework_defaults_trust_only_loopback_and_apply_no_header()
    {
        var defaults = new ForwardedHeadersOptions();

        defaults.ForwardedHeaders.ShouldBe(ForwardedHeaders.None);
        defaults.KnownProxies.ShouldBe([IPAddress.IPv6Loopback]);
        defaults.KnownIPNetworks.Select(network => network.ToString()).ShouldBe(["127.0.0.0/8"]);
    }

    [Test]
    public async Task App_options_that_trust_every_caller_stop_the_server_mode()
    {
        var failure = await Should.ThrowAsync<InvalidOperationException>(() => ServerModeHost.StartAsync(services: services =>
            services.Configure<ForwardedHeadersOptions>(options =>
            {
                options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
                options.KnownProxies.Clear();
                options.KnownIPNetworks.Clear();
            })));

        failure.Message.ShouldContain(KcHostingConfigurationCheck.AppForwardedHeadersTrustAllProblem);
    }

    [Test]
    public async Task App_options_with_a_known_proxy_or_without_headers_start()
    {
        await using (await ServerModeHost.StartAsync(services: services =>
            services.Configure<ForwardedHeadersOptions>(options =>
            {
                options.ForwardedHeaders = ForwardedHeaders.XForwardedFor;
                options.KnownProxies.Clear();
                options.KnownIPNetworks.Clear();
                options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("172.30.0.0/24"));
            })))
        {
        }

        await using (await ServerModeHost.StartAsync(services: services =>
            services.Configure<ForwardedHeadersOptions>(options =>
            {
                options.KnownProxies.Clear();
                options.KnownIPNetworks.Clear();
            })))
        {
        }
    }

    [Test]
    public void The_check_reads_the_resolved_options()
    {
        var trustAll = new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedFor };
        trustAll.KnownProxies.Clear();
        trustAll.KnownIPNetworks.Clear();

        KcHostingConfigurationCheck.FindAppForwardedHeadersProblems(trustAll).ShouldBe([KcHostingConfigurationCheck.AppForwardedHeadersTrustAllProblem]);
        KcHostingConfigurationCheck.FindAppForwardedHeadersProblems(new ForwardedHeadersOptions()).ShouldBeEmpty();
    }
}
