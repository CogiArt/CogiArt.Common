// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.SignIn.Emergency;
using CogiArt.Common.Api.Auth.Setup;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.Auth.Maintenance;

/// <summary>
/// The owner commands of the app's command line (ported from the reference app's Linux reset). The app checks <see cref="IsRequested"/>
/// right after <c>builder.Build()</c> and, when true, returns <see cref="RunAsync"/> as its exit code instead of starting the host (no
/// migration, no background service, no port):
/// <c>--reset-owner</c> only tells whether an owner exists; <c>--reset-owner --confirm</c> first deletes the setup code file (when it
/// cannot, nothing is reset) and then runs <see cref="IOwnerReset"/>; <c>--setup-link</c> prints the setup link from the code file to the
/// console (never to the log); <c>--emergency-link</c> gives an app whose owner signs in at the house a way in for once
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

    private const int ConfirmIndex = 1;

    private const string AppLinksNotice =
        "A reset also ends every link to another CogiArt app: providers taken over from one are deleted here with their keys and models, and apps connected to this one are disconnected. If this app was linked to a source app, remove this app in the source app's list of connected apps.";

    private const string KeptNotice =
        "A reset keeps every other setting and the sign-in log. After the new setup check what a stranger who was signed in may have changed.";

    /// <summary>True only when the first argument is exactly one of the switches.</summary>
    /// <param name="args">The command line arguments</param>
    public static bool IsRequested(string[] args) =>
        args.Length > 0 && args[0] is (ResetSwitch or SetupLinkSwitch or EmergencyLinkSwitch);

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
        if (string.Equals(args[0], EmergencyLinkSwitch, StringComparison.Ordinal))
        {
            return await EmergencyLinkCommand.RunAsync(services, args, output, error, outputIsTerminal);
        }

        var common = services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value;
        if (string.Equals(args[0], SetupLinkSwitch, StringComparison.Ordinal))
        {
            return PrintSetupLink(common, await SignsInAtHouseAsync(services, common), output, error);
        }

        await using var scope = services.CreateAsyncScope();
        try
        {
            var reset = scope.ServiceProvider.GetRequiredService<IOwnerReset>();
            await output.WriteLineAsync($"Database: {reset.DatabaseName}");
            var atHouse = await SignsInAtHouseAsync(services, common);
            if (args.Length <= ConfirmIndex || !string.Equals(args[ConfirmIndex], ConfirmSwitch, StringComparison.Ordinal))
            {
                var exists = await reset.OwnerExistsAsync(CancellationToken.None);
                await output.WriteLineAsync((exists, atHouse) switch
                {
                    (_, true) => $"The owner signs in at the house. Run again with {ResetSwitch} {ConfirmSwitch} to remove every session, every MCP token and every link and to lift every lock; the app stays closed until it is connected to the house again.",
                    (true, false) => $"An owner exists. Run again with {ResetSwitch} {ConfirmSwitch} to remove the password, the authenticator, the recovery codes, every session and every MCP token, and to lift every lock.",
                    _ => "No owner exists; the next start asks for the setup.",
                });
                await output.WriteLineAsync(AppLinksNotice);
                await output.WriteLineAsync(KeptNotice);
                return SucceededExitCode;
            }

            var codeFile = common.Auth.SetupCodeFile;
            if (codeFile is not null && !SetupCodeFile.TryDelete(codeFile))
            {
                await error.WriteLineAsync($"The old setup code file could not be deleted, so nothing was reset; delete it by hand and run the reset again: {codeFile}");
                return FailedExitCode;
            }

            var existed = await reset.ResetAsync(TimeProvider.System.GetUtcNow().UtcDateTime);
            await output.WriteLineAsync(existed ? "The owner was removed, every MCP token revoked and every lock lifted." : "No owner existed; every lock was lifted.");
            await output.WriteLineAsync(AppLinksNotice);
            await output.WriteLineAsync(KeptNotice);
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

    private static int PrintSetupLink(CogiArtCommonOptions common, bool atHouse, TextWriter output, TextWriter error)
    {
        if (atHouse)
        {
            error.WriteLine("No setup here: the owner signs in at the house. Connect this app to it instead.");
            return FailedExitCode;
        }

        var code = common.Auth.SetupCodeFile is { } file ? SetupCodeFile.ReadCode(file) : null;
        if (code is null)
        {
            error.WriteLine("No setup code is open: the owner exists already, or the app has not started since the last reset.");
            return FailedExitCode;
        }

        var origin = common.Hosting.NormalizedPublicOrigin ?? string.Empty;
        output.WriteLine($"{origin}{common.Auth.SetupPagePath}{SetupCodeRules.LinkFragment}{code}");
        if (origin.Length == 0)
        {
            output.WriteLine("Open this path on the app's own address in the browser of this machine.");
        }

        return SucceededExitCode;
    }
}