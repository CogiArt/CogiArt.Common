// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Mcp.Tokens;
using Microsoft.Extensions.DependencyInjection;

namespace CogiArt.Common.Api.AppLink;

/// <summary>
/// Root's commands of the pairing: at the house <c>--pair-offer &lt;app&gt; --return-origin &lt;origin&gt;</c> ,
/// <c>--withdraw-pairing &lt;id&gt;</c> and <c>--disconnect-all-apps</c>; in an app <c>--link-to-house</c> and, after a restore, <c>--forget-same-server</c>. The code goes
/// from the house into the app through a pipe only, never as an argument.
/// </summary>
public static class KcPairingCommandLine
{
    public const string OfferSwitch = "--pair-offer";
    public const string ReturnOriginSwitch = "--return-origin";
    public const string WithdrawSwitch = "--withdraw-pairing";
    public const string LinkSwitch = "--link-to-house";
    public const string DisconnectAllSwitch = "--disconnect-all-apps";
    public const string ForgetSameServerSwitch = "--forget-same-server";
    public const int SucceededExitCode = 0;
    public const int FailedExitCode = 1;
    public const int UsageExitCode = 2;
    public const int NotReadyExitCode = 4;
    public const int NoSecretExitCode = 5;

    /// <summary>The app has not the side of the pairing the switch belongs to. Unlike <see cref="UsageExitCode"/>, the call was right.</summary>
    public const int NoSuchSideExitCode = 9;
    private const int OfferArgumentCount = 4;
    private const int WithdrawArgumentCount = 2;
    private const int AppIndex = 1;
    private const int IdIndex = 1;
    private const int SwitchIndex = 2;
    private const int OriginIndex = 3;
    private const string PairAnew = "The earlier connection may have been ended at the house: pair again.";
    private const string Usage = "Usage: --pair-offer <app> --return-origin <origin> | --link-to-house (the code on standard input) | " +
        "--withdraw-pairing <id> | --disconnect-all-apps | --forget-same-server";

    public static bool IsRequested(string[] args) =>
        args.Length > 0 && args[0] is OfferSwitch or WithdrawSwitch or LinkSwitch or DisconnectAllSwitch or ForgetSameServerSwitch;

    public static Task<int> RunAsync(IServiceProvider services, string[] args, TextReader input, TextWriter output, TextWriter error) =>
        RunAsync(services, args, input, output, error, Console.IsInputRedirected, StandardOutputPipe.IsConnected());

    internal static async Task<int> RunAsync(
        IServiceProvider services, string[] args, TextReader input, TextWriter output, TextWriter error,
        bool inputIsRedirected, bool outputIsPipe)
    {
        var id = Guid.Empty;
        var known = args[0] switch
        {
            OfferSwitch => args.Length == OfferArgumentCount && args[SwitchIndex] == ReturnOriginSwitch,
            WithdrawSwitch => args.Length == WithdrawArgumentCount && Guid.TryParse(args[IdIndex], out id),
            _ => args.Length == 1,
        };
        if (!known)
        {
            await error.WriteLineAsync(Usage);
            return UsageExitCode;
        }

        try
        {
            if (await KcCommandKeyRingCheck.RefusesAsync(services, error))
            {
                return FailedExitCode;
            }

            await using var scope = services.CreateAsyncScope();
            return args[0] switch
            {
                OfferSwitch => await OfferAsync(scope.ServiceProvider, args[AppIndex], args[OriginIndex], output, error, outputIsPipe),
                WithdrawSwitch => await WithdrawAsync(scope.ServiceProvider, id, error),
                DisconnectAllSwitch => await DisconnectAllAsync(scope.ServiceProvider, error),
                LinkSwitch => await LinkAsync(scope.ServiceProvider, input, error, inputIsRedirected),
                _ => await ForgetAsync(scope.ServiceProvider, error),
            };
        }
        catch (Exception exception) when (args[0] == LinkSwitch || exception is not OperationCanceledException)
        {
            await error.WriteLineAsync($"The command failed ({exception.GetType().Name}).{(args[0] == LinkSwitch ? " " + PairAnew : string.Empty)}");
            return FailedExitCode;
        }
    }

    private static async Task<int> OfferAsync(
        IServiceProvider services, string app, string origin, TextWriter output, TextWriter error, bool outputIsPipe)
    {
        if (services.GetService<AppLinkSourceService>() is not { } source)
        {
            return await OffAsync(error);
        }

        if (!outputIsPipe)
        {
            await error.WriteLineAsync($"The code is written into a pipe only: join this command with the app's {LinkSwitch}. Nothing was offered.");
            return UsageExitCode;
        }

        var (outcome, created) = await source.OfferPairingAsync(app, origin, CancellationToken.None);
        if (created is not null)
        {
            await output.WriteLineAsync(AppLinkPairingCodeLine.WriteId(created.Id));
            await output.WriteLineAsync(AppLinkPairingCodeLine.Write(created.Code));
        }

        var (exitCode, message) = outcome switch
        {
            AppLinkPairingOfferOutcome.Created => (SucceededExitCode, "A pairing code for this app went into the pipe; it works once and lapses soon. When the app takes it, its earlier connections end, also one made on its web page from another computer."),
            AppLinkPairingOfferOutcome.InvalidName => (UsageExitCode, "That is no app name."),
            AppLinkPairingOfferOutcome.InvalidReturnOrigin => (UsageExitCode, "That is no return origin: https (outside the server mode also http to this computer), without a path, and not the address of this app."),
            AppLinkPairingOfferOutcome.ReturnOriginTaken => (FailedExitCode, "Another connected app uses that return origin; disconnect it first."),
            _ => (NotReadyExitCode, "This app offers no connection now: it is locked or connected to another app itself."),
        };
        await error.WriteLineAsync(message);
        return exitCode;
    }

