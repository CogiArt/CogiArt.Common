// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Mcp;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Mcp;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CogiArt.Common.Api.Tests.AppLink;

/// <summary>
/// A source app without the Auth and LLM areas: its owner signs in by the test scheme, its providers come from
/// <see cref="FakeSharedProviders"/>, its secrets are protected by an ephemeral key ring.
/// </summary>
internal static class AppLinkSourceHost
{
    internal const string SourceAddress = "https://source.example.com/";
    internal const string SourceName = "Example Source";

    internal static Task<WebApplication> StartAsync(
        FakeSharedProviders providers,
        LogCapture? logs = null,
        TimeProvider? time = null,
        Action<IServiceCollection>? services = null,
        Action<CogiArtCommonOptions>? configure = null,
        FakeAppLinkEvents? events = null,
        bool withEvents = true,
        Action<WebApplication>? map = null) =>
        StartAsync<AppLinkSourceTestDbContext>(providers, logs, time, services, configure, events, withEvents, map);

    internal static async Task<WebApplication> StartAsync<TContext>(
        FakeSharedProviders providers,
        LogCapture? logs = null,
        TimeProvider? time = null,
        Action<IServiceCollection>? services = null,
        Action<CogiArtCommonOptions>? configure = null,
        FakeAppLinkEvents? events = null,
        bool withEvents = true,
        Action<WebApplication>? map = null)
        where TContext : DbContext
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Logging.SetMinimumLevel(LogLevel.Trace);
        if (logs is not null)
        {
            builder.Logging.AddProvider(new CapturingLoggerProvider(logs));
        }

        builder.Services.AddDbContext<TContext>(options =>
            options.UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention());
        if (time is not null)
        {
            builder.Services.AddSingleton(time);
        }

        builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        builder.Services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
        builder.Services.AddAppLinkTestSignIn();
        if (withEvents)
        {
            builder.Services.AddSingleton<IAppLinkEvents>(events ?? new FakeAppLinkEvents());
        }

        builder.Services.AddSingleton<ISharedAiProviderReader>(providers);
        services?.Invoke(builder.Services);
        builder.Services.AddCogiArtCommon<TContext>(options =>
        {
            options.Speech.Enabled = false;
            options.AppLink.SourceEnabled = true;
            Valid(options.AppLink);
            configure?.Invoke(options);
        });
        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        if (map is null)
        {
            app.MapCogiArtCommonAppLinkSource(
                TestOwnerAuthenticationHandler.SchemeName, KcAppLinkFreshSignIn.Policy(AppLinkTestSignIn.FreshPolicy), (_, _) => { });
        }
        else
        {
            map(app);
        }

        await app.StartAsync();
        return app;
    }

    internal static void Valid(KcAppLinkOptions options)
    {
        options.SecretPurpose = "tests.app-link.v1";
        options.SourceAddress = SourceAddress;
        options.SourceName = SourceName;
    }
}
