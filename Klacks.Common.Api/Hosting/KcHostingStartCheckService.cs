// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Core;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Klacks.Common.Api.Hosting;

/// <summary>
/// The start check of the hosting area. It runs in <see cref="StartingAsync"/>, before any hosted service starts and so before Kestrel
/// binds a port, and also on a headless host without a request pipeline. The server mode stops the start with an
/// <see cref="InvalidOperationException"/> that names every problem (<see cref="KcHostingConfigurationCheck"/>, <see cref="KcKeyRingCheck"/>,
/// <see cref="KcDataPathCheck"/>; the app's folders are its content root and the folder of its binaries); the local mode
/// only logs the warnings of <see cref="KcHostingWarnings"/>.
/// </summary>
/// <param name="services">Tells whether a web server is registered</param>
/// <param name="configuration">The host configuration (listeners, allowed hosts)</param>
/// <param name="environment">The host environment</param>
/// <param name="options">The hosting options</param>
/// <param name="loggers">Creates the logger of the area</param>
public sealed class KcHostingStartCheckService(
    IServiceProvider services,
    IConfiguration configuration,
    IHostEnvironment environment,
    IOptions<KlacksCommonOptions> options,
    ILoggerFactory loggers) : IHostedLifecycleService
{
    public Task StartingAsync(CancellationToken cancellationToken)
    {
        var hosting = options.Value.Hosting;
        var listeners = KcListeners.From(configuration, hosting.IsServer ? hosting.UnixSocketPath : null);
        var allowedHosts = configuration[KcHostingDefaults.AllowedHostsKey];
        var problems = KcHostingConfigurationCheck.FindProblems(
            hosting, listeners, allowedHosts, environment.IsDevelopment(), HasWebServer()).ToList();
        if (hosting.IsServer)
        {
            problems.AddRange(KcKeyRingCheck.FindProblems(
                hosting, services.GetRequiredService<IOptions<KeyManagementOptions>>().Value, OperatingSystem.IsWindows()));
            problems.AddRange(KcDataPathCheck.FindProblems(hosting, [environment.ContentRootPath, AppContext.BaseDirectory]));
        }

        if (problems.Count > 0)
        {
            throw new InvalidOperationException(
                KcHostingConfigurationCheck.StartRefusedPrefix + string.Join(KcHostingConfigurationCheck.ProblemSeparator, problems));
        }

        var logger = loggers.CreateLogger(KcHostingDefaults.LogCategory);
        foreach (var warning in KcHostingWarnings.Find(hosting, listeners, allowedHosts))
        {
            logger.LogWarning("{HostingWarning}", warning);
        }

        return Task.CompletedTask;
    }

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StartedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private bool HasWebServer() => services.GetService<IServiceProviderIsService>()?.IsService(typeof(IServer)) == true;
}
