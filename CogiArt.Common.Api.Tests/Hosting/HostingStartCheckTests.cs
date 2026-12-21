// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Tests.Api;
using CogiArt.Common.Api.Tests.Integration;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>
/// The start check on real hosts: a web host and a headless host refuse the server mode with the problem text before anything starts,
/// the local mode with LAN access and its host filter off starts and logs its wildcard warning, and a mode
/// set outside the <c>AddCogiArtCommon</c> callback stops the start. Only the EF model is read; the database port is closed.
/// </summary>
[TestFixture]
public class HostingStartCheckTests
{
    internal const string ClosedDatabase = "Host=127.0.0.1;Port=9;Database=none;Username=none;Password=none;Timeout=1";

    [Test]
    public async Task A_web_host_in_the_server_mode_without_a_public_origin_does_not_start()
    {
        var failure = await Should.ThrowAsync<InvalidOperationException>(() => StartWebAsync(
            hosting => hosting.Mode = KcHostingMode.Server, configuration: new() { ["urls"] = "http://unix:/run/app/api.sock" }));

        failure.Message.ShouldStartWith(KcHostingConfigurationCheck.StartRefusedPrefix);
        failure.Message.ShouldContain(KcHostingConfigurationCheck.PublicOriginProblem);
    }

    [Test]
    public async Task A_headless_host_in_the_server_mode_is_checked_too()
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = Environments.Development });
        builder.Logging.ClearProviders();
        builder.Services.AddDbContext<PreferencesOnlyTestDbContext>(options => options.UseNpgsql(ClosedDatabase).UseSnakeCaseNamingConvention());
        builder.Services.AddCogiArtCommon<PreferencesOnlyTestDbContext>(options =>
        {
            options.Speech.Enabled = false;
            options.Hosting.Mode = KcHostingMode.Server;
        });
        using var host = builder.Build();

        var failure = await Should.ThrowAsync<InvalidOperationException>(() => host.StartAsync());

        failure.Message.ShouldContain(KcHostingConfigurationCheck.DevelopmentProblem);
    }

    [Test]
    public async Task The_local_mode_with_lan_access_and_its_host_filter_off_starts_and_warns_about_a_wildcard_host()
    {
        var logs = new LogCapture();

        await using var app = await StartWebAsync(
            hosting =>
            {
                hosting.AllowLanAccess = true;
                hosting.LocalHostFilteringEnabled = false;
            },
            new() { ["Kestrel:Endpoints:Lan:Url"] = "http://0.0.0.0:5180", ["AllowedHosts"] = "*" },
            logs);

        logs.Messages.ShouldContain(KcHostingWarnings.AllowedHostsWildcardWarning);
    }

    [Test]
    public async Task An_app_that_owns_the_wildcard_host_warning_starts_without_the_library_writing_it()
    {
        var logs = new LogCapture();

        await using var app = await StartWebAsync(
            hosting =>
            {
                hosting.AllowLanAccess = true;
                hosting.LocalHostFilteringEnabled = false;
                hosting.WarnOnWildcardAllowedHosts = false;
            },
            new() { ["Kestrel:Endpoints:Lan:Url"] = "http://0.0.0.0:5180", ["AllowedHosts"] = "*" },
            logs);

        logs.Messages.ShouldNotContain(KcHostingWarnings.AllowedHostsWildcardWarning);
    }

    [Test]
    public async Task A_mode_set_outside_the_callback_stops_the_start()
    {
        var failure = await Should.ThrowAsync<OptionsValidationException>(() => StartWebAsync(
            _ => { },
            services: services => services.Configure<CogiArtCommonOptions>(options => options.Hosting.Mode = KcHostingMode.Server)));

        failure.Message.ShouldContain(KcHostingOptions.ModeOutsideCallbackMessage);
    }

    internal static async Task<WebApplication> StartWebAsync(
        Action<KcHostingOptions> configure,
        Dictionary<string, string?>? configuration = null,
        LogCapture? logs = null,
        Action<IServiceCollection>? services = null,
        Action<WebApplication>? pipeline = null,
        bool speech = false)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        if (logs is not null)
        {
            builder.Logging.AddProvider(new CapturingLoggerProvider(logs));
        }

        if (configuration is not null)
        {
            builder.Configuration.AddInMemoryCollection(configuration);
        }

        if (speech)
        {
            builder.Services.AddDbContext<SpeechOnlyTestDbContext>(options => options.UseNpgsql(ClosedDatabase).UseSnakeCaseNamingConvention());
            builder.Services.AddCogiArtCommon<SpeechOnlyTestDbContext>(options =>
            {
                options.Speech.LocalSttUrl = TestHost.TestSpeechServiceUrl;
                configure(options.Hosting);
            });
        }
        else
        {
            builder.Services.AddDbContext<PreferencesOnlyTestDbContext>(options => options.UseNpgsql(ClosedDatabase).UseSnakeCaseNamingConvention());
            builder.Services.AddCogiArtCommon<PreferencesOnlyTestDbContext>(options =>
            {
                options.Speech.Enabled = false;
                configure(options.Hosting);
            });
        }

        services?.Invoke(builder.Services);
        var app = builder.Build();
        pipeline?.Invoke(app);
        try
        {
            await app.StartAsync();
            return app;
        }
        catch
        {
            await app.DisposeAsync();
            throw;
        }
    }
}
