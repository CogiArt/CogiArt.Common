// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.LocalApps;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.SignIn.Emergency;
using CogiArt.Common.Api.Core.Text;
using CogiArt.Common.Api.Auth.Setup;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Auth.Maintenance;

/// <summary>
/// The owner commands of the app's command line (ported from the reference app's Linux reset). The app checks <see cref="IsRequested"/>
/// right after <c>builder.Build()</c> and, when true, returns <see cref="RunAsync"/> as its exit code instead of starting the host (no
/// migration, no background service, no port):
/// <c>--reset-owner</c> only tells whether an owner exists; <c>--reset-owner --confirm</c> first deletes the setup code file (when it
/// cannot, nothing is reset) and then runs <see cref="IOwnerReset"/>; <c>--setup-link</c> shows the setup link from the code file, never in the log
/// (<see cref="SetupLinkCommand"/>); <c>--emergency-link</c> gives an app whose owner signs in at the house a way in for once
/// (<see cref="EmergencyLinkCommand"/>). Access to the server is the proof of ownership. Nothing printed names a password; the setup link carries
/// the setup code by design.
/// </summary>
public static class KcOwnerCommandLine
{
    public const string ResetSwitch = "--reset-owner";
    public const string ConfirmSwitch = "--confirm";
    public const string SetupLinkSwitch = SetupCodeRules.LinkSwitch;
    public const string EmergencyLinkSwitch = "--emergency-link";
    public const int SucceededExitCode = 0;
    public const int FailedExitCode = 1;
    public const string WayBackSwitch = "--way-back";
    public const string HouseSettingOn = "house-setting=on";
    public const string HouseSettingOff = "house-setting=off";
    public const string AskHouseSwitch = "--ask-house";
    public const string OwnerNone = "owner=none";
    public const string OwnerOwn = "owner=own";
    public const string OwnerHouse = "owner=house";
    public const string HouseLinkPaired = "house-link=paired";
    public const string HouseLinkNone = "house-link=none";
    public const string HouseLinkHeld = "house-link-held=yes";
    public const string HouseLinkNotHeld = "house-link-held=no";
    public const string AppNameKey = "app-name=";
    public const string HouseAnswerNone = "house-answer=none";
    public const string HouseAnswerHolds = "house-answer=holds";
    public const string HouseAnswerEnded = "house-answer=ended";
    public const string HouseAnswerUnreachable = "house-answer=unreachable";
    public const int NotReadyExitCode = 4;
    public const int NoSuchSideExitCode = 9;

    private const int ConfirmIndex = 1;

    private const string AppLinksNotice =
        "A reset also ends every link to another CogiArt app: providers taken over from one are deleted here with their keys and models, and apps connected to this one are disconnected. If this app was linked to a source app, remove this app in the source app's list of connected apps.";

    private const string WayBackLoses = "Run again with " + WayBackSwitch + " " + ConfirmSwitch + " to take the sign-in back from the house. "
        + "Lost: the link to the house, every password, authenticator and recovery code this app had (also one a restored backup brought "
        + "back), every session, MCP token, paired device and waiting connection code; MCP access of other apps to this one has to be set up "
        + "anew (<app>-connect).";
    private const string WayBackKeeps = "Kept: everything you made here, the settings, the AI providers with their keys and the history. "
        + "Kept too: this app's connections to other apps, and the apps that take their AI keys from this one. "
        + "Then you choose a new password and authenticator through the setup link.";
    internal const string WayBackNoHouse = "WARNING: nothing here says that this app signs in at a house (no setting, no mark, no link). "
        + "The owner with their password would be DELETED.";
    private const string KeptNotice =
        "A reset keeps every other setting and the sign-in log. After the new setup check what a stranger who was signed in may have changed.";
    private const string KeptAtHouseNotice =
        "A reset keeps every other setting and the sign-in log. After the app is connected to the house again check what a stranger who was signed in may have changed.";

    /// <summary>True only when the first argument is exactly one of the switches.</summary>
    /// <param name="args">The command line arguments</param>
    public static bool IsRequested(string[] args) =>
        args.Length > 0 && args[0] is (ResetSwitch or SetupLinkSwitch or EmergencyLinkSwitch or WayBackSwitch);

    /// <param name="services">The app's built services (the Auth area on)</param>
    /// <param name="args">The command line arguments, the switch first</param>
    /// <param name="output">Receives the answer (the console)</param>
    /// <param name="error">Receives a failure (the error console)</param>
    /// <returns>The exit code of the process</returns>
    public static Task<int> RunAsync(IServiceProvider services, string[] args, TextWriter output, TextWriter error) =>
        RunAsync(services, args, output, error, !Console.IsOutputRedirected);

