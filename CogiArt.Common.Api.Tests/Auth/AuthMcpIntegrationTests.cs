// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Mcp;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Mcp.Endpoints;
using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Mcp;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>
/// The Auth area with the MCP area: the owner gate follows the owner row (a token of a reset owner stops at once), the single owner needs
/// no extra confirmation, and creating an MCP token on the Auth scheme needs a fresh sign-in (403 with the step-up header otherwise).
/// </summary>
[TestFixture]
[NonParallelizable]
public class AuthMcpIntegrationTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);
    private AuthTestHost? _host;

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [TearDown]
    public async Task TearDown()
    {
        if (_host is not null)
        {
            await _host.DisposeAsync();
        }
    }

    [Test]
    public async Task The_owner_gate_follows_the_owner_row()
    {
        var host = await StartAsync();
        using var scope = host.App.Services.CreateScope();
        var gate = scope.ServiceProvider.GetRequiredService<IMcpOwnerGate>();
        gate.ShouldBeOfType<AuthMcpOwnerGate<AuthMcpTestDbContext>>();
        (await gate.IsOwnerActiveAsync(SingleOwnerId.OwnerId, CancellationToken.None)).ShouldBeFalse();

        await host.SetUpOwnerAsync();

        (await gate.IsOwnerActiveAsync(SingleOwnerId.OwnerId, CancellationToken.None)).ShouldBeTrue();
        (await gate.IsOwnerActiveAsync(SingleOwnerId.OwnerId + 1, CancellationToken.None)).ShouldBeFalse();
    }

    [Test]
    public async Task An_app_gate_is_kept()
    {
        var host = await StartAsync(services: services => services.AddScoped<IMcpOwnerGate, AppMcpOwnerGate>());
        using var scope = host.App.Services.CreateScope();

        scope.ServiceProvider.GetRequiredService<IMcpOwnerGate>().ShouldBeOfType<AppMcpOwnerGate>();
    }

    [Test]
    public async Task Creating_a_token_needs_a_fresh_sign_in()
    {
        var time = new ManualTimeProvider(Start);
        var host = await StartAsync(time);
        var cookie = await host.SetUpOwnerAsync();

        (await host.PostAsync("/api/mcp/tokens", new { label = "tool" }, cookie)).StatusCode.ShouldBe(HttpStatusCode.Created);
        time.Advance(TimeSpan.FromMinutes(16));
        var stale = await host.PostAsync("/api/mcp/tokens", new { label = "tool two" }, cookie);

        stale.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        stale.Headers.GetValues(KcFreshSignIn.HeaderName).ShouldBe([KcFreshSignIn.HeaderValue]);
        (await host.GetAsync("/api/mcp/tokens", cookie)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task Without_the_option_a_token_needs_no_fresh_sign_in()
    {
        var time = new ManualTimeProvider(Start);
        var host = await StartAsync(time, configure: auth => auth.FreshSignInForMcpTokens = false);
        var cookie = await host.SetUpOwnerAsync();
        time.Advance(TimeSpan.FromMinutes(16));

        (await host.PostAsync("/api/mcp/tokens", new { label = "tool" }, cookie)).StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    private async Task<AuthTestHost> StartAsync(
        TimeProvider? time = null, Action<KcAuthOptions>? configure = null, Action<Microsoft.Extensions.DependencyInjection.IServiceCollection>? services = null) =>
        _host = await AuthTestHost.StartAsync<AuthMcpTestDbContext>(
            configure,
            time,
            common: options =>
            {
                options.Mcp.Enabled = true;
                KcMcpOptionsTests.Valid(options.Mcp);
                options.Mcp.SingleOwner = false;
            },
            map: app => app.MapCogiArtCommonMcp(KcAuthOptions.DefaultSchemeName),
            services: services);
}