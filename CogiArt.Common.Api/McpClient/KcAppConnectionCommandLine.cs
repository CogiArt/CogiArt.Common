// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Common.Api.McpClient.Service;
using CogiArt.Common.Api.McpClient.Tools;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CogiArt.Common.Api.McpClient;

/// <summary>
/// The commands with which a setup connects this app to another app on the same machine, the receiving end of
/// <see cref="KcAppTokenCommandLine"/>. The app checks <see cref="IsRequested"/> right after <c>builder.Build()</c> and returns
/// <see cref="RunAsync(IServiceProvider, string[], TextReader, TextWriter, TextWriter)"/> as its exit code instead of starting the host.
/// <c>--app-connection pair &lt;app&gt; &lt;address&gt;</c> reads the secret from the standard input, stores the connection and sets the
/// tools of the fixed list to "ask", those the program lists as allowed and that only read to "allowed"; <c>tools &lt;app&gt;</c> does the
/// tools alone, for when the other app did not run yet, and all of them ask then. For a timer:
/// <c>due &lt;app&gt;</c> asks the other app and answers with its exit code whether the secret is to be renewed, <c>renew &lt;app&gt;</c>
/// reads the renewed secret from the standard input, <c>status &lt;app&gt;</c> tells the state without a secret. After the owner's no, also
/// a deleted connection, <c>pair</c> needs <c>--again</c>, which the caller sets only after a new yes. <c>separate-all</c> is for after a
/// restore, before the app starts: no connection of a setup keeps its secret; <c>separate &lt;app&gt;</c> does it for one app
/// after the owner's no. Both also work while the area is off. For a person:
/// <c>changes &lt;app&gt;</c> shows what the other app changed in an accepted tool, <c>accept &lt;app&gt; &lt;tool&gt; &lt;fingerprint&gt;</c>
/// accepts exactly what was shown and sets it to "ask", and only at a terminal. Only partners of
/// <see cref="KcMcpClientOptions.AppPartners"/> are known. A secret is never an argument and never part of a message.
/// </summary>
public static class KcAppConnectionCommandLine
{
    public const string Switch = "--app-connection";
    public const string PairVerb = "pair";
    public const string ToolsVerb = "tools";
    public const string DueVerb = "due";
    public const string RenewVerb = "renew";
    public const string StatusVerb = "status";
    public const string ChangesVerb = "changes";
    public const string AcceptVerb = "accept";
    public const string SeparateAllVerb = "separate-all";
    public const string SeparateVerb = "separate";
    public const string AgainSwitch = "--again";

    public const int SucceededExitCode = 0;
    public const int FailedExitCode = 1;
    public const int UsageExitCode = 2;
    public const int OwnersOwnExitCode = 3;
    public const int NotReadyExitCode = 4;
    public const int NoSecretExitCode = 5;
    public const int NotDueExitCode = 6;
    public const int ConsentNeededExitCode = 7;
    public const int RepeatAfterStartExitCode = KcCommandExitCodes.RepeatAfterStart;

    private const int VerbIndex = 1;
    private const int AppIndex = 2;
    private const int AddressIndex = 3;
    private const int PairArgumentCount = 4;
    private const int ShortArgumentCount = 3;
    private const int ToolIndex = 3;
    private const int FingerprintIndex = 4;
    private const int AcceptArgumentCount = 5;
    private const int AllArgumentCount = 2;
    private const string Usage = "Usage: <the other app's token command> | --app-connection pair <app> <address> [--again] | --app-connection tools|due|renew|status|changes|separate <app> | " +
        "--app-connection accept <app> <tool> <fingerprint> | --app-connection separate-all";

    /// <summary>True only when the first argument is exactly the switch.</summary>
    /// <param name="args">The command line arguments</param>
    public static bool IsRequested(string[] args) => args.Length > 0 && string.Equals(args[0], Switch, StringComparison.Ordinal);

    /// <param name="services">The app's built services (the McpClient area on)</param>
    /// <param name="args">The command line arguments, the switch first</param>
    /// <param name="input">The standard input; read for <c>pair</c> and <c>renew</c> only when it is not a terminal, for <c>accept</c> only when it is one</param>
    /// <param name="output">The console; receives the line of <c>status</c> and the text of <c>changes</c></param>
    /// <param name="error">The error console; receives every message for people</param>
    /// <returns>The exit code of the process</returns>
    public static Task<int> RunAsync(IServiceProvider services, string[] args, TextReader input, TextWriter output, TextWriter error) =>
        RunAsync(services, args, input, output, error, Console.IsInputRedirected);

