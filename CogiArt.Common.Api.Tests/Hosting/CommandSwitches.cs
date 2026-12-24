// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.Auth.Maintenance;
using CogiArt.Common.Api.Auth.Setup;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Common.Api.McpClient;
using CogiArt.Common.Api.AppLink.SignIn.Emergency;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>
/// Every <c>"--…"</c> switch of the library, in exactly one of three lists: a command that runs the key ring check (<see cref="Cases"/>,
/// so none is listed without a run that proves it), an addition to a command, or an exception with its reason. A new switch fails
/// <c>CommandKeyRingGuardTests</c> until it is listed here.
/// </summary>
internal static class CommandSwitches
{
    private const string App = "peer";
    private const string Tool = "tool";
    private const string Fingerprint = "fingerprint";
    private const string ReturnOrigin = "https://other.example.org";

    internal static readonly IReadOnlyList<CommandCase> Cases =
    [
        Owner(KcOwnerCommandLine.ResetSwitch),
        Owner(KcOwnerCommandLine.ResetSwitch, KcOwnerCommandLine.ConfirmSwitch),
        Owner(KcOwnerCommandLine.SetupLinkSwitch),
        Owner(KcOwnerCommandLine.EmergencyLinkSwitch),
        Owner(KcOwnerCommandLine.WayBackSwitch),
        Owner(KcOwnerCommandLine.WayBackSwitch, KcOwnerCommandLine.ConfirmSwitch),
        Pairing(false, true, KcPairingCommandLine.OfferSwitch, App, KcPairingCommandLine.ReturnOriginSwitch, ReturnOrigin),
        Pairing(false, false, KcPairingCommandLine.WithdrawSwitch, Guid.Empty.ToString()),
        Pairing(true, false, KcPairingCommandLine.LinkSwitch),
        Pairing(false, false, KcPairingCommandLine.DisconnectAllSwitch),
        Pairing(false, false, KcPairingCommandLine.ForgetSameServerSwitch),
        AppToken(KcAppTokenCommandLine.Switch, KcAppTokenCommandLine.RevokeAllVerb),
        AppConnection(true, KcAppConnectionCommandLine.Switch, KcAppConnectionCommandLine.SeparateAllVerb),
        AppConnection(false, KcAppConnectionCommandLine.Switch, KcAppConnectionCommandLine.AcceptVerb, App, Tool, Fingerprint),
    ];

    internal static readonly IReadOnlyList<string> Additions =
    [
        KcOwnerCommandLine.ConfirmSwitch,
        KcOwnerCommandLine.AskHouseSwitch,
        KcPairingCommandLine.ReturnOriginSwitch,
        KcAppTokenCommandLine.AgainSwitch,
        SetupLinkCommand.FileSwitch,
        SetupLinkCommand.AnywaySwitch,
    ];

    /// <summary>A switch that is no command with the check and no addition, with the reason.</summary>
    internal static readonly IReadOnlyDictionary<string, string> Exceptions = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [KcKeyRingCheckCommandLine.CheckSwitch] =
            "It is the check itself: it writes nothing, runs before the app's host and answers instead of refusing: " +
            "KcKeyRingCheckCommandLineTests.",
    };

    /// <summary>A verb of a checked command that runs without the check, with the reason; it has its own proof and is no case.</summary>
    internal static readonly IReadOnlyDictionary<string, string> VerbExceptions = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [$"{KcOwnerCommandLine.EmergencyLinkSwitch} {EmergencyLinkCommand.RevokeAllVerb}"] =
            "Only ends links and sessions, and a rollback needs it while the ring cannot be read. It may create no key: " +
            "EmergencyRevokeAllKeyRingTests.",
    };

    internal static IEnumerable<string> CheckedSwitches => Cases.Select(command => command.Switch).Distinct(StringComparer.Ordinal);

    internal static IEnumerable<string> CaseNames => Cases.Select(command => command.Name);

    private static CommandCase Owner(params string[] args) =>
        new(args, (services, error) => KcOwnerCommandLine.RunAsync(services, args, TextWriter.Null, error, outputIsTerminal: true));

    private static CommandCase Pairing(bool inputIsRedirected, bool outputIsPipe, params string[] args) =>
        new(args, (services, error) => KcPairingCommandLine.RunAsync(
            services, args, TextReader.Null, TextWriter.Null, error, inputIsRedirected, outputIsPipe));

    private static CommandCase AppToken(params string[] args) =>
        new(args, (services, error) => KcAppTokenCommandLine.RunAsync(services, args, TextWriter.Null, error, outputIsPipe: false));

    private static CommandCase AppConnection(bool inputIsRedirected, params string[] args) =>
        new(args, (services, error) => KcAppConnectionCommandLine.RunAsync(
            services, args, TextReader.Null, TextWriter.Null, error, inputIsRedirected));
}
