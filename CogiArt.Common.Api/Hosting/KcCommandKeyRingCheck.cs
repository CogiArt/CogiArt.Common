// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Hosting;

/// <summary>
/// The key ring check of every command of the app's command line. A command runs on a built host that is never started, so
/// <see cref="KcHostingStartCheckService"/> does not run for it. In the server mode the command first applies the read-only part of
/// the start's key ring check (<see cref="KcKeyRingCheck.FindProblems"/> and <see cref="KcKeyRingCheck.ReadStoredKeys"/>) and stops
/// on a problem, before anything could be written under a key ring the start would refuse. An app's own command calls it too. It acts
/// only when <see cref="CogiArtCommonOptions.Hosting"/> of the given services says server mode. A command that builds its own
/// services configures the hosting mode and <see cref="KcHostingOptions.KeyRingPath"/> there, in the local mode too: services that
/// configure no <see cref="CogiArtCommonOptions"/> at all are refused, as their mode is unknown.
/// </summary>
public static class KcCommandKeyRingCheck
{
    internal const string RefusedPrefix =
        "The command was not run, nothing was changed. Restore the key ring certificate or the key folder from the backup and delete nothing. ";

    internal const string UnconfiguredMessage =
        "The command was not run, nothing was changed. Its services do not configure CogiArtCommonOptions, so the key ring cannot " +
        "be checked: set Hosting.Mode and Hosting.KeyRingPath there as for the app.";

    /// <summary>
    /// For the one command that runs without the check: in the server mode no key is created while it runs, so code that asks Data
    /// Protection for one fails. It acts only while Data Protection was not built yet (no protector asked for, nothing resolved that
    /// needs one), as the framework copies the setting then, so the command is called right after the services are built. It
    /// changes the services of this command for good.
    /// </summary>
    /// <param name="services">The command's built services</param>
    internal static void AllowNoNewKey(IServiceProvider services)
    {
        if (services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Hosting.IsServer)
        {
            services.GetRequiredService<IOptions<KeyManagementOptions>>().Value.AutoGenerateKeys = false;
        }
    }

    /// <param name="services">The command's built services: the library options and the app's Data Protection</param>
    /// <param name="error">Receives the problems</param>
    /// <returns>True when the command must not run</returns>
    public static async Task<bool> RefusesAsync(IServiceProvider services, TextWriter error)
    {
        if (!ConfiguresLibraryOptions(services))
        {
            await error.WriteLineAsync(UnconfiguredMessage);
            return true;
        }

        var hosting = services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Hosting;
        if (!hosting.IsServer)
        {
            return false;
        }

        var problems = KcKeyRingCheck.FindProblems(
            hosting, services.GetRequiredService<IOptions<KeyManagementOptions>>().Value, OperatingSystem.IsWindows());
        if (problems.Count == 0)
        {
            var now = services.GetService<TimeProvider>()?.GetUtcNow() ?? DateTimeOffset.UtcNow;
            problems = KcKeyRingCheck.ReadStoredKeys(services, now).Problems;
        }

        if (problems.Count == 0)
        {
            return false;
        }

        await error.WriteLineAsync(RefusedPrefix + string.Join(KcHostingConfigurationCheck.ProblemSeparator, problems));
        return true;
    }

    // AddCogiArtCommon always adds validations; services of an app's own configure the options instead.
    private static bool ConfiguresLibraryOptions(IServiceProvider services) =>
        services.GetServices<IConfigureOptions<CogiArtCommonOptions>>().Any()
        || services.GetServices<IPostConfigureOptions<CogiArtCommonOptions>>().Any()
        || services.GetServices<IValidateOptions<CogiArtCommonOptions>>().Any();
}
