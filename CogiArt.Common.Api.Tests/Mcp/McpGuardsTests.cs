// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Mcp.Auth;
using CogiArt.Common.Api.Mcp.Endpoints;
using CogiArt.Common.Api.Mcp.Guards;
using CogiArt.Common.Api.Mcp.Tools;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Mcp;

/// <summary>
/// The guard helpers an app runs in its own tests: a correctly wired host has no violation; an app route that accepts the MCP policy
/// or scheme, an owner route of the area without the owner scheme, an SDK tool without hints, and a logging configuration that lets the
/// token handler's challenge lines or the SDK's lines through are each named.
/// </summary>
[TestFixture]
[NonParallelizable]
public class McpGuardsTests
{
    private WebApplication? _app;

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [TearDown]
    public async Task TearDown()
    {
        if (_app is not null)
        {
            await _app.DisposeAsync();
        }
    }

    [Test]
    public async Task A_correctly_wired_host_has_no_violation()
    {
        _app = await McpTestHost.StartAsync(
            app => app.MapCogiArtCommonMcp(TestOwnerAuthenticationHandler.SchemeName),
            services: services => services.AddCogiArtCommonMcpTool<ProbeTools.Echo>(),
            logs: new Testing.LogCapture());

        McpGuards.EndpointViolations(_app.Services, TestOwnerAuthenticationHandler.SchemeName).ShouldBeEmpty();
        McpGuards.ToolViolations(_app.Services).ShouldBeEmpty();
        McpGuards.LogFilterViolations(_app.Services).ShouldBeEmpty();
    }

    [Test]
    public async Task An_app_route_that_accepts_the_mcp_policy_or_scheme_is_named()
    {
        _app = await McpTestHost.StartAsync(app =>
        {
            app.MapCogiArtCommonMcp(TestOwnerAuthenticationHandler.SchemeName);
            app.MapGet("/app/by-policy", () => Results.Ok()).RequireAuthorization(KcMcpAuthentication.PolicyName);
            app.MapGet("/app/by-scheme", () => Results.Ok()).RequireScheme(KcMcpAuthentication.SchemeName);
        });

        var violations = McpGuards.EndpointViolations(_app.Services, TestOwnerAuthenticationHandler.SchemeName);

        violations.ShouldContain(violation => violation.Contains("/app/by-policy", StringComparison.Ordinal));
        violations.ShouldContain(violation => violation.Contains("/app/by-scheme", StringComparison.Ordinal));
    }

    [Test]
    public async Task An_owner_route_of_the_area_without_the_owner_scheme_is_named()
    {
        _app = await McpTestHost.StartAsync(app =>
        {
            app.MapCogiArtCommonMcp(TestOwnerAuthenticationHandler.SchemeName);
            app.MapGet("api/mcp/extra", () => Results.Ok());
        });

        McpGuards.EndpointViolations(_app.Services, TestOwnerAuthenticationHandler.SchemeName)
            .ShouldContain(violation => violation.Contains("api/mcp/extra", StringComparison.Ordinal));
    }

    [Test]
    public async Task Mapping_without_the_mcp_route_is_named()
    {
        _app = await McpTestHost.StartAsync(_ => { });

        McpGuards.EndpointViolations(_app.Services, TestOwnerAuthenticationHandler.SchemeName).ShouldNotBeEmpty();
    }

    [Test]
    public async Task An_sdk_tool_without_hints_is_named_without_starting()
    {
        var tool = McpServerTool.Create((Func<string>)(() => "x"), new McpServerToolCreateOptions { Name = "sdk_tool" });
        _app = await McpTestHost.StartAsync(
            app => app.MapCogiArtCommonMcp(TestOwnerAuthenticationHandler.SchemeName),
            services: services => services.AddCogiArtCommonMcpTool<ProbeTools.Echo>(),
            replace: services => services.RemoveAll<Microsoft.Extensions.Hosting.IHostedService>());
        _app.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<McpServerOptions>>().Value.ToolCollection ??= [];
        _app.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<McpServerOptions>>().Value.ToolCollection!.Add(tool);

        McpGuards.ToolViolations(_app.Services).ShouldContain(violation => violation.Contains("sdk_tool", StringComparison.Ordinal));
    }

    [Test]
    public async Task A_tool_breaking_the_scope_rules_is_named_without_starting()
    {
        _app = await McpTestHost.StartAsync(
            app => app.MapCogiArtCommonMcp(TestOwnerAuthenticationHandler.SchemeName),
            options => options.Scopes = ["work"],
            services: services => services.AddCogiArtCommonMcpTool<ProbeTools.UnscopedWrite>(),
            replace: services => services.RemoveAll<Microsoft.Extensions.Hosting.IHostedService>());

        McpGuards.ToolViolations(_app.Services).ShouldContain(violation => violation.Contains("probe_unscoped_write", StringComparison.Ordinal));
    }

    [Test]
    public async Task A_broken_tool_of_a_source_is_named_without_starting()
    {
        _app = await McpTestHost.StartAsync(
            app => app.MapCogiArtCommonMcp(TestOwnerAuthenticationHandler.SchemeName),
            services: services => services.AddCogiArtCommonMcpToolSource<ProbeTools.BrokenSource>(),
            replace: services => services.RemoveAll<Microsoft.Extensions.Hosting.IHostedService>());

        McpGuards.ToolViolations(_app.Services).ShouldNotBeEmpty();
    }

    [Test]
    public async Task A_logging_configuration_that_lets_the_handler_or_the_sdk_through_is_named()
    {
        _app = await McpTestHost.StartAsync(
            app => app.MapCogiArtCommonMcp(TestOwnerAuthenticationHandler.SchemeName),
            logs: new Testing.LogCapture(),
            replace: services => services.AddLogging(logging => logging
                .AddFilter(typeof(McpTokenAuthenticationHandler).FullName, LogLevel.Information)
                .AddFilter("ModelContextProtocol", LogLevel.Information)));

        var violations = McpGuards.LogFilterViolations(_app.Services);

        violations.ShouldContain(violation => violation.Contains(typeof(McpTokenAuthenticationHandler).FullName!, StringComparison.Ordinal));
        violations.ShouldContain(violation => violation.Contains("ModelContextProtocol", StringComparison.Ordinal));
    }
}