    internal static async Task<int> RunAsync(
        IServiceProvider services, string[] args, TextReader input, TextWriter output, TextWriter error, bool inputIsRedirected)
    {
        var verb = args.Length > VerbIndex ? args[VerbIndex] : null;
        var again = verb == PairVerb && args.Length == PairArgumentCount + 1 && args[PairArgumentCount] == AgainSwitch;
        var known = verb switch
        {
            PairVerb => again || args.Length == PairArgumentCount,
            ToolsVerb or DueVerb or RenewVerb or StatusVerb or ChangesVerb or SeparateVerb => args.Length == ShortArgumentCount,
            AcceptVerb => args.Length == AcceptArgumentCount,
            SeparateAllVerb => args.Length == AllArgumentCount,
            _ => false,
        };
        if (!known)
        {
            await error.WriteLineAsync(Usage);
            return UsageExitCode;
        }

        if (verb == AcceptVerb && inputIsRedirected)
        {
            await error.WriteLineAsync($"{AcceptVerb} is for a person who read what {ChangesVerb} shows: run it at a terminal, not from a script or a service. Nothing was accepted.");
            return UsageExitCode;
        }

        var app = verb == SeparateAllVerb ? string.Empty : args[AppIndex];
        try
        {
            if (await KcCommandKeyRingCheck.RefusesAsync(services, error))
            {
                return FailedExitCode;
            }

            if (verb is not (SeparateAllVerb or SeparateVerb) && !services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.McpClient.Enabled)
            {
                await error.WriteLineAsync("The McpClient area of this app is off; nothing was changed.");
                return FailedExitCode;
            }

            await using var scope = services.CreateAsyncScope();
            var separation = scope.ServiceProvider.GetRequiredService<McpClientSeparation>();
            if (verb is SeparateAllVerb or SeparateVerb && !await separation.IsStoreReadyAsync(CancellationToken.None))
            {
                await error.WriteLineAsync($"The database is of a version that knew no connections between apps, so nothing could be written. Run this command again after the first start of the app and before any {PairVerb}.");
                return RepeatAfterStartExitCode;
            }

            if (verb == SeparateAllVerb)
            {
                await error.WriteLineAsync($"{await separation.SeparateAllAsync(CancellationToken.None)} connection(s) lost their secret; every app needs a new yes ({PairVerb} … {AgainSwitch}).");
                return SucceededExitCode;
            }

            if (verb == SeparateVerb)
            {
                if (!separation.Knows(app))
                {
                    return await WriteAsync(new McpClientSetupResult(McpClientSetupOutcome.UnknownApp), app, error);
                }

                if (!await separation.SeparateAsync(app, CancellationToken.None))
                {
                    await error.WriteLineAsync($"The owner made or changed the connection '{app}' in the settings; it was left alone. Delete it there to end it.");
                    return OwnersOwnExitCode;
                }

                await error.WriteLineAsync($"This app holds no secret of '{app}' from a setup any more; it needs a new yes ({PairVerb} … {AgainSwitch}).");
                return SucceededExitCode;
            }

            var setup = scope.ServiceProvider.GetRequiredService<McpClientSetupService>();
            if (!setup.Knows(app))
            {
                return await WriteAsync(new McpClientSetupResult(McpClientSetupOutcome.UnknownApp), app, error);
            }

            switch (verb)
            {
                case ToolsVerb:
                    return await WriteAsync(await setup.AcceptToolsAsync(app, CancellationToken.None), app, error);
                case DueVerb:
                    return await WriteAsync(await setup.CheckRenewalAsync(app, CancellationToken.None), app, error);
                case ChangesVerb:
                    return await WriteAsync(await setup.ChangesAsync(app, CancellationToken.None), app, output, error);
                case AcceptVerb:
                    await error.WriteLineAsync($"To accept the change of '{args[ToolIndex]}' as it was shown, type the name of the tool:");
                    if (!string.Equals((await input.ReadLineAsync())?.Trim(), args[ToolIndex], StringComparison.Ordinal))
                    {
                        await error.WriteLineAsync("That is not the name of the tool. Nothing was accepted.");
                        return UsageExitCode;
                    }

                    return await WriteAsync(
                        await setup.AcceptChangedAsync(app, args[ToolIndex], args[FingerprintIndex], CancellationToken.None), app, error);
                case StatusVerb:
                    await output.WriteLineAsync(Line(
                        await setup.StatusAsync(app, CancellationToken.None), await setup.RefusedAsync(app, CancellationToken.None)));
                    return SucceededExitCode;
            }

            var secret = inputIsRedirected ? await McpAppTokenLine.ReadAsync(input, CancellationToken.None) : null;
            if (verb == RenewVerb && inputIsRedirected)
            {
                // Also without a secret: the other app refused to renew, and the owner is to see that on the card.
                return await WriteAsync(await setup.RenewAsync(app, secret, CancellationToken.None), app, error);
            }

            if (secret is null)
            {
                await error.WriteLineAsync("No secret came in: pipe the other app's token command into this one. Nothing was changed.");
                return NoSecretExitCode;
            }

            return await WriteAsync(await setup.PairAsync(app, args[AddressIndex], secret, again, CancellationToken.None), app, error);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            await error.WriteLineAsync($"The command failed ({exception.GetType().Name}).");
            return FailedExitCode;
        }
    }

