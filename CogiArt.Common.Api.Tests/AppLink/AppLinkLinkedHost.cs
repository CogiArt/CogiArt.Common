// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm;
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
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Tests.AppLink;

/// <summary>A linked app with the LLM area; a test replaces the handler of its one outbound client to reach the source without a network.</summary>
internal static class AppLinkLinkedHost
{
    internal const string AppName = "Example Linked App";

    /// <param name="source">The handler in place of the network; null keeps the one the library registers</param>
    internal static Task<WebApplication> StartAsync(
        Func<HttpMessageHandler>? source, LogCapture logs, TimeProvider time, Action<CogiArtCommonOptions>? configure = null,
        Action<WebApplication>? map = null, Action<IServiceCollection>? services = null) =>
        StartAsync<AppLinkLinkedTestDbContext>(source, logs, time, configure, map, services);

    internal static async Task<WebApplication> StartAsync<TContext>(
        Func<HttpMessageHandler>? source, LogCapture logs, TimeProvider time, Action<CogiArtCommonOptions>? configure = null,
        Action<WebApplication>? map = null, Action<IServiceCollection>? services = null)
        where TContext : DbContext
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Logging.SetMinimumLevel(LogLevel.Trace);
        builder.Logging.AddProvider(new CapturingLoggerProvider(logs));
        builder.Services.AddDbContext<TContext>(options =>
            options.UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention());
        builder.Services.AddSingleton(time);
        builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        builder.Services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
        builder.Services.AddAppLinkTestSignIn();
        builder.Services.AddCogiArtCommon<TContext>(options =>
        {
            options.Speech.Enabled = false;
            options.Llm.Enabled = true;
            options.Llm.SecretPurpose = "tests.llm.v1";
            options.AppLink.LinkedEnabled = true;
            options.AppLink.SecretPurpose = "tests.app-link.v1";
            options.AppLink.AppName = AppName;
            options.AppLink.CheckInterval = TimeSpan.FromDays(1);
            configure?.Invoke(options);
        });
        if (source is not null)
        {
            builder.Services.AddHttpClient(AppLinkHttpClientNames.Source).ConfigurePrimaryHttpMessageHandler(source);
        }

        services?.Invoke(builder.Services);
        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        if (app.Services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Llm.Enabled)
        {
            app.MapCogiArtCommonLlm((_, _) => { });
        }

        if (map is null)
        {
            app.MapCogiArtCommonAppLinkLinked(
                TestOwnerAuthenticationHandler.SchemeName, KcAppLinkFreshSignIn.Policy(AppLinkTestSignIn.FreshPolicy), (_, _) => { });
        }
        else
        {
            map(app);
        }

        await app.StartAsync();
        return app;
    }
}
