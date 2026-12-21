// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HostFiltering;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>
/// The start check reads the RESOLVED host-filtering options (after every Configure and PostConfigure of the app): in the server mode
/// they must allow exactly the public host, in the local mode (with the library's host filter on) only this computer's names and, with
/// LAN access, the LAN hosts; a wildcard, another host or an empty list (on which the framework's filter fails every request, see the
/// fact test; the framework fills an empty list with <c>*</c> only in its own post-configuration) stops the start. With the local host filter switched off the app's own filter is not judged.
/// </summary>
[TestFixture]
public class ResolvedHostingOptionsTests
{
    [Test]
    public async Task Fact_an_empty_allowed_host_list_fails_every_request_of_the_framework_filter()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.PostConfigure<HostFilteringOptions>(options => options.AllowedHosts = []);
        await using var app = builder.Build();
        app.UseHostFiltering();
        app.MapGet("/", () => "ok");
        await app.StartAsync();
        var client = app.GetTestClient();
        client.BaseAddress = new Uri("http://evil.example/");

        (await Should.ThrowAsync<InvalidOperationException>(() => client.GetAsync("/"))).Message.ShouldBe("No allowed hosts were configured.");
    }

    [TestCase("*")]
    [TestCase("other.example.org")]
    [TestCase("*.example.org")]
    public async Task A_server_host_filter_widened_by_the_app_stops_the_start(string extra)
    {
        var failure = await Should.ThrowAsync<InvalidOperationException>(() => ServerModeHost.StartAsync(
            services: services => services.PostConfigure<HostFilteringOptions>(options => options.AllowedHosts = [.. options.AllowedHosts, extra])));

        failure.Message.ShouldContain(KcHostingConfigurationCheck.ResolvedAllowedHostsProblem);
    }

    [Test]
    public async Task An_emptied_server_host_filter_stops_the_start()
    {
        var failure = await Should.ThrowAsync<InvalidOperationException>(() => ServerModeHost.StartAsync(
            services: services => services.PostConfigure<HostFilteringOptions>(options => options.AllowedHosts = [])));

        failure.Message.ShouldContain(KcHostingConfigurationCheck.ResolvedAllowedHostsProblem);
    }

    [Test]
    public async Task The_servers_own_host_filter_starts()
    {
        await using var host = await ServerModeHost.StartAsync();
    }

    [TestCase("*", false)]
    [TestCase("pc.lan", false)]
    [TestCase("pc.lan", true)]
    [TestCase("other.lan", true)]
    public async Task A_local_host_filter_widened_by_the_app_stops_the_start_unless_the_name_is_a_lan_host(string extra, bool lanAccess)
    {
        var start = () => HostingStartCheckTests.StartWebAsync(
            hosting =>
            {
                hosting.AllowLanAccess = lanAccess;
                hosting.LanHosts = ["pc.lan"];
            },
            services: services => services.PostConfigure<HostFilteringOptions>(options => options.AllowedHosts = [.. options.AllowedHosts, extra]));

        if (lanAccess && extra == "pc.lan")
        {
            await using var app = await start();
            return;
        }

        (await Should.ThrowAsync<InvalidOperationException>(start)).Message.ShouldContain(KcHostingConfigurationCheck.LocalResolvedAllowedHostsProblem);
    }

    [Test]
    public async Task An_emptied_local_host_filter_stops_the_start()
    {
        var failure = await Should.ThrowAsync<InvalidOperationException>(() => HostingStartCheckTests.StartWebAsync(
            _ => { }, services: services => services.PostConfigure<HostFilteringOptions>(options => options.AllowedHosts = [])));

        failure.Message.ShouldContain(KcHostingConfigurationCheck.LocalResolvedAllowedHostsProblem);
    }

    [Test]
    public async Task With_the_local_host_filter_off_the_apps_own_filter_is_not_judged()
    {
        await using var app = await HostingStartCheckTests.StartWebAsync(
            hosting => hosting.LocalHostFilteringEnabled = false,
            services: services => services.PostConfigure<HostFilteringOptions>(options => options.AllowedHosts = [.. options.AllowedHosts, "*"]));
    }
}