    private static async Task<int> WithdrawAsync(IServiceProvider services, Guid id, TextWriter error)
    {
        if (services.GetService<AppLinkSourceService>() is not { } source)
        {
            return await OffAsync(error);
        }

        await error.WriteLineAsync(await source.WithdrawPairingAsync(id, CancellationToken.None)
            ? "The pairing offer was taken back; a connection made with it has ended."
            : "There is no such pairing offer any more; nothing was changed.");
        return SucceededExitCode;
    }

    private static async Task<int> DisconnectAllAsync(IServiceProvider services, TextWriter error)
    {
        if (services.GetService<AppLinkSourceService>() is not { } source)
        {
            return await OffAsync(error);
        }

        await error.WriteLineAsync($"{await source.RevokeAllAsync(CancellationToken.None)} app(s) disconnected; each has to be paired again.");
        return SucceededExitCode;
    }

    private static async Task<int> LinkAsync(IServiceProvider services, TextReader input, TextWriter error, bool inputIsRedirected)
    {
        if (services.GetService<AppLinkPairingService>() is not { } pairing)
        {
            return await OffAsync(error);
        }

        var code = inputIsRedirected ? await AppLinkPairingCodeLine.ReadAsync(input, CancellationToken.None) : null;
        if (string.IsNullOrEmpty(code))
        {
            await error.WriteLineAsync($"No code came in: pipe the house's {OfferSwitch} command into this one. Nothing was changed.");
            return NoSecretExitCode;
        }

        var (exitCode, message) = await pairing.PairAsync(code, CancellationToken.None) switch
        {
            AppLinkPairingOutcome.Paired => (SucceededExitCode, "Paired with the house."),
            AppLinkPairingOutcome.NoReturnOrigin => (NotReadyExitCode, "This app has no return origin in its settings (AppLink:ReturnOrigin); nothing was changed."),
            AppLinkPairingOutcome.NotUpgraded => (NotReadyExitCode, "The database is older than this program: start the app once, then pair. Nothing was changed."),
            AppLinkPairingOutcome.CodeNotValid => (FailedExitCode, "That is no usable pairing code; nothing was changed."),
            AppLinkPairingOutcome.CodeRefused => (FailedExitCode, "The house refused the code: used, lapsed, offered for another app name, or this is not the house's server."),
            AppLinkPairingOutcome.ReturnOriginDiffers => (FailedExitCode, "The house offered this code for another return origin than this app has (AppLink:ReturnOrigin); the earlier connection stays as it is. Offer again with this app's origin."),
            AppLinkPairingOutcome.SourceUnreachable => (NotReadyExitCode, "No answer came from the house. " + PairAnew),
            AppLinkPairingOutcome.NotApplied => (FailedExitCode, "The house's settings could not be taken over; the link was removed again. " + PairAnew),
            AppLinkPairingOutcome.ChangedMeanwhile => (NotReadyExitCode, "The connection was changed while pairing, for example on the web page. " + PairAnew),
            _ => (FailedExitCode, "The house's answer was not usable. " + PairAnew),
        };
        await error.WriteLineAsync(message);
        if (exitCode == SucceededExitCode)
        {
            await SayWhatStaysAsync(services, error);
        }

        return exitCode;
    }

    private static async Task SayWhatStaysAsync(IServiceProvider services, TextWriter error)
    {
        if (services.GetService<AppLinkLinkedService>() is not { } linked
            || await linked.StatusAsync(CancellationToken.None) is not { SourceName: { } house, Notes: { } notes })
        {
            return;
        }

        var waiting = notes.Providers
            .Where(entry => entry.Kind == AppLinkEntryKind.AwaitsConfirmation)
            .Select(entry => entry.ProviderName)
            .ToList();
        IEnumerable<string> sentences =
        [
            .. notes.KeptUntilShared.Count > 0 ? AppLinkKeptProvidersTexts.InAllLanguages(house, notes.KeptUntilShared) : [],
            .. waiting.Count > 0 ? AppLinkWaitingProvidersTexts.InAllLanguages(house, waiting) : [],
            .. notes.DefaultQuestion is { } question ? AppLinkDefaultQuestionTexts.InAllLanguages(house, question) : [],
        ];
        foreach (var sentence in sentences)
        {
            await error.WriteLineAsync(sentence);
        }
    }

    private static async Task<int> ForgetAsync(IServiceProvider services, TextWriter error)
    {
        if (services.GetService<AppLinkPairingService>() is not { } pairing)
        {
            return await OffAsync(error);
        }

        await error.WriteLineAsync(await pairing.ForgetSameServerAsync(CancellationToken.None)
            ? "The link no longer counts as one of this server and the sessions from the house ended; pair again."
            : "The database is of a version that knew no attested link; nothing to do.");
        return SucceededExitCode;
    }

    private static async Task<int> OffAsync(TextWriter error)
    {
        await error.WriteLineAsync("This app has no such side of the pairing; nothing was changed.");
        return NoSuchSideExitCode;
    }
}
