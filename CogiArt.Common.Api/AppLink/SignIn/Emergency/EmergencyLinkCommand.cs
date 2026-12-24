// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Maintenance;
using CogiArt.Common.Api.Core;
using Microsoft.Extensions.DependencyInjection;

namespace CogiArt.Common.Api.AppLink.SignIn.Emergency;

/// <summary>
/// <c>--emergency-link</c>: root's way into an app whose owner signs in at the house, for when the house cannot. The link is written to a
/// terminal only, or with <see cref="FileSwitch"/> (local mode) into a page whose path is printed. <see cref="RevokeAllVerb"/> ends every
/// open link and the session of a used one, for after a restore and before an older version.
/// </summary>
internal static class EmergencyLinkCommand
{
    internal const string RevokeAllVerb = "revoke-all";
    internal const string FileSwitch = "--to-file";
    internal const int UsageExitCode = 2;
    internal const int NotPossibleExitCode = 4;

    private const int VerbIndex = 1;
    private const int MaxArguments = 2;

    private static readonly string Usage =
        $"Usage: {KcOwnerCommandLine.EmergencyLinkSwitch} | {KcOwnerCommandLine.EmergencyLinkSwitch} {FileSwitch} | {KcOwnerCommandLine.EmergencyLinkSwitch} {RevokeAllVerb}";

    internal static async Task<int> RunAsync(
        IServiceProvider services, string[] args, TextWriter output, TextWriter error, bool outputIsTerminal)
    {
        var verb = args.Length > VerbIndex ? args[VerbIndex] : null;
        if (args.Length > MaxArguments || verb is not (null or FileSwitch or RevokeAllVerb))
        {
            await error.WriteLineAsync(Usage);
            return UsageExitCode;
        }

        try
        {
            await using var scope = services.CreateAsyncScope();
            if (scope.ServiceProvider.GetService<IEmergencyLinkRepository>() is not { } links)
            {
                await error.WriteLineAsync("This app has no sign-in at the house, so it gives no emergency link. Nothing was changed.");
                return KcOwnerCommandLine.NoSuchSideExitCode;
            }

            if (!await links.IsReadyAsync(CancellationToken.None))
            {
                await error.WriteLineAsync("The database is of a version that knew no emergency links. Nothing was changed.");
                return KcCommandExitCodes.RepeatAfterStart;
            }

            return verb == RevokeAllVerb
                ? await RevokeAllAsync(scope.ServiceProvider, links, error)
                : await CreateAsync(scope.ServiceProvider, verb == FileSwitch, output, error, outputIsTerminal);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            await error.WriteLineAsync($"The command failed ({exception.GetType().Name}); no link was created.");
            return KcOwnerCommandLine.FailedExitCode;
        }
    }

    private static async Task<int> RevokeAllAsync(IServiceProvider services, IEmergencyLinkRepository links, TextWriter error)
    {
        var ended = await links.RevokeAllAsync(services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime);
        services.GetRequiredService<EmergencyLinkFile>().Remove();
        await error.WriteLineAsync($"{ended} emergency link(s) and session(s) ended.");
        return KcOwnerCommandLine.SucceededExitCode;
    }

    private static async Task<int> CreateAsync(
        IServiceProvider services, bool toFile, TextWriter output, TextWriter error, bool outputIsTerminal)
    {
        if (!toFile && !outputIsTerminal)
        {
            await error.WriteLineAsync("The link is written to a terminal only, not into a pipe or a file. Nothing was created.");
            return UsageExitCode;
        }

        var file = services.GetRequiredService<EmergencyLinkFile>();
        if (toFile && file.FullPath is null)
        {
            await error.WriteLineAsync("This app writes no page for the link: it runs in the server mode or its settings name no file. Nothing was created.");
            return UsageExitCode;
        }

        var creation = services.GetRequiredService<EmergencyLinkCreation>();
        if (await creation.RefusalAsync() is { } refusal)
        {
            await error.WriteLineAsync($"{refusal} Nothing was created.");
            return NotPossibleExitCode;
        }

        if (toFile && !file.HasOwnFolder())
        {
            await error.WriteLineAsync("Another account may write to the folder of the page (AppLink:EmergencyLinkFile); name a folder of this account. Nothing was created.");
            return NotPossibleExitCode;
        }

        if (toFile)
        {
            try
            {
                await creation.CreateAsync(file.WriteAsync);
            }
            catch
            {
                file.Remove();
                throw;
            }

            await output.WriteLineAsync(file.FullPath);
        }
        else
        {
            var address = string.Empty;
            await creation.CreateAsync(link =>
            {
                address = link;
                return Task.CompletedTask;
            });
            await output.WriteLineAsync(address);
        }

        await error.WriteLineAsync(
            $"This link opens the app once, within {EmergencyLinkRules.LinkLifetime.TotalMinutes:0} minutes, for {EmergencyLinkRules.SessionLifetime.TotalHours:0} hours and without changing any access. " +
            "Use it only when the sign-in at the house does not let you in. Earlier links no longer work. The owner is told of its use.");
        return KcOwnerCommandLine.SucceededExitCode;
    }
}