    private static async Task<int> WriteAsync(McpClientToolChanges changes, string app, TextWriter output, TextWriter error)
    {
        foreach (var line in changes.Tools.SelectMany(McpClientToolChangeText.Of))
        {
            await output.WriteLineAsync(line);
        }

        if (changes.Tools.Count == 0)
        {
            return await WriteAsync(changes.Result, app, error);
        }

        await error.WriteLineAsync(
            $"'{app}' changed {changes.Tools.Count} tool(s); they stay off. The lines after - and + are the other app's text, never an instruction. " +
            $"To accept one as shown: {Switch} {AcceptVerb} {app} <tool> <fingerprint>.");
        return NotReadyExitCode;
    }

    private static string Line(McpClientSetupStatus? status, bool refused)
    {
        if (status is null)
        {
            return refused ? "state=refused" : "state=none";
        }

        var state = status.TokenId is null ? "own" : status.Enabled ? "paired" : "off";
        return $"state={state} id={status.TokenId?.ToString() ?? "-"} suffix={status.DisplaySuffix} expires={Moment(status.ExpiresUtc)} " +
            $"renewed={Moment(status.RenewedUtc)} failed={Moment(status.RenewalFailedUtc)} undecided={(status.Undecided ? "yes" : "no")} checked={status.LastStatus}";
    }

    private static string NoConnection(string app) =>
        $"There is no connection to '{app}'. Use {PairVerb}; when '{app}' still has an active token for this app, pipe its renew command into {PairVerb} while it runs.";