    internal static async Task<int> RunAsync(
        IServiceProvider services, string[] args, TextWriter output, TextWriter error, bool outputIsTerminal)
    {
        // Ending links and sessions needs no key and a rollback needs it with a ring that cannot be read; so no check, but no new key.
        if (args is [EmergencyLinkSwitch, EmergencyLinkCommand.RevokeAllVerb])
        {
            KcCommandKeyRingCheck.AllowNoNewKey(services);
        }
        else if (await KcCommandKeyRingCheck.RefusesAsync(services, error))
        {
            return FailedExitCode;
        }

        if (string.Equals(args[0], EmergencyLinkSwitch, StringComparison.Ordinal))
        {
            return await EmergencyLinkCommand.RunAsync(services, args, output, error, outputIsTerminal);
        }

        var common = services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value;
        if (string.Equals(args[0], SetupLinkSwitch, StringComparison.Ordinal))
        {
            return await SetupLinkCommand.RunAsync(
                common, services.GetRequiredService<SetupLinkFile>(), await SignsInAtHouseAsync(services, common), args, output, error, outputIsTerminal);
        }

        if (string.Equals(args[0], WayBackSwitch, StringComparison.Ordinal))
        {
            return await WayBackAsync(services, common, args, output, error);
        }

        await using var scope = services.CreateAsyncScope();
        try
        {
            var reset = scope.ServiceProvider.GetRequiredService<IOwnerReset>();
            await output.WriteLineAsync($"Database: {reset.DatabaseName}");
            var atHouse = await SignsInAtHouseAsync(services, common);
            if (args.Length <= ConfirmIndex || !string.Equals(args[ConfirmIndex], ConfirmSwitch, StringComparison.Ordinal))
            {
                var origin = await reset.OwnerOriginAsync(CancellationToken.None);
                var exists = origin != OwnerOrigin.None;
                await output.WriteLineAsync(OwnerLine(origin));
                await output.WriteLineAsync((exists, atHouse) switch
                {
                    (_, true) => $"The owner signs in at the house. Run again with {ResetSwitch} {ConfirmSwitch} to remove every session, every MCP token and every link and to lift every lock; the app stays closed until it is connected to the house again.",
                    (true, false) => $"An owner exists. Run again with {ResetSwitch} {ConfirmSwitch} to remove the password, the authenticator, the recovery codes, every session and every MCP token, and to lift every lock.",
                    _ => "No owner exists; the next start asks for the setup.",
                });
                await output.WriteLineAsync(AppLinksNotice);
                await output.WriteLineAsync(atHouse ? KeptAtHouseNotice : KeptNotice);
                return SucceededExitCode;
            }

            var codeFile = common.Auth.SetupCodeFile;
            if (codeFile is not null && !SetupCodeFile.TryDelete(codeFile))
            {
                await error.WriteLineAsync($"The old setup code file could not be deleted, so nothing was reset; delete it by hand and run the reset again: {codeFile}");
                return FailedExitCode;
            }

            var existed = await reset.ResetAsync(TimeProvider.System.GetUtcNow().UtcDateTime);
            services.GetRequiredService<SetupLinkFile>().Remove();
            await services.GetRequiredService<LocalAppStateFile>().RefreshAsync();
            await output.WriteLineAsync(existed ? "The owner was removed, every MCP token revoked and every lock lifted." : "No owner existed; every lock was lifted.");
            await output.WriteLineAsync(AppLinksNotice);
            await output.WriteLineAsync(atHouse ? KeptAtHouseNotice : KeptNotice);
            await output.WriteLineAsync(atHouse
                ? "Restart the app now. The owner signs in at the house: the app stays closed until it is connected to it again."
                : $"Restart the app now. Where a setup code is needed the start writes a new one; run the app with {SetupLinkSwitch} to show the setup link.");
            return SucceededExitCode;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            await error.WriteLineAsync($"The reset failed ({exception.GetType().Name}); nothing was changed.");
            return FailedExitCode;
        }
    }

