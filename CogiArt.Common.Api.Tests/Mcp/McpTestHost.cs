// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Mcp;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.Tests.Mcp;

/// <summary>
/// A web host with the MCP area on over the test database (<see cref="McpOnlyTestDbContext"/>), speech off. The test server has no client
/// address, so a first middleware sets it from the test header <see cref="AddressHeader"/> (standing in for the app's
/// <c>UseForwardedHeaders</c>). The owner signs in by <see cref="TestOwnerAuthenticationHandler"/> (the app's cookie), the current
/// owner is read from it (<see cref="ClaimOwnerId"/>); without <c>withOwnerScheme</c> the MCP scheme is the host's only scheme. The host then runs authentication and authorization like an app. The test maps its own routes; services
/// it registers through <c>services</c> come before the library's (and win where the library only adds a default), those through
/// <c>replace</c> after them (and win over the library's own).
/// </summary>
internal static class McpTestHost
{
    internal const string AddressHeader = "X-Test-Client-Address";
    internal const string DefaultAddress = "203.0.113.10";

    internal static async Task<WebApplication> StartAsync(
        Action<WebApplication> map,
        Action<KcMcpOptions>? configure = null,
        Action<IServiceCollection>? services = null,
        LogCapture? logs = null,
        TimeProvider? time = null,
        Action<IServiceCollection>? replace = null,
        bool withOwnerScheme = true)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Logging.SetMinimumLevel(LogLevel.Trace);
        if (logs is not null)
        {
            builder.Logging.AddProvider(new CapturingLoggerProvider(logs));
        }

        builder.Services.AddDbContext<McpOnlyTestDbContext>(options =>
            options.UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention());
        if (time is not null)
        {
            builder.Services.AddSingleton(time);
        }

        builder.Services.AddAuthorization();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ICurrentOwnerId, ClaimOwnerId>();
        if (withOwnerScheme)
        {
            builder.Services.AddAuthentication()
                .AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, TestOwnerAuthenticationHandler>(
                    TestOwnerAuthenticationHandler.SchemeName, configureOptions: null);
        }
        services?.Invoke(builder.Services);
        builder.Services.AddCogiArtCommon<McpOnlyTestDbContext>(options =>
        {
            options.Speech.Enabled = false;
            options.Mcp.Enabled = true;
            KcMcpOptionsTests.Valid(options.Mcp);
            configure?.Invoke(options.Mcp);
        });
        replace?.Invoke(builder.Services);
        var app = builder.Build();
        app.Use((context, next) =>
        {
            var address = context.Request.Headers[AddressHeader].ToString();
            context.Connection.RemoteIpAddress = IPAddress.Parse(address.Length > 0 ? address : DefaultAddress);
            return next(context);
        });
        app.UseAuthentication();
        app.UseAuthorization();
        map(app);
        await app.StartAsync();
        return app;
    }
}