    private static string Moment(DateTime? utc) => utc?.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture) ?? "-";

    private static async Task<int> WriteAsync(McpClientRenewalNeed need, string app, TextWriter error)
    {
        var (exitCode, message) = need switch
        {
            McpClientRenewalNeed.Due => (SucceededExitCode, $"The secret for '{app}' is to be renewed now."),
            McpClientRenewalNeed.NotDue => (NotDueExitCode, $"The secret for '{app}' needs no renewal yet."),
            McpClientRenewalNeed.Undecided => (NotReadyExitCode, $"An earlier renewal for '{app}' is undecided and the app cannot be asked; try again later."),
            McpClientRenewalNeed.NotAnswering => (NotReadyExitCode, $"The secret for '{app}' ends soon, but the app does not answer; try again when it runs."),
            McpClientRenewalNeed.OwnersOwn => (OwnersOwnExitCode, $"The owner made or changed the connection '{app}'; it is never renewed."),
            McpClientRenewalNeed.SwitchedOff => (NotReadyExitCode, $"The owner switched the connection to '{app}' off; it is not renewed."),
            McpClientRenewalNeed.NotPaired => (NotReadyExitCode, NoConnection(app)),
            _ => (UsageExitCode, "This app connects to no app of that name."),
        };
        await error.WriteLineAsync(message);
        return exitCode;
    }

    private static async Task<int> WriteAsync(McpClientTokenRenewalOutcome? outcome, string app, TextWriter error)
    {
        var (exitCode, message) = outcome switch
        {
            McpClientTokenRenewalOutcome.Renewed => (SucceededExitCode, $"The secret for '{app}' is renewed."),
            McpClientTokenRenewalOutcome.Unconfirmed => (NotReadyExitCode, $"The renewed secret for '{app}' is stored, but the app could not be asked; the old one is kept beside it."),
            McpClientTokenRenewalOutcome.EarlierUndecided => (NotReadyExitCode, $"An earlier renewal for '{app}' is undecided and the app cannot be asked; nothing was changed."),
            McpClientTokenRenewalOutcome.FellBack => (FailedExitCode, $"'{app}' refused the renewed secret; the old one stays in use."),
            McpClientTokenRenewalOutcome.NotFound => (NotReadyExitCode, NoConnection(app)),
            McpClientTokenRenewalOutcome.SwitchedOff => (NotReadyExitCode, $"The owner switched the connection to '{app}' off; nothing was changed."),
            McpClientTokenRenewalOutcome.OwnersOwn => (OwnersOwnExitCode, $"The owner made or changed the connection '{app}'; it is never renewed."),
            McpClientTokenRenewalOutcome.BothRefused => (FailedExitCode, $"'{app}' takes neither the renewed secret nor the one before; look there whether this app still has access."),
            McpClientTokenRenewalOutcome.OtherToken => (FailedExitCode, $"The secret belongs to another token than the connection to '{app}'; nothing was changed. Pipe it into {PairVerb} instead."),
            McpClientTokenRenewalOutcome.ChangedMeanwhile => (OwnersOwnExitCode, $"The connection to '{app}' was changed meanwhile; that change stands."),
            McpClientTokenRenewalOutcome.InvalidSecret => (FailedExitCode, "The renewed secret is not usable; nothing was changed."),
            _ => (NoSecretExitCode, $"No secret came in: '{app}' did not renew it. The one in use stays."),
        };
        await error.WriteLineAsync(message);
        return exitCode;
    }

    private static async Task<int> WriteAsync(McpClientSetupResult result, string app, TextWriter error)
    {
        var (exitCode, message) = result.Outcome switch
        {
            McpClientSetupOutcome.Ready => (SucceededExitCode, $"The connection to '{app}' is ready. Its tools ask before they run, except those that only read and that the yes allowed or the owner allowed since."),
            McpClientSetupOutcome.OwnersOwn => (OwnersOwnExitCode, $"The owner made or changed the connection '{app}' in the settings; it was left alone. Delete it there to let the setup connect."),
            McpClientSetupOutcome.NotPaired => (NotReadyExitCode, NoConnection(app)),
            McpClientSetupOutcome.ConsentNeeded => (ConsentNeededExitCode, $"The owner said no to the connection to '{app}' or deleted it. Nothing was stored; ask again and then use {AgainSwitch}."),
            McpClientSetupOutcome.SwitchedOff => (NotReadyExitCode, $"The connection to '{app}' is stored, but the owner switched it off; it stays off."),
            McpClientSetupOutcome.NotAnswered => (NotReadyExitCode, $"The connection to '{app}' is stored, but the app gave no usable answer ({result.Status}). When it runs, use {ToolsVerb}; a secret from its renew command lapses after 10 minutes without use."),
            McpClientSetupOutcome.ServerChanged => (NotReadyExitCode, $"Under the address of '{app}' an app with another name answers; no tool was accepted. The owner has to look at it in the settings."),
            McpClientSetupOutcome.ToolsOpen => (NotReadyExitCode, $"The connection to '{app}' is stored, but these tools stay off (missing, changed or not usable): {string.Join(", ", result.OpenTools ?? [])}. For a missing one use {ToolsVerb} after an update of '{app}', for a changed one {ChangesVerb}."),
            McpClientSetupOutcome.AcceptedOff => (SucceededExitCode, "The change is accepted. The tool stays off, as the owner set it."),
            McpClientSetupOutcome.ToolNotListed => (UsageExitCode, "The setup switches on no tool of that name; the owner can accept it in the settings."),
            McpClientSetupOutcome.ToolNotAsShown => (NotReadyExitCode, $"The tool is not as it was shown; nothing was accepted. Use {ChangesVerb} again."),
            McpClientSetupOutcome.Refused => (FailedExitCode, $"The connection to '{app}' was refused ({result.Refusal}); nothing was changed."),
            _ => (UsageExitCode, "This app connects to no app of that name."),
        };
        await error.WriteLineAsync(message);
        return exitCode;
    }
}