    // The way back from the house. It never asks the house, and it takes an owner with a password too: a backup from before the
    // pairing brings the old password back without a mark.
    private static async Task<int> WayBackAsync(
        IServiceProvider services, CogiArtCommonOptions common, string[] args, TextWriter output, TextWriter error)
    {
        try
        {
            await using var scope = services.CreateAsyncScope();
            var reset = scope.ServiceProvider.GetRequiredService<IOwnerReset>();
            if (!reset.CanSignInAtHouse)
            {
                await error.WriteLineAsync("This app takes no sign-in from a house; nothing was changed.");
                return NoSuchSideExitCode;
            }

            // Read by the server script: the setting itself is not the command's to change.
            await output.WriteLineAsync(common.Auth.SignInAtHouse ? HouseSettingOn : HouseSettingOff);
            await output.WriteLineAsync($"Database: {reset.DatabaseName}");
            if (await reset.HasPendingMigrationsAsync(CancellationToken.None))
            {
                await error.WriteLineAsync("The database is older than this program: start the app once, then run this again. Nothing was changed.");
                return NotReadyExitCode;
            }

            // Outside the server mode only: there the shared check has refused such a ring before, with exit code 1.
            if (KcKeyRingCheck.ReadProblems(services, TimeProvider.System.GetUtcNow()).Count > 0)
            {
                await error.WriteLineAsync("The key ring cannot be read, so a new authenticator could not be set up. Nothing was changed.");
                return NotReadyExitCode;
            }

            await SayStateAsync(
                scope.ServiceProvider, reset, common, args.Skip(ConfirmIndex).Contains(AskHouseSwitch, StringComparer.Ordinal), output);
            if (!common.Auth.SignInAtHouse && !await reset.HasHouseTraceAsync(CancellationToken.None)
                && await reset.OwnerExistsAsync(CancellationToken.None))
            {
                await output.WriteLineAsync(WayBackNoHouse);
            }

            if (args.Length <= ConfirmIndex || !string.Equals(args[ConfirmIndex], ConfirmSwitch, StringComparison.Ordinal))
            {
                await output.WriteLineAsync(WayBackLoses);
                await output.WriteLineAsync(WayBackKeeps);
                return SucceededExitCode;
            }

            var codeFile = common.Auth.SetupCodeFile;
            if (codeFile is not null && !SetupCodeFile.TryDelete(codeFile))
            {
                await error.WriteLineAsync($"The old setup code file could not be deleted, so nothing was changed; delete it by hand and run this again: {codeFile}");
                return FailedExitCode;
            }

            await reset.ReturnFromHouseAsync(TimeProvider.System.GetUtcNow().UtcDateTime);
            await output.WriteLineAsync("The app no longer signs in at the house. " + (common.Auth.SignInAtHouse
                ? "Auth.SignInAtHouse is still set: turn it off, then restart; until then the app stays closed."
                : "Restart the app; it asks for the setup."));
            await output.WriteLineAsync("The house still lists this app until it is disconnected there.");
            return SucceededExitCode;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            await error.WriteLineAsync($"The command failed ({exception.GetType().Name}); nothing was changed.");
            return FailedExitCode;
        }
    }

    // Read by the server script that joins an app to its house. Only with the switch is the house asked: the way back works without it.
    private static async Task SayStateAsync(
        IServiceProvider services, IOwnerReset reset, CogiArtCommonOptions common, bool askHouse, TextWriter output)
    {
        var none = CancellationToken.None;
        var pairing = services.GetService<AppLinkPairingService>();
        await output.WriteLineAsync(OwnerLine(await reset.OwnerOriginAsync(none)));
        await output.WriteLineAsync(pairing is not null && await pairing.IsPairedAsync(none) ? HouseLinkPaired : HouseLinkNone);
        await output.WriteLineAsync(AppNameKey + TextSanitizer.CleanName(common.AppLink.AppName, AppLinkLimits.NameLength));
        if (askHouse)
        {
            await output.WriteLineAsync(pairing is not null && await pairing.HoldsHouseLinkAsync(none) ? HouseLinkHeld : HouseLinkNotHeld);
            await output.WriteLineAsync((pairing is null ? AppLinkHouseAnswer.None : await pairing.AskNowAsync(none)) switch
            {
                AppLinkHouseAnswer.Holds => HouseAnswerHolds,
                AppLinkHouseAnswer.Ended => HouseAnswerEnded,
                AppLinkHouseAnswer.Unreachable => HouseAnswerUnreachable,
                _ => HouseAnswerNone,
            });
        }
    }

    private static string OwnerLine(OwnerOrigin origin) => origin switch
    {
        OwnerOrigin.Own => OwnerOwn,
        OwnerOrigin.House => OwnerHouse,
        _ => OwnerNone,
    };

    // A database that cannot be read leaves the setting to speak; the command after this one reports the failure.
    private static async Task<bool> SignsInAtHouseAsync(IServiceProvider services, CogiArtCommonOptions common)
    {
        try
        {
            await using var scope = services.CreateAsyncScope();
            var owners = scope.ServiceProvider.GetRequiredService<IOwnerAccountRepository>();
            return common.Auth.SignsInAtHouse(await owners.FindAsync(CancellationToken.None));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return common.Auth.SignInAtHouse;
        }
    }
}
