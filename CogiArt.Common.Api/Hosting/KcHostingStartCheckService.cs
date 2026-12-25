// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Core.Outbound;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HostFiltering;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// The start check of the hosting area. It runs in <see cref="StartingAsync"/>, before any hosted service starts and so before Kestrel
/// binds a port, and also on a headless host without a request pipeline. The server mode stops the start with an
/// <see cref="InvalidOperationException"/> that names every problem (<see cref="KcHostingConfigurationCheck"/>, <see cref="KcKeyRingCheck"/>,
/// <see cref="KcDataPathCheck"/>, the resolved host filter of both modes, the app's own forwarded-headers options in the server mode; the app's folders are its content root and the folder of its binaries). The key ring is only written to
/// (<see cref="KcKeyRingCheck.ProbeProblems"/>) when nothing else in this method refuses the start; the local mode stops it
/// only for a listener beyond this computer without <c>AllowLanAccess</c> or a malformed origin or LAN host entry, and logs the warnings of
/// <see cref="KcHostingWarnings"/>. The server mode with the LLM area on logs <see cref="KcOutboundAddressGuardOptions.ServerModeUndecidedWarning"/>
/// while <c>OutboundAddressGuard.Enabled</c> is unset. After the start the local mode compares the bound addresses with this computer (a listener added in
/// code; <see cref="StartedAsync"/>) and the server mode compares the
/// bound addresses with the trust: while the socket is the trusted proxy, any other bound address (a listener added in code, invisible to
/// the configuration) stops the host; every socket file gets the mode 0660 and is read back, and a failure stops the host
/// (<see cref="KcUnixSocketCheck"/>, not on Windows; the socket folders are checked before the start); only then the
/// <see cref="KcUnixSocketGate"/> opens and requests are served.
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
    IOptions<CogiArtCommonOptions> options,
    ILoggerFactory loggers) : IHostedLifecycleService
{
    internal const string PermissionsPolicyMessage =
        "Permissions-Policy sent by the library: {PermissionsPolicy} ({Source}); a Permissions-Policy the app sets on an answer itself wins.";

    internal const string UnreadableRetiredKeysWarning =
        "The Data Protection key ring holds {KeyCount} expired or revoked key(s) that cannot be read with the current protection; what was protected with them cannot be read back.";

    private const string NoPermissionsPolicy = "none";
    private const string AutomaticSource = "automatic by the speech area";
    private const string OptionSource = "Hosting.PermissionsPolicy";

    public Task StartingAsync(CancellationToken cancellationToken)
    {
        var hosting = options.Value.Hosting;
        var listeners = KcListeners.From(configuration, hosting.IsServer ? hosting.UnixSocketPath : null);
        var allowedHosts = configuration[KcHostingDefaults.AllowedHostsKey];
        var problems = KcHostingConfigurationCheck.FindProblems(
            hosting, listeners, allowedHosts, environment.IsDevelopment(), HasWebServer(),
            configuration.GetValue<bool>(KcHostingDefaults.ForwardedHeadersEnabledKey)).ToList();
        if (HasWebServer())
        {
            problems.AddRange(KcHostingConfigurationCheck.FindResolvedHostProblems(
                hosting, services.GetRequiredService<IOptions<HostFilteringOptions>>().Value.AllowedHosts));
        }

        KcStoredKeyRead? storedKeys = null;
        var now = services.GetService<TimeProvider>()?.GetUtcNow() ?? DateTimeOffset.UtcNow;
        if (hosting.IsServer)
        {
            var keyRingProblems = KcKeyRingCheck.FindProblems(
                hosting, services.GetRequiredService<IOptions<KeyManagementOptions>>().Value, OperatingSystem.IsWindows());
            if (keyRingProblems.Count > 0)
            {
                problems.AddRange(keyRingProblems);
            }
            else
            {
                storedKeys = KcKeyRingCheck.ReadStoredKeys(services, now);
                problems.AddRange(storedKeys.Problems);
            }

            problems.AddRange(KcDataPathCheck.FindProblems(hosting, [environment.ContentRootPath, AppContext.BaseDirectory]));
            if (HasWebServer())
            {
                problems.AddRange(KcHostingConfigurationCheck.FindAppForwardedHeadersProblems(
                    services.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value));
                problems.AddRange(KcUnixSocketCheck.FolderProblems(listeners.UnixSocketPaths, services.GetRequiredService<IKcUnixFileSystem>()));
            }
        }

        if (hosting.IsServer && problems.Count == 0)
        {
            problems.AddRange(KcKeyRingCheck.ProbeProblems(services, now));
        }

        if (problems.Count > 0)
        {
            throw new InvalidOperationException(
                RefusedPrefix(hosting) + string.Join(KcHostingConfigurationCheck.ProblemSeparator, problems));
        }

        var logger = loggers.CreateLogger(KcHostingDefaults.LogCategory);
        if (storedKeys is { UnreadableRetiredKeys: > 0 })
        {
            logger.LogWarning(UnreadableRetiredKeysWarning, storedKeys.UnreadableRetiredKeys);
        }

        foreach (var warning in KcHostingWarnings.Find(hosting, allowedHosts))
        {
            logger.LogWarning("{HostingWarning}", warning);
        }

        if (IsOutboundGuardUndecided(hosting, options.Value))
        {
            logger.LogWarning("{HostingWarning}", KcOutboundAddressGuardOptions.ServerModeUndecidedWarning);
        }

        if (HasWebServer())
        {
            logger.LogInformation(
                PermissionsPolicyMessage,
                hosting.EffectivePermissionsPolicy(options.Value.Speech.Enabled) ?? NoPermissionsPolicy,
                hosting.PermissionsPolicy is null ? AutomaticSource : OptionSource);
        }

        return Task.CompletedTask;
    }

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StartedAsync(CancellationToken cancellationToken)
    {
        var hosting = options.Value.Hosting;
        if (!HasWebServer())
        {
            return Task.CompletedTask;
        }

        if (!hosting.IsServer)
        {
            if (!hosting.AllowLanAccess && BoundAddresses().Any(KcHostingConfigurationCheck.IsBeyondThisComputer))
            {
                throw new InvalidOperationException(
                    KcHostingConfigurationCheck.LocalStartRefusedPrefix + KcHostingConfigurationCheck.LanAccessRequiredProblem);
            }

            return Task.CompletedTask;
        }

        var listeners = KcListeners.From(configuration, hosting.UnixSocketPath);
        var socketTrusted = KcHostingConfigurationCheck.TrustsUnixSocketProxy(hosting.TrustedProxyNetwork, listeners);
        if (BoundAddresses().Any(address => socketTrusted
                ? !KcListeners.IsUnixSocketAddress(address)
                : KcListeners.IsUnixSocketAddress(address) || KcListeners.IsNamedPipeUrl(address)))
        {
            throw new InvalidOperationException(KcHostingConfigurationCheck.StartRefusedPrefix + KcHostingConfigurationCheck.CodeListenerProblem);
        }

        var socketProblems = KcUnixSocketCheck.SetModeProblems(listeners.UnixSocketPaths, services.GetRequiredService<IKcUnixFileSystem>());
        if (socketProblems.Count > 0)
        {
            throw new InvalidOperationException(
                KcHostingConfigurationCheck.StartRefusedPrefix + string.Join(KcHostingConfigurationCheck.ProblemSeparator, socketProblems));
        }

        services.GetRequiredService<KcUnixSocketGate>().Open();
        return Task.CompletedTask;
    }

    public Task StoppingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>
    /// True in the server mode with the LLM area on (its clients take addresses the owner enters) while the app has neither switched
    /// the outbound address guard on nor confirmed it off. Only a warning: the guard is never switched on by the library.
    /// </summary>
    /// <param name="hosting">The hosting options</param>
    /// <param name="all">The library options</param>
    internal static bool IsOutboundGuardUndecided(KcHostingOptions hosting, CogiArtCommonOptions all) =>
        hosting.IsServer && all.Llm.Enabled && all.OutboundAddressGuard.Enabled is null;

    private static string RefusedPrefix(KcHostingOptions hosting) =>
        hosting.IsServer ? KcHostingConfigurationCheck.StartRefusedPrefix : KcHostingConfigurationCheck.LocalStartRefusedPrefix;

    private IEnumerable<string> BoundAddresses() =>
        services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()?.Addresses ?? [];

    private bool HasWebServer() => services.GetService<IServiceProviderIsService>()?.IsService(typeof(IServer)) == true;
}
